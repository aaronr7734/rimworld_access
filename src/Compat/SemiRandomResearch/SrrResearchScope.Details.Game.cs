using System.Collections.Generic;
using RimWorld;
using Verse;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// The details tree, built section for section from what <c>DrawRightColumn</c> draws for the
    /// selected project, so it lists exactly what the column shows: unfinished prerequisites only,
    /// the mod's filtered unlocks, its "Required for research" rows with their hover text, and the
    /// content source only in dev mode.
    /// </summary>
    internal sealed partial class SrrResearchScope
    {
        private const int MaxUnlockTiles = 20;

        private InspectionTreeItem BuildDetailsRoot(ResearchProjectDef project)
        {
            var root = new InspectionTreeItem { IndentLevel = -1, IsExpanded = true, IsExpandable = false };
            if (project == null)
            {
                return root;
            }
            AddDetailRow(root, new SrrNode(SrrNodeKind.Note, project), SrrCompat.Label(project));
            string description = CompatText.Flatten(project.description);
            if (!string.IsNullOrEmpty(description))
            {
                AddDetailRow(root, new SrrNode(SrrNodeKind.Note), description);
            }
            AddTechLevelNote(root, project);
            AddPrerequisites(root, project);
            AddBenchRequirements(root, project);
            AddStudyRequirements(root, project);
            AddUnlocks(root, project);
            AddContentSource(root, project);
            AddRequiredFor(root, project);
            AddAction(root, new SrrNode(SrrNodeKind.StartAction, project));
            if (SrrCompat.AllowSwitching() && SrrCompat.IsActiveProject(window, project))
            {
                AddAction(root, new SrrNode(SrrNodeKind.StopAction, project));
            }
            return root;
        }

        /// <summary>DrawRightColumn's tech-level line, with the cost comparison while research levels show costs.</summary>
        private static void AddTechLevelNote(InspectionTreeItem root, ResearchProjectDef project)
        {
            TechLevel faction = Faction.OfPlayer.def.techLevel;
            if (project.techLevel <= faction)
            {
                return;
            }
            float factor = project.CostFactor(faction);
            string text = "TechLevelTooLow".Translate(faction.ToStringHuman(), project.techLevel.ToStringHuman(), (1f / factor).ToStringPercent());
            if (factor != 1f && !SrrCompat.HidesCosts())
            {
                text += " " + "ResearchCostComparison".Translate(project.baseCost.ToString("F0"), project.CostApparent.ToString("F0"));
            }
            AddDetailRow(root, new SrrNode(SrrNodeKind.Note), text);
        }

        private static void AddPrerequisites(InspectionTreeItem root, ResearchProjectDef project)
        {
            var unfinished = new List<ResearchProjectDef>();
            CollectUnfinished(project.prerequisites, unfinished);
            CollectUnfinished(project.hiddenPrerequisites, unfinished);
            if (unfinished.Count == 0)
            {
                return;
            }
            InspectionTreeItem section = AddDetailSection(root, "Prerequisites".Translate());
            foreach (ResearchProjectDef prereq in unfinished)
            {
                AddLinkRow(section, DetailNodeType.ResearchItem, prereq, SrrCompat.Label(prereq));
            }
        }

        private static void CollectUnfinished(List<ResearchProjectDef> projects, List<ResearchProjectDef> into)
        {
            if (projects == null)
            {
                return;
            }
            foreach (ResearchProjectDef p in projects)
            {
                if (p != null && !p.IsFinished)
                {
                    into.Add(p);
                }
            }
        }

        /// <summary>DrawResearchBenchRequirements: the bench, then each facility judged against the mod's best-matching bench.</summary>
        private void AddBenchRequirements(InspectionTreeItem root, ResearchProjectDef project)
        {
            if (project.requiredResearchBuilding != null)
            {
                InspectionTreeItem bench = AddDetailSection(root, "RequiredResearchBench".Translate());
                AddLinkRow(bench, DetailNodeType.UnlockedItem, project.requiredResearchBuilding, DefLabel(project.requiredResearchBuilding));
            }
            if (project.requiredResearchFacilities.NullOrEmpty())
            {
                return;
            }
            InspectionTreeItem facilities = AddDetailSection(root, "RequiredResearchBenchFacilities".Translate());
            CompAffectedByFacilities matching = SrrCompat.MatchingBench(window)?.TryGetComp<CompAffectedByFacilities>();
            foreach (ThingDef facility in project.requiredResearchFacilities)
            {
                string label = DefLabel(facility);
                if (IsLinkedButInactive(facility, matching))
                {
                    label += " (" + "InactiveFacility".Translate() + ")";
                }
                AddLinkRow(facilities, DetailNodeType.UnlockedItem, facility, label);
            }
        }

        /// <summary>DrawResearchBenchFacilityRequirement's "(Inactive facility)" rule: linked to the bench, none of them active.</summary>
        private static bool IsLinkedButInactive(ThingDef facility, CompAffectedByFacilities bench)
        {
            if (bench == null)
            {
                return false;
            }
            bool linked = false;
            foreach (Thing thing in bench.LinkedFacilitiesListForReading)
            {
                if (thing.def != facility)
                {
                    continue;
                }
                if (bench.IsFacilityActive(thing))
                {
                    return false;
                }
                linked = true;
            }
            return linked;
        }

        private static void AddStudyRequirements(InspectionTreeItem root, ResearchProjectDef project)
        {
            if (project.RequiredAnalyzedThingCount <= 0)
            {
                return;
            }
            InspectionTreeItem section = AddDetailSection(root, "StudyRequirements".Translate());
            foreach (ThingDef analyzed in project.requiredAnalyzed)
            {
                AddLinkRow(section, DetailNodeType.UnlockedItem, analyzed, DefLabel(analyzed));
            }
        }

        /// <summary>DrawUnlockableHyperlinks: up to twenty tiles, then a "+N more" line.</summary>
        private void AddUnlocks(InspectionTreeItem root, ResearchProjectDef project)
        {
            List<Def> unlocks = SrrCompat.Unlocks(window, project);
            if (unlocks.Count == 0)
            {
                return;
            }
            InspectionTreeItem section = AddDetailSection(root, "Unlocks".Translate());
            int shown = System.Math.Min(unlocks.Count, MaxUnlockTiles);
            for (int i = 0; i < shown; i++)
            {
                AddLinkRow(section, DetailNodeType.UnlockedItem, unlocks[i], DefLabel(unlocks[i]));
            }
            if (unlocks.Count > shown)
            {
                AddDetailRow(section, new SrrNode(SrrNodeKind.Note), CompatText.ModArgs("CM_Semi_Random_Research_MoreUnlocks", unlocks.Count - shown));
            }
        }

        /// <summary>DrawContentSource draws only in dev mode, and only for projects outside Core.</summary>
        private static void AddContentSource(InspectionTreeItem root, ResearchProjectDef project)
        {
            ModContentPack pack = project.modContentPack;
            if (!Prefs.DevMode || pack == null || pack.IsCoreMod)
            {
                return;
            }
            ExpansionDef expansion = ModLister.AllExpansions.Find(e => e.linkedMod == pack.PackageId);
            string source = expansion != null
                ? (string)"RimWorldAccess.Research.Detail.ContentSourceWithExpansion".Translate(pack.Name, expansion.LabelCap)
                : pack.Name;
            AddDetailRow(root, new SrrNode(SrrNodeKind.Note),
                "RimWorldAccess.Compat.SemiRandomResearch.LabeledList".Translate("Stat_Source_Label".Translate(), source));
        }

        /// <summary>DrawDependentResearch: each row's hover text names what else it still needs, or says this is the last.</summary>
        private void AddRequiredFor(InspectionTreeItem root, ResearchProjectDef project)
        {
            List<ResearchProjectDef> dependents = SrrCompat.Dependents(window, project);
            if (dependents.Count == 0)
            {
                return;
            }
            InspectionTreeItem section = AddDetailSection(root, CompatText.ModText("CM_Semi_Random_Research_RequiredForResearch"));
            foreach (ResearchProjectDef dependent in dependents)
            {
                string others = SrrCompat.OtherUnfinishedPrerequisites(window, dependent, project);
                InspectionTreeItem row = AddLinkRow(section, DetailNodeType.ResearchItem, dependent, SrrCompat.Label(dependent));
                row.Description = string.IsNullOrEmpty(others)
                    ? CompatText.ModText("CM_Semi_Random_Research_FinalResearchPrerequisite")
                    : CompatText.ModArgs("CM_Semi_Random_Research_AlsoRequires", others);
            }
        }

        private static string DefLabel(Def def)
        {
            return def.label.NullOrEmpty() ? def.defName : def.LabelCap.ToString();
        }

        private static InspectionTreeItem AddDetailSection(InspectionTreeItem root, string label)
        {
            var section = new InspectionTreeItem
            {
                Type = InspectionTreeItem.ItemType.Category,
                Label = label,
                Data = DetailNodeType.Category,
                IndentLevel = 0,
                IsExpandable = true,
                IsExpanded = false,
                Parent = root,
            };
            root.Children.Add(section);
            return section;
        }

        private static InspectionTreeItem AddLinkRow(InspectionTreeItem parent, DetailNodeType type, Def def, string label)
        {
            var row = new InspectionTreeItem
            {
                Type = InspectionTreeItem.ItemType.Item,
                Label = label,
                Data = type,
                LinkedDef = def,
                IndentLevel = parent.IndentLevel + 1,
                Parent = parent,
            };
            parent.Children.Add(row);
            return row;
        }

        private static void AddDetailRow(InspectionTreeItem parent, SrrNode node, string label)
        {
            parent.Children.Add(new InspectionTreeItem
            {
                Type = InspectionTreeItem.ItemType.DetailText,
                Label = label,
                Data = node,
                IndentLevel = parent.IndentLevel + 1,
                Parent = parent,
            });
        }
    }
}
