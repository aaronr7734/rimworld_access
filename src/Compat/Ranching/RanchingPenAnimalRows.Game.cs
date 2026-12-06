using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorldAccess.Shell;
using Verse;
using Verse.Sound;

namespace RimWorldAccess
{
    /// <summary>
    /// Vanilla Ranching Expanded's per-animal rows in the Pen Animals tab: under each species row,
    /// one checkbox per colony animal of that species that pens manage, overriding the species
    /// filter for that one animal. The mod draws them from a postfix on
    /// <c>Listing_TreeThingFilter.DoThingDef</c>, so they reach the keyboard tree as
    /// <see cref="ThingFilterRowSource"/> rows, and a hook on that postfix gives the panel the
    /// geometry its focus ring needs.
    /// </summary>
    internal sealed class RanchingPenAnimalRows : ThingFilterRowSource
    {
        private static readonly IReadOnlyList<ThingFilterExtraRow> NoRows = new ThingFilterExtraRow[0];

        private static RanchingPenAnimalRows instance;

        private readonly Type assignmentsType;
        private readonly FieldInfo forceIncludedField;
        private readonly FieldInfo forceExcludedField;
        private readonly FieldInfo cachedPenAnimalsField;
        private readonly HashSet<ThingDef> expandedDefs;
        private readonly bool ready;

        // The mod's row painter never nests, so one start position covers each call.
        private static float drawStartY;

        private RanchingPenAnimalRows(out MethodInfo rowPainter)
        {
            var surface = new ReflectionSurface("RanchingPenAnimalRows");
            assignmentsType = surface.Type("VanillaRanchingExpanded.CompAnimalAssignments");
            forceIncludedField = surface.Field(assignmentsType, "forceIncluded");
            forceExcludedField = surface.Field(assignmentsType, "forceExcluded");
            Type rowPatchType = surface.Type("VanillaRanchingExpanded.Listing_TreeThingFilter_DoThingDef_Patch");
            FieldInfo expandedDefsField = surface.Field(rowPatchType, "expandedDefs");
            rowPainter = surface.Method(rowPatchType, "Postfix");
            Type fillTabPatchType = surface.Type("VanillaRanchingExpanded.ITab_PenAnimals_FillTab_Patch");
            cachedPenAnimalsField = surface.Field(fillTabPatchType, "cachedPenAnimals");
            ready = surface.Ready;
            expandedDefs = ready ? expandedDefsField.GetValue(null) as HashSet<ThingDef> : null;
            ready = ready && expandedDefs != null;
        }

        internal static void Register(Harmony harmony)
        {
            try
            {
                var rows = new RanchingPenAnimalRows(out MethodInfo rowPainter);
                if (!rows.ready)
                {
                    return;
                }
                instance = rows;
                ThingFilterRowSources.Register(rows);
                harmony.Patch(rowPainter,
                    prefix: new HarmonyMethod(typeof(RanchingPenAnimalRows), nameof(RowPainterPrefix)),
                    postfix: new HarmonyMethod(typeof(RanchingPenAnimalRows), nameof(RowPainterPostfix)));
            }
            catch (Exception ex)
            {
                ModLogger.Error($"RanchingPenAnimalRows registration failed: {ex.Message}");
            }
        }

        public override IReadOnlyList<ThingFilterExtraRow> RowsUnder(ThingFilter filter, ThingDef def)
        {
            CompAnimalPenMarker marker = MarkerEditing(filter, out ThingComp assignments);
            if (marker == null)
            {
                return NoRows;
            }
            List<ThingFilterExtraRow> rows = null;
            // The mod's own row set: spawned colony animals that pens manage, in spawn-list order.
            foreach (Pawn pawn in marker.parent.Map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer))
            {
                if (pawn.def != def || !AnimalPenUtility.NeedsToBeManagedByRope(pawn))
                {
                    continue;
                }
                Pawn animal = pawn;
                (rows ?? (rows = new List<ThingFilterExtraRow>())).Add(new ThingFilterExtraRow
                {
                    Reference = animal,
                    Label = animal.Name?.ToStringShort ?? animal.LabelShortCap,
                    IsChecked = () => marker.AcceptsToPen(animal),
                    Toggle = () => Toggle(marker, assignments, animal),
                    InfoCardThing = animal
                });
            }
            return rows ?? NoRows;
        }

        public override bool IsOpen(ThingDef def)
        {
            return expandedDefs.Contains(def);
        }

        public override void SetOpen(ThingDef def, bool open)
        {
            if (open)
            {
                expandedDefs.Add(def);
            }
            else
            {
                expandedDefs.Remove(def);
            }
        }

        /// <summary>The pen marker whose animal filter this is, when the mod tracks assignments for it.</summary>
        private CompAnimalPenMarker MarkerEditing(ThingFilter filter, out ThingComp assignments)
        {
            assignments = null;
            if (filter == null)
            {
                return null;
            }
            foreach (Map map in Find.Maps)
            {
                foreach (Building building in map.listerBuildings.allBuildingsAnimalPenMarkers)
                {
                    CompAnimalPenMarker marker = building.GetComp<CompAnimalPenMarker>();
                    if (marker == null || !ReferenceEquals(marker.AnimalFilter, filter))
                    {
                        continue;
                    }
                    foreach (ThingComp comp in building.AllComps)
                    {
                        if (assignmentsType.IsInstanceOfType(comp))
                        {
                            assignments = comp;
                            return marker;
                        }
                    }
                    return null;
                }
            }
            return null;
        }

        private bool Toggle(CompAnimalPenMarker marker, ThingComp assignments, Pawn animal)
        {
            // The mod only draws, and so only toggles, rows for animals still passing RowsUnder's filter.
            if (!animal.Spawned || animal.Map != marker.parent.Map || animal.Faction != Faction.OfPlayer
                || !AnimalPenUtility.NeedsToBeManagedByRope(animal))
            {
                SoundDefOf.ClickReject.PlayOneShotOnCamera();
                return false;
            }
            var included = (HashSet<Pawn>)forceIncludedField.GetValue(assignments);
            var excluded = (HashSet<Pawn>)forceExcludedField.GetValue(assignments);
            bool allowedBySpecies = marker.AnimalFilter.Allows(animal.def);
            // MUTATION-C: mirrors VanillaRanchingExpanded.Listing_TreeThingFilter_DoThingDef_Patch.Postfix; the mod's per-animal checkbox is a mouse-only widget with no callable gate.
            if (!marker.AcceptsToPen(animal))
            {
                excluded.Remove(animal);
                if (!allowedBySpecies)
                {
                    included.Add(animal);
                }
            }
            else
            {
                included.Remove(animal);
                if (allowedBySpecies)
                {
                    excluded.Add(animal);
                }
            }
            return true;
        }

        public static void RowPainterPrefix(Listing_TreeThingFilter __0)
        {
            drawStartY = ThingFilterTreeSync.CurY(__0);
        }

        /// <summary>The mod draws one <c>lineHeight + 5</c> row per animal with GetRect, in its cached list's order.</summary>
        public static void RowPainterPostfix(Listing_TreeThingFilter __0, ThingDef __1)
        {
            try
            {
                float rowHeight = __0.lineHeight + 5f;
                int drawn = (int)Math.Round((ThingFilterTreeSync.CurY(__0) - drawStartY) / rowHeight);
                if (drawn <= 0 || instance == null
                    || !(instance.cachedPenAnimalsField.GetValue(null) is IDictionary byDef)
                    || !(byDef[__1] is IList animals))
                {
                    return;
                }
                for (int i = 0; i < drawn && i < animals.Count; i++)
                {
                    ThingFilterTreeSync.NoteDrawnExtraRow(__0, animals[i], drawStartY + i * rowHeight, rowHeight);
                }
            }
            catch (Exception ex)
            {
                ModLogger.LimitedError("RanchingPenAnimalRows.RowPainterPostfix", ex);
            }
        }
    }
}
