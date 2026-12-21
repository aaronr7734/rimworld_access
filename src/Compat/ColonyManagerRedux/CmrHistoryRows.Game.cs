using System.Collections.Generic;
using Verse;
using static RimWorldAccess.Shell.CompatText;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// The rows a Colony Manager Redux history graph carries: the plot's options cog, the disabled
    /// overlay that stands in for it while recording is off, and one row per chapter (its label, then
    /// its latest count over its highest), all read through <see cref="CmrCompat.History"/>.
    /// </summary>
    internal static class CmrHistoryRows
    {
        /// <summary>
        /// The cog <c>History.DrawPlot</c> draws while recording, as a picker holding its own float
        /// menu's options; the overlay's click-to-enable row in its place while recording is off.
        /// Null for a plot drawn without options.
        /// </summary>
        public static CmrDetailRow OptionsRow(object history)
        {
            if (!CmrCompat.History.RecordsHistory())
            {
                return new CmrDetailRow
                {
                    Label = ModText("ColonyManagerRedux.History.HistoryRecordingDisabled").CapitalizeFirst(),
                    Tooltip = () => ModText("ColonyManagerRedux.History.ClickToEnableHistoryRecording").CapitalizeFirst(),
                    Role = ElementRole.Button,
                    Activate = CmrCompat.History.EnableRecording,
                };
            }
            if (!CmrCompat.History.DrawsOptions(history))
            {
                return null;
            }
            return new CmrDetailRow
            {
                Label = ModText("ColonyManagerRedux.History.Period"),
                Role = ElementRole.ComboBox,
                Value = () => PeriodLabel(CmrCompat.History.PeriodShown(history)),
                Choices = () => OptionChoices(history),
            };
        }

        public static string PeriodLabel(int period)
        {
            return ModText("ColonyManagerRedux.History.PeriodShown." + CmrCompat.History.PeriodName(period))
                .CapitalizeFirst();
        }

        /// <summary>History.DrawPlot's cog menu, in its order and with its own option labels.</summary>
        private static List<CmrPickerChoice> OptionChoices(object history)
        {
            var choices = new List<CmrPickerChoice>();
            string periodWord = ModText("ColonyManagerRedux.History.Period");
            int count = CmrCompat.History.PeriodCount();
            for (int i = 0; i < count; i++)
            {
                int index = i;
                choices.Add(new CmrPickerChoice(periodWord + ": " + PeriodLabel(index),
                    () => CmrCompat.History.SetPeriodShown(history, index)));
            }
            if (CmrCompat.History.OffersLegendToggle(history))
            {
                choices.Add(new CmrPickerChoice(ModText("ColonyManagerRedux.History.ShowHideLegend"),
                    () => CmrCompat.History.ToggleInlineLegend(history)));
            }
            choices.Add(new CmrPickerChoice(ModText("ColonyManagerRedux.History.ClearThisJob"),
                () => Find.WindowStack.Add(new Dialog_Confirm(
                    ModText("ColonyManagerRedux.History.ClearThisJob.Confirm"),
                    () => CmrCompat.History.Clear(history)))));
            return choices;
        }

        /// <summary>
        /// One row per chapter. A signed panel keeps the chapters with a count of that sign and orders
        /// them by latest count, as DetailedLegendRenderer does; an unsigned one keeps storage order
        /// unless <paramref name="sortByLatest"/>.
        /// </summary>
        public static void AddChapterRows(CmrDetailRegion region, object history, int sign, bool signed,
            bool sortByLatest)
        {
            int period = CmrCompat.History.PeriodShown(history);
            var chapters = new List<object>();
            foreach (object chapter in CmrCompat.History.Chapters(history))
            {
                if (!signed || CmrCompat.History.ChapterHasSign(chapter, period, sign))
                {
                    chapters.Add(chapter);
                }
            }
            if (chapters.Count == 0)
            {
                region.Rows.Add(new CmrDetailRow { Label = ModText("ColonyManagerRedux.History.NoChapters") });
                return;
            }
            if (signed || sortByLatest)
            {
                chapters.Sort((a, b) =>
                    CmrCompat.History.ChapterLastCount(b, period) * sign
                        - CmrCompat.History.ChapterLastCount(a, period) * sign);
            }
            foreach (object chapter in chapters)
            {
                object current = chapter;
                region.Rows.Add(new CmrDetailRow
                {
                    Label = Flatten(CmrCompat.History.ChapterLabel(current)),
                    Value = () => ChapterValue(history, current, sign),
                    InfoCardDef = CmrCompat.History.ChapterThingDef(current),
                });
            }
        }

        private static string ChapterValue(object history, object chapter, int sign)
        {
            int period = CmrCompat.History.PeriodShown(history);
            string suffix = CmrCompat.History.ChapterSuffix(chapter) ?? CmrCompat.History.YAxisSuffix(history);
            string last = CmrCompat.History.FormatCount(CmrCompat.History.ChapterLastCount(chapter, period) * sign, suffix);
            string max = CmrCompat.History.FormatCount(CmrCompat.History.ChapterTrueMax(chapter), suffix);
            return last + " / " + max;
        }
    }
}
