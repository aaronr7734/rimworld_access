using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorldAccess.Shell;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace RimWorldAccess
{
    /// <summary>
    /// Reflection surface for Rimbody's per-pawn physique component and its body info window.
    /// Muscle and fat share one shape: a current amount, a goal, and whether the goal is in use.
    /// </summary>
    internal static class RimbodyCompat
    {
        /// <summary>The ceiling RimbodyCardUtility gives both amounts and both goal sliders.</summary>
        public const float MaxAmount = 50f;

        public static readonly bool Ready;
        public static readonly Type WindowType;

        private static readonly ConstructorInfo windowCtor;
        private static readonly FieldInfo windowPawnField;
        private static readonly Type compType;
        private static readonly PropertyInfo hasPhysiqueProperty;
        private static readonly PropertyInfo gainMaxProperty;
        private static readonly FieldInfo gainField;
        private static readonly FieldInfo partFatigueField;
        private static readonly FieldInfo exhaustionField;
        private static readonly FieldInfo muscleField;
        private static readonly FieldInfo fatField;
        private static readonly FieldInfo muscleGoalField;
        private static readonly FieldInfo fatGoalField;
        private static readonly FieldInfo useMuscleGoalField;
        private static readonly FieldInfo useFatGoalField;
        private static readonly MethodInfo resetBodyMethod;
        private static readonly FieldInfo editModeField;
        private static readonly FieldInfo useFatigueField;
        private static readonly FieldInfo useExhaustionField;

        static RimbodyCompat()
        {
            var surface = new ReflectionSurface("Rimbody");
            WindowType = surface.Type("Maux36.Rimbody.Dialog_ViewRimobdy");
            windowCtor = surface.Constructor(WindowType, new[] { typeof(Pawn) });
            // A primary-constructor capture, so its name is compiler-generated.
            windowPawnField = surface.Required("Dialog_ViewRimobdy pawn field",
                WindowType == null ? null : AccessTools.GetDeclaredFields(WindowType).Find(f => f.FieldType == typeof(Pawn)));

            compType = surface.Type("Maux36.Rimbody.CompPhysique");
            hasPhysiqueProperty = surface.Property(compType, "HasPhysique");
            gainMaxProperty = surface.Property(compType, "gainMax");
            gainField = surface.Field(compType, "gain");
            partFatigueField = surface.Field(compType, "partFatigue");
            exhaustionField = surface.Field(compType, "exhaustion");
            muscleField = surface.Field(compType, "MuscleMass");
            fatField = surface.Field(compType, "BodyFat");
            muscleGoalField = surface.Field(compType, "MuscleGoal");
            fatGoalField = surface.Field(compType, "FatGoal");
            useMuscleGoalField = surface.Field(compType, "useMuscleGoal");
            useFatGoalField = surface.Field(compType, "useFatgoal");
            resetBodyMethod = surface.Method(compType, "ResetBody");

            editModeField = surface.Field(surface.Type("Maux36.Rimbody.RimbodyCardUtility"), "editMode");
            Type settingsType = surface.Type("Maux36.Rimbody.RimbodySettings");
            useFatigueField = surface.Field(settingsType, "useFatigue");
            useExhaustionField = surface.Field(settingsType, "useExhaustion");
            Ready = surface.Ready;
        }

        public static bool EditMode => (bool)editModeField.GetValue(null);

        public static bool UseFatigue => (bool)useFatigueField.GetValue(null);

        public static bool UseExhaustion => (bool)useExhaustionField.GetValue(null);

        public static ThingComp PhysiqueOf(Pawn pawn)
        {
            return pawn?.AllComps?.Find(c => compType.IsInstanceOfType(c));
        }

        public static bool HasPhysique(Pawn pawn)
        {
            ThingComp comp = PhysiqueOf(pawn);
            return comp != null && (bool)hasPhysiqueProperty.GetValue(comp);
        }

        public static Pawn PawnOf(Window window)
        {
            return (Pawn)windowPawnField.GetValue(window);
        }

        /// <summary>Vehicle A: the card icon's own handler.</summary>
        public static void OpenWindow(Pawn pawn)
        {
            SoundDefOf.InfoCard_Open.PlayOneShotOnCamera();
            Find.WindowStack.Add((Window)windowCtor.Invoke(new object[] { pawn }));
        }

        public static float Amount(ThingComp comp, bool muscle)
        {
            return (float)(muscle ? muscleField : fatField).GetValue(comp);
        }

        public static float Goal(ThingComp comp, bool muscle)
        {
            return (float)(muscle ? muscleGoalField : fatGoalField).GetValue(comp);
        }

        public static bool UsesGoal(ThingComp comp, bool muscle)
        {
            return (bool)(muscle ? useMuscleGoalField : useFatGoalField).GetValue(comp);
        }

        /// <summary>How full the thin bar above the muscle bar is, 0 to 1.</summary>
        public static float GainFraction(ThingComp comp)
        {
            return Mathf.Clamp01((float)gainField.GetValue(comp) / (float)gainMaxProperty.GetValue(comp));
        }

        /// <summary>The body diagram's tooltip, with the mod's own scaling and format.</summary>
        public static string FatigueText(ThingComp comp)
        {
            var parts = (IEnumerable<float>)partFatigueField.GetValue(comp);
            return CompatText.ModArgs("RimbodyFatigueTooltip",
                parts.Select(p => (NamedArgument)(100f * p / 10f).ToString("F1")).ToArray());
        }

        public static string ExhaustionText(ThingComp comp)
        {
            return CompatText.ModArgs("RimbodyExhaustionTooltip", ((float)exhaustionField.GetValue(comp)).ToString("F1"));
        }

        public static void ToggleGoal(ThingComp comp, bool muscle)
        {
            // MUTATION-C: mirrors RimbodyCardUtility.DrawRimbodyCard's goal Widgets.Checkbox; a by-ref field write inside the draw, with no callable method.
            (muscle ? useMuscleGoalField : useFatGoalField).SetValue(comp, !UsesGoal(comp, muscle));
        }

        public static void SetGoal(ThingComp comp, bool muscle, float value)
        {
            // MUTATION-C: mirrors RimbodyCardUtility.DrawRimbodyCard's goal slider, its 0 to 50 range and one-decimal rounding; written inline in the draw.
            (muscle ? muscleGoalField : fatGoalField).SetValue(comp, Rounded(value));
        }

        public static void SetAmount(ThingComp comp, bool muscle, float value)
        {
            // MUTATION-C: mirrors RimbodyCardUtility.DrawRimbodyCard's edit mode clicks, a field write followed by ResetBody; written inline in the draw.
            (muscle ? muscleField : fatField).SetValue(comp, Rounded(value));
            ResetBody(comp);
        }

        /// <summary>Vehicle A: what the edit mode refresh icon calls.</summary>
        public static void ResetBody(ThingComp comp)
        {
            resetBodyMethod.Invoke(comp, null);
        }

        private static float Rounded(float value)
        {
            return (float)Math.Round(Mathf.Clamp(value, 0f, MaxAmount), 1);
        }
    }
}
