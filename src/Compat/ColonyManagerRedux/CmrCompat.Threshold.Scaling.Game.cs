using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace RimWorldAccess
{
    internal static partial class CmrCompat
    {
        /// <summary>
        /// How a trigger's target is set: not at all ("No threshold"), a fixed count, or an amount
        /// per colonist, tamed animal, bed or other unit. Bound apart from the rest of the trigger,
        /// so a rename here costs only these rows. Every write goes through the property or method
        /// the mod's own widget calls.
        /// </summary>
        internal static partial class Threshold
        {
            public const string NoThresholdKey = "ColonyManagerRedux.Threshold.NoThreshold";

            private static bool scalingReady;

            private static object noThresholdOp;
            private static object fixedMode;
            private static object scaledMode;
            private static MethodInfo hasThresholdGetter;
            private static MethodInfo defaultOpGetter;
            private static MethodInfo statusTooltipGetter;
            private static MethodInfo targetLabelGetter;
            private static MethodInfo shortTargetLabelGetter;
            private static MethodInfo targetModeSetter;
            private static MethodInfo isScaledGetter;
            private static MethodInfo scalerGetter;
            private static MethodInfo scaleWithMethod;
            private static MethodInfo scaleCountGetter;
            private static MethodInfo scaledSliderMaxMethod;
            private static MethodInfo targetPerUnitGetter;
            private static MethodInfo targetPerUnitSetter;
            private static MethodInfo targetBaseGetter;
            private static MethodInfo targetBaseSetter;
            private static MethodInfo scaledFormulaGetter;
            private static MemberInfo modeLabelWidth;
            private static MethodInfo allowsBuildingsGetter;
            private static MethodInfo countInstalledGetter;
            private static MethodInfo countInstalledSetter;

            private static MethodInfo scalersInOrderGetter;
            private static FieldInfo scalerDefField;
            private static MethodInfo scalerPluralGetter;
            private static MethodInfo unitLabelGetter;
            private static MethodInfo unitLabelPluralGetter;
            private static MethodInfo scalerDescriptionGetter;

            private static Type peopleScalerType;
            private static Type countedPeopleType;
            private static MethodInfo countedPeopleGetter;
            private static MethodInfo countedPeopleSetter;

            private static Type bedsScalerType;
            private static MethodInfo countedBedsGetter;
            private static MethodInfo countedBedsSetter;
            private static MethodInfo bedKindsShownGetter;

            private static Type animalsScalerType;
            private static FieldInfo animalDietsField;
            private static MethodInfo animalRacesMethod;
            private static MethodInfo animalSelectionGetter;
            private static MethodInfo animalDietGetter;
            private static MethodInfo animalRaceGetter;
            private static MethodInfo selectAllAnimalsMethod;
            private static MethodInfo selectDietMethod;
            private static MethodInfo selectRaceMethod;

            private static bool BindScaling(Type opsType)
            {
                var surface = new ReflectionSurface("CmrCompat.Threshold.Scaling");

                noThresholdOp = surface.EnumValue(opsType, "NoThreshold");
                hasThresholdGetter = Getter(surface.Property(triggerType, "HasThreshold"));
                defaultOpGetter = Getter(surface.Property(triggerType, "DefaultOp"));
                statusTooltipGetter = Getter(surface.Property(triggerType, "StatusTooltip"));
                targetLabelGetter = Getter(surface.Property(triggerType, "TargetLabel"));
                shortTargetLabelGetter = Getter(surface.Property(triggerType, "ShortTargetLabel"));

                PropertyInfo mode = surface.Property(triggerType, "TargetMode");
                targetModeSetter = surface.Required("Trigger_Threshold.TargetMode setter", Setter(mode));
                fixedMode = surface.EnumValue(mode != null ? mode.PropertyType : null, "Fixed");
                scaledMode = surface.EnumValue(mode != null ? mode.PropertyType : null, "Scaled");
                isScaledGetter = Getter(surface.Property(triggerType, "IsScaled"));
                scalerGetter = Getter(surface.Property(triggerType, "Scaler"));
                scaleCountGetter = Getter(surface.Property(triggerType, "ScaleCount"));
                scaledSliderMaxMethod = surface.Method(triggerType, "ScaledSliderMax",
                    new[] { typeof(int), typeof(int), typeof(float) });
                PropertyInfo perUnit = surface.Property(triggerType, "TargetPerUnit");
                targetPerUnitGetter = Getter(perUnit);
                targetPerUnitSetter = surface.Required("Trigger_Threshold.TargetPerUnit setter", Setter(perUnit));
                PropertyInfo targetBase = surface.Property(triggerType, "TargetBase");
                targetBaseGetter = Getter(targetBase);
                targetBaseSetter = surface.Required("Trigger_Threshold.TargetBase setter", Setter(targetBase));
                scaledFormulaGetter = Getter(surface.Property(triggerType, "ScaledFormula"));
                modeLabelWidth = ReflectionSurface.TryFieldOrProperty(triggerType, "TargetModeLabelWidth"); // only places the focus ring

                allowsBuildingsGetter = Getter(surface.Property(triggerType, "AllowsBuildings"));
                PropertyInfo countInstalled = surface.Property(triggerType, "CountInstalledBuildings");
                countInstalledGetter = Getter(countInstalled);
                countInstalledSetter = surface.Required("Trigger_Threshold.CountInstalledBuildings setter",
                    Setter(countInstalled));

                Type scalerDefType = surface.Type("ColonyManagerRedux.TargetScalerDef");
                scalersInOrderGetter = Getter(surface.Property(scalerDefType, "AllInOrder"));
                scalerPluralGetter = Getter(surface.Property(scalerDefType, "PluralLabel"));
                if (scalerDefType != null)
                {
                    scaleWithMethod = surface.Method(triggerType, "ScaleWith", new[] { scalerDefType });
                }
                Type scalerType = surface.Type("ColonyManagerRedux.TargetScaler");
                scalerDefField = surface.Field(scalerType, "def");
                unitLabelGetter = Getter(surface.Property(scalerType, "UnitLabel"));
                unitLabelPluralGetter = Getter(surface.Property(scalerType, "UnitLabelPlural"));
                scalerDescriptionGetter = Getter(surface.Property(scalerType, "Description"));

                peopleScalerType = surface.Type("ColonyManagerRedux.TargetScaler_Colonists");
                PropertyInfo people = surface.Property(peopleScalerType, "Counted");
                countedPeopleType = people != null ? people.PropertyType : null;
                countedPeopleGetter = Getter(people);
                countedPeopleSetter = surface.Required("TargetScaler_Colonists.Counted setter", Setter(people));

                bedsScalerType = surface.Type("ColonyManagerRedux.TargetScaler_Beds");
                PropertyInfo beds = surface.Property(bedsScalerType, "Counted");
                countedBedsGetter = Getter(beds);
                countedBedsSetter = surface.Required("TargetScaler_Beds.Counted setter", Setter(beds));
                bedKindsShownGetter = Getter(surface.Property(bedsScalerType, "KindsShown"));

                animalsScalerType = surface.Type("ColonyManagerRedux.TargetScaler_TamedAnimals");
                animalDietsField = surface.Field(animalsScalerType, "DietsInMenu");
                animalRacesMethod = surface.Method(animalsScalerType, "RacesInMenu");
                animalSelectionGetter = Getter(surface.Property(animalsScalerType, "Selection"));
                animalDietGetter = Getter(surface.Property(animalsScalerType, "Diet"));
                animalRaceGetter = Getter(surface.Property(animalsScalerType, "Race"));
                selectAllAnimalsMethod = surface.Method(animalsScalerType, "SelectAll", Type.EmptyTypes);
                selectDietMethod = surface.Method(animalsScalerType, "SelectDiet", new[] { typeof(DietCategory) });
                selectRaceMethod = surface.Method(animalsScalerType, "SelectRace", new[] { typeof(ThingDef) });

                return surface.Ready;
            }

            /// <summary>Whether a job's trigger is a threshold; livestock and power jobs have other kinds.</summary>
            public static bool IsTrigger(object trigger)
            {
                return ready && triggerType.IsInstanceOfType(trigger);
            }

            /// <summary>False only for a job set to "No threshold", which has no target to edit.</summary>
            public static bool HasThreshold(object trigger)
            {
                return !scalingReady || Flag(hasThresholdGetter, trigger, "HasThreshold");
            }

            /// <summary>The "No threshold" toggle's write: its operator, or back to the job's default one.</summary>
            public static void SetHasThreshold(object trigger, bool value)
            {
                SetOp(trigger, value ? Get(defaultOpGetter, trigger, "DefaultOp") : noThresholdOp);
            }

            public static string StatusTooltip(object trigger)
            {
                return Get(statusTooltipGetter, trigger, "StatusTooltip") as string ?? "";
            }

            /// <summary>The trigger's own operator-and-count label ("&lt; 500"), verbatim.</summary>
            public static string TargetLabel(object trigger)
            {
                return Get(targetLabelGetter, trigger, "TargetLabel") as string ?? "";
            }

            /// <summary><see cref="TargetLabel"/> with a scaled target worked out to its count, as the tooltips have it.</summary>
            public static string ShortTargetLabel(object trigger)
            {
                return Get(shortTargetLabelGetter, trigger, "ShortTargetLabel") as string ?? "";
            }

            public static bool CanScale
            {
                get { return scalingReady; }
            }

            public static bool IsScaled(object trigger)
            {
                return scalingReady && Flag(isScaledGetter, trigger, "IsScaled");
            }

            /// <summary>The setter carries the target across: the scaled amount comes out near the old count, and the reverse.</summary>
            public static void SetScaled(object trigger, bool value)
            {
                SetProperty(targetModeSetter, trigger, value ? scaledMode : fixedMode, "SetScaled");
            }

            /// <summary>Every unit a target can scale with, in the mod's menu order.</summary>
            public static List<Def> Scalers()
            {
                var defs = new List<Def>();
                if (scalingReady && Get(scalersInOrderGetter, null, "AllInOrder") is IEnumerable all)
                {
                    foreach (object def in all)
                    {
                        defs.Add((Def)def);
                    }
                }
                return defs;
            }

            public static object Scaler(object trigger)
            {
                return Get(scalerGetter, trigger, "Scaler");
            }

            public static Def ScalerDef(object trigger)
            {
                object scaler = Scaler(trigger);
                return scaler == null ? null : scalerDefField.GetValue(scaler) as Def;
            }

            /// <summary>The scaler's own plural, which unlike <see cref="UnitLabelPlural"/> ignores what it is set to count.</summary>
            public static string ScalerPlural(object trigger)
            {
                return Get(scalerPluralGetter, ScalerDef(trigger), "PluralLabel") as string ?? "";
            }

            public static void ScaleWith(object trigger, Def def)
            {
                Call(scaleWithMethod, trigger, new object[] { def }, "ScaleWith");
            }

            public static string UnitLabel(object scaler)
            {
                return Get(unitLabelGetter, scaler, "UnitLabel") as string ?? "";
            }

            public static string UnitLabelPlural(object scaler)
            {
                return Get(unitLabelPluralGetter, scaler, "UnitLabelPlural") as string ?? "";
            }

            public static string ScalerDescription(object scaler)
            {
                return Get(scalerDescriptionGetter, scaler, "Description") as string ?? "";
            }

            public static float TargetPerUnit(object trigger)
            {
                return Get(targetPerUnitGetter, trigger, "TargetPerUnit") is float value ? value : 0f;
            }

            public static void SetTargetPerUnit(object trigger, float value)
            {
                SetProperty(targetPerUnitSetter, trigger, value, "SetTargetPerUnit");
            }

            /// <summary>The scaled slider's upper end, which depends on how many units there are.</summary>
            public static int ScaledSliderMax(object trigger)
            {
                object count = Get(scaleCountGetter, trigger, "ScaleCount");
                return Call(scaledSliderMaxMethod, null,
                    new object[] { MaxUpperThreshold(trigger), count is int units ? units : 0, TargetPerUnit(trigger) },
                    "ScaledSliderMax") is int max ? max : 0;
            }

            public static int TargetBase(object trigger)
            {
                return Get(targetBaseGetter, trigger, "TargetBase") is int value ? value : 0;
            }

            public static void SetTargetBase(object trigger, int value)
            {
                SetProperty(targetBaseSetter, trigger, value, "SetTargetBase");
            }

            /// <summary>The mod's worked-out target, such as "Target: 10 × 5 colonists = 50".</summary>
            public static string ScaledFormula(object trigger)
            {
                return Get(scaledFormulaGetter, trigger, "ScaledFormula") as string ?? "";
            }

            /// <summary>The label column's width in the details window's target rows; needs the small font.</summary>
            public static float ModeLabelWidth(object trigger)
            {
                return modeLabelWidth != null && ReflectionSurface.ValueOf(modeLabelWidth, trigger) is float width ? width : 0f;
            }

            /// <summary>Whether the filter lets any building through, which is when the mod offers the installed-buildings toggle.</summary>
            public static bool AllowsBuildings(object trigger)
            {
                return scalingReady && Flag(allowsBuildingsGetter, trigger, "AllowsBuildings");
            }

            public static bool CountInstalledBuildings(object trigger)
            {
                return Flag(countInstalledGetter, trigger, "CountInstalledBuildings");
            }

            public static void SetCountInstalledBuildings(object trigger, bool value)
            {
                SetProperty(countInstalledSetter, trigger, value, "SetCountInstalledBuildings");
            }

            // Per-scaler settings. A scaler added by another mod has none of these and gets no rows.

            public static bool ScalesWithPeople(object scaler)
            {
                return peopleScalerType != null && peopleScalerType.IsInstanceOfType(scaler);
            }

            public static Array PeopleChoices()
            {
                return Enum.GetValues(countedPeopleType);
            }

            public static object CountedPeople(object scaler)
            {
                return Get(countedPeopleGetter, scaler, "Counted");
            }

            public static void SetCountedPeople(object scaler, object value)
            {
                SetProperty(countedPeopleSetter, scaler, value, "SetCountedPeople");
            }

            public static bool ScalesWithBeds(object scaler)
            {
                return bedsScalerType != null && bedsScalerType.IsInstanceOfType(scaler);
            }

            public static List<object> BedKindsShown(object scaler)
            {
                var kinds = new List<object>();
                if (Get(bedKindsShownGetter, scaler, "KindsShown") is IEnumerable shown)
                {
                    foreach (object kind in shown)
                    {
                        kinds.Add(kind);
                    }
                }
                return kinds;
            }

            public static bool CountsBedKind(object scaler, object kind)
            {
                return (Convert.ToInt32(Get(countedBedsGetter, scaler, "Counted")) & Convert.ToInt32(kind)) != 0;
            }

            public static void SetCountsBedKind(object scaler, object kind, bool value)
            {
                int counted = Convert.ToInt32(Get(countedBedsGetter, scaler, "Counted"));
                int flag = Convert.ToInt32(kind);
                SetProperty(countedBedsSetter, scaler,
                    Enum.ToObject(kind.GetType(), value ? counted | flag : counted & ~flag), "SetCountsBedKind");
            }

            public static bool ScalesWithAnimals(object scaler)
            {
                return animalsScalerType != null && animalsScalerType.IsInstanceOfType(scaler);
            }

            public static IEnumerable<DietCategory> AnimalDiets()
            {
                return (IEnumerable<DietCategory>)animalDietsField.GetValue(null);
            }

            public static List<ThingDef> AnimalRaces(object trigger, object scaler)
            {
                object job = Get(triggerJobGetter, trigger, "Job");
                object manager = Get(jobManagerGetter, job, "Manager");
                var races = Call(animalRacesMethod, scaler, new[] { manager }, "RacesInMenu") as IEnumerable<ThingDef>;
                return races == null ? new List<ThingDef>() : new List<ThingDef>(races);
            }

            /// <summary>What the animals scaler counts: a diet, a race, or null for every tamed animal.</summary>
            public static object CountedAnimals(object scaler)
            {
                object selection = Get(animalSelectionGetter, scaler, "Selection");
                switch (selection == null ? "" : selection.ToString())
                {
                    case "Diet":
                        return Get(animalDietGetter, scaler, "Diet");
                    case "Race":
                        return Get(animalRaceGetter, scaler, "Race");
                    default:
                        return null;
                }
            }

            /// <summary>Takes the same values <see cref="CountedAnimals"/> returns.</summary>
            public static void SetCountedAnimals(object scaler, object value)
            {
                if (value == null)
                {
                    Call(selectAllAnimalsMethod, scaler, new object[0], "SelectAll");
                }
                else if (value is ThingDef)
                {
                    Call(selectRaceMethod, scaler, new[] { value }, "SelectRace");
                }
                else
                {
                    Call(selectDietMethod, scaler, new[] { value }, "SelectDiet");
                }
            }
        }
    }
}
