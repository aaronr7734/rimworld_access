using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using RimWorld;
using UnityEngine;
using Verse;
using static RimWorldAccess.Shell.CompatText;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// The rows over one threshold trigger, shared by the job tabs and the threshold details window.
    /// They take the trigger, not its job: a livestock job's meat target is a second trigger beside
    /// the job's own.
    /// </summary>
    internal static class CmrThresholdRows
    {
        private const string ScaledKey = "ColonyManagerRedux.Threshold.Scaled";
        private const string TargetModeKey = "ColonyManagerRedux.Threshold.TargetMode";

        private static readonly TextFieldSpec AmountSpec = new TextFieldSpec(
            labelKey: null,
            minLength: 0,
            allowedChars: new Regex("^[0-9]*[.,]?[0-9]*$"));

        /// <summary>
        /// The run <c>Trigger_Threshold.DrawTriggerConfig</c> draws: the line that opens the details
        /// window, the target its slider sets, and the count toggles. With no threshold the mod swaps
        /// the tab's own wording for the trigger's status and drops the slider.
        /// </summary>
        public static void AddTriggerConfig(List<CmrDetailRow> rows, string section, object trigger,
            Func<string> openerLabel, Func<string> openerTooltip, Action openDetails)
        {
            bool hasThreshold = CmrCompat.Threshold.HasThreshold(trigger);
            rows.Add(new CmrDetailRow
            {
                Label = Flatten(hasThreshold ? openerLabel() : CmrCompat.Threshold.StatusTooltip(trigger)),
                Tooltip = () => Flatten(CmrCompat.Threshold.WithCountFailureNote(trigger, hasThreshold
                    ? WithFormula(trigger, openerTooltip())
                    : ModArgs("ColonyManagerRedux.Thresholds.AlwaysActiveTooltip",
                        CmrCompat.Threshold.CurrentCountLabel(trigger)))),
                Role = ElementRole.Button,
                SectionTitle = section,
                Activate = openDetails,
                OpensWindow = true,
            });
            if (hasThreshold)
            {
                rows.Add(CmrCompat.Threshold.IsScaled(trigger)
                    ? AmountRow(section, trigger)
                    : CountRow(section, trigger, () => CmrCompat.Threshold.TargetLabel(trigger)));
            }
            rows.Add(CmrTabRows.Toggle(section, "ColonyManagerRedux.Threshold.AllowAnyThreshold",
                () => CmrCompat.Threshold.AllowAnyThreshold(trigger),
                value => CmrCompat.Threshold.SetAllowAnyThreshold(trigger, value)));
            AddCountToggles(rows, section, trigger);
        }

        private static string WithFormula(object trigger, string tooltip)
        {
            return CmrCompat.Threshold.IsScaled(trigger)
                ? tooltip + "\n\n" + CmrCompat.Threshold.ScaledFormula(trigger)
                : tooltip;
        }

        public static void AddCountToggles(List<CmrDetailRow> rows, string section, object trigger)
        {
            rows.Add(CmrTabRows.Toggle(section, "ColonyManagerRedux.Threshold.CountAllOnMap",
                () => CmrCompat.Threshold.CountAllOnMap(trigger),
                value => CmrCompat.Threshold.SetCountAllOnMap(trigger, value)));
            if (CmrCompat.Threshold.AllowsBuildings(trigger))
            {
                rows.Add(CmrTabRows.Toggle(section, "ColonyManagerRedux.Threshold.CountInstalledBuildings",
                    () => CmrCompat.Threshold.CountInstalledBuildings(trigger),
                    value => CmrCompat.Threshold.SetCountInstalledBuildings(trigger, value)));
            }
        }

        /// <summary>
        /// A fixed target. Stepping covers the slider's 0..maximum range; typing is unbounded, because
        /// the mod's own field takes any count and raises the maximum to match.
        /// </summary>
        public static CmrDetailRow CountRow(string section, object trigger, Func<string> value,
            Func<string> tooltip = null)
        {
            Func<int> current = () => CmrCompat.Threshold.TargetCount(trigger);
            Func<int> max = () => CmrCompat.Threshold.MaxUpperThreshold(trigger);
            return new CmrDetailRow
            {
                Label = "RimWorldAccess.Cmr.Threshold.TargetCountRow".Translate(),
                Tooltip = tooltip,
                Role = ElementRole.Stepper,
                SectionTitle = section,
                Value = value,
                CanAdjust = direction => direction < 0 ? current() > 0 : current() < max(),
                Adjust = direction => CmrCompat.Threshold.SetTargetCount(trigger,
                    Mathf.RoundToInt(SliderStep.Stepped(current(), direction, 0f, max(), -1f))),
                Numeric = new CmrNumericSpec
                {
                    Min = 0,
                    Max = int.MaxValue,
                    Current = current,
                    Apply = count => CmrCompat.Threshold.SetTargetCount(trigger, count),
                },
            };
        }

        /// <summary>A scaled target's amount per unit: stepped in whole numbers, which is all the slider gives, and typed with up to two decimals as the field is.</summary>
        public static CmrDetailRow AmountRow(string section, object trigger)
        {
            string unit = CmrCompat.Threshold.UnitLabel(CmrCompat.Threshold.Scaler(trigger));
            Func<float> current = () => CmrCompat.Threshold.TargetPerUnit(trigger);
            Func<int> max = () => CmrCompat.Threshold.ScaledSliderMax(trigger);
            Func<string> text = () => current().ToString("0.##", CultureInfo.InvariantCulture);
            return new CmrDetailRow
            {
                Label = ModArgs(ScaledKey + ".Amount", unit),
                Tooltip = () => Flatten(ModArgs(ScaledKey + ".Amount.Tip", unit)),
                Role = ElementRole.Stepper,
                SectionTitle = section,
                Value = text,
                CanAdjust = direction => direction < 0 ? current() > 0f : current() < max(),
                Adjust = direction => CmrCompat.Threshold.SetTargetPerUnit(trigger, Mathf.Clamp(
                    direction > 0 ? Mathf.Floor(current()) + 1f : Mathf.Ceil(current()) - 1f, 0f, max())),
                Text = new CmrTextSpec
                {
                    Current = text,
                    Apply = typed =>
                    {
                        if (float.TryParse(typed.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                            CultureInfo.InvariantCulture, out float amount) && !float.IsInfinity(amount))
                        {
                            CmrCompat.Threshold.SetTargetPerUnit(trigger, amount);
                        }
                    },
                    Field = AmountSpec,
                },
            };
        }

        /// <summary>The count a scaled target adds on top, whatever the number of units.</summary>
        public static CmrDetailRow BaseRow(string section, object trigger)
        {
            Func<int> current = () => CmrCompat.Threshold.TargetBase(trigger);
            return new CmrDetailRow
            {
                Label = ModText(ScaledKey + ".Base"),
                Tooltip = () => Flatten(ModArgs(ScaledKey + ".Base.Tip",
                    CmrCompat.Threshold.UnitLabelPlural(CmrCompat.Threshold.Scaler(trigger)))),
                Role = ElementRole.Stepper,
                SectionTitle = section,
                Value = () => current().ToString(CultureInfo.InvariantCulture),
                CanAdjust = direction => direction > 0 || current() > 0,
                Adjust = direction => CmrCompat.Threshold.SetTargetBase(trigger, Math.Max(0, current() + direction)),
                Numeric = new CmrNumericSpec
                {
                    Min = 0,
                    Max = int.MaxValue,
                    Current = current,
                    Apply = value => CmrCompat.Threshold.SetTargetBase(trigger, value),
                },
            };
        }

        /// <summary>The menu of units to scale with, led by "Fixed amount" where the mod's menu has it.</summary>
        public static CmrDetailRow TargetModeRow(string section, object trigger, bool includeFixed)
        {
            var choices = new List<CmrPickerChoice>();
            var units = new List<Def>();
            if (includeFixed)
            {
                units.Add(null);
                choices.Add(new CmrPickerChoice(ModText(TargetModeKey + ".Fixed"),
                    () => CmrCompat.Threshold.SetScaled(trigger, false)));
            }
            foreach (Def scaler in CmrCompat.Threshold.Scalers())
            {
                Def unit = scaler;
                units.Add(unit);
                choices.Add(new CmrPickerChoice(ModArgs(TargetModeKey + ".Per", unit.label),
                    () => CmrCompat.Threshold.ScaleWith(trigger, unit)));
            }
            return ChoiceRow(section, ModText(TargetModeKey), delegate
                {
                    string tip = ModText(TargetModeKey + ".Tip");
                    return Flatten(CmrCompat.Threshold.IsScaled(trigger)
                        ? tip + "\n\n" + CmrCompat.Threshold.ScalerDescription(CmrCompat.Threshold.Scaler(trigger))
                        : tip);
                }, choices,
                () => units.IndexOf(CmrCompat.Threshold.IsScaled(trigger)
                    ? CmrCompat.Threshold.ScalerDef(trigger)
                    : null));
        }

        /// <summary>The chosen unit's own settings: which people, which animals, or which beds count.</summary>
        public static List<CmrDetailRow> ScalerRows(string section, object trigger)
        {
            var rows = new List<CmrDetailRow>();
            object scaler = CmrCompat.Threshold.Scaler(trigger);
            if (CmrCompat.Threshold.ScalesWithPeople(scaler))
            {
                rows.Add(PeopleRow(section, scaler));
            }
            else if (CmrCompat.Threshold.ScalesWithAnimals(scaler))
            {
                rows.Add(AnimalsRow(section, trigger, scaler));
            }
            else if (CmrCompat.Threshold.ScalesWithBeds(scaler))
            {
                foreach (object shown in CmrCompat.Threshold.BedKindsShown(scaler))
                {
                    object kind = shown;
                    rows.Add(CmrTabRows.Toggle(section, ScaledKey + ".Beds." + kind,
                        () => CmrCompat.Threshold.CountsBedKind(scaler, kind),
                        value => CmrCompat.Threshold.SetCountsBedKind(scaler, kind, value)));
                }
            }
            return rows;
        }

        private static CmrDetailRow PeopleRow(string section, object scaler)
        {
            string key = ScaledKey + ".People.Count";
            var values = new List<object>();
            var choices = new List<CmrPickerChoice>();
            foreach (object value in CmrCompat.Threshold.PeopleChoices())
            {
                object people = value;
                values.Add(people);
                choices.Add(new CmrPickerChoice(ModText(key + "." + people),
                    () => CmrCompat.Threshold.SetCountedPeople(scaler, people)));
            }
            return ChoiceRow(section, ModText(key), ModTip(key + ".Tip"), choices,
                () => values.IndexOf(CmrCompat.Threshold.CountedPeople(scaler)));
        }

        private static CmrDetailRow AnimalsRow(string section, object trigger, object scaler)
        {
            string key = ScaledKey + ".Animals.Count";
            var values = new List<object>();
            var choices = new List<CmrPickerChoice>();
            Action<string, object> add = (label, value) =>
            {
                values.Add(value);
                choices.Add(new CmrPickerChoice(label,
                    () => CmrCompat.Threshold.SetCountedAnimals(scaler, value)));
            };
            add(CmrCompat.Threshold.ScalerPlural(trigger).CapitalizeFirst(), null);
            foreach (DietCategory diet in CmrCompat.Threshold.AnimalDiets())
            {
                add(ModText(ScaledKey + ".Animals.Diet." + diet + ".Plural").CapitalizeFirst(), diet);
            }
            foreach (ThingDef race in CmrCompat.Threshold.AnimalRaces(trigger, scaler))
            {
                add(race.LabelCap, race);
            }
            return ChoiceRow(section, ModText(key), ModTip(key + ".Tip"), choices,
                () => values.IndexOf(CmrCompat.Threshold.CountedAnimals(scaler)));
        }

        /// <summary>A single-select control: Left and Right walk the choices, Enter opens them as a menu.</summary>
        public static CmrDetailRow ChoiceRow(string section, string label, Func<string> tooltip,
            List<CmrPickerChoice> choices, Func<int> current)
        {
            return new CmrDetailRow
            {
                Label = label,
                Tooltip = tooltip,
                Role = ElementRole.ComboBox,
                SectionTitle = section,
                Value = () =>
                {
                    int index = current();
                    return index < 0 ? "" : choices[index].Label;
                },
                CanAdjust = direction =>
                {
                    // A choice that has since gone away (index -1) steps back onto the first one.
                    int next = current() < 0 ? 0 : current() + direction;
                    return next >= 0 && next < choices.Count;
                },
                Adjust = direction => choices[current() < 0 ? 0 : current() + direction].Choose(),
                Choices = () => choices,
            };
        }
    }
}
