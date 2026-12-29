using System.Collections.Generic;
using System.Linq;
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
        public static CmrDetailRegion BuildRegion(string name, object history)
        {
            var region = new CmrDetailRegion(name);
            AddOptionsRow(region, history);
            AddChapterRows(region, history, sign: 1, signed: false, sortByLatest: false);
            return region;
        }

        /// <summary>
        /// The cog <c>History.DrawPlot</c> draws while recording, as a picker holding its own float
        /// menu's options; the overlay's click-to-enable row in its place while recording is off.
        /// </summary>
        public static void AddOptionsRow(CmrDetailRegion region, object history)
        {
            if (AddRecordingDisabledRow(region) || !CmrCompat.History.DrawsOptions(history))
            {
                return;
            }
            region.Rows.Add(new CmrDetailRow
            {
                Label = ModText("ColonyManagerRedux.History.Period"),
                Role = ElementRole.ComboBox,
                Value = () => PeriodLabel(CmrCompat.History.PeriodShown(history)),
                // The periods lead the menu; what follows leaves this row's value alone, so nothing echoes it.
                Choices = () => CmrCompat.History.OptionsMenu(history)
                    .Select((option, index) => new CmrPickerChoice(option.Label, option.action,
                        confirmation: index < CmrCompat.History.PeriodCount() ? null : "")).ToList(),
            });
        }

        /// <summary>The cog of a Power tab plot, whose menu is a single option because one button sets the period for all three.</summary>
        public static void AddCopyRow(CmrDetailRegion region, object history, int sign)
        {
            if (AddRecordingDisabledRow(region))
            {
                return;
            }
            foreach (FloatMenuOption option in CmrCompat.History.OptionsMenu(history, sign, copyOnly: true))
            {
                region.Rows.Add(new CmrDetailRow
                {
                    Label = option.Label,
                    Role = ElementRole.Button,
                    Activate = option.action,
                    OpensWindow = true, // the mod's own message announces the copy
                });
            }
        }

        private static bool AddRecordingDisabledRow(CmrDetailRegion region)
        {
            if (CmrCompat.History.RecordsHistory())
            {
                return false;
            }
            region.Rows.Add(new CmrDetailRow
            {
                Label = ModText("ColonyManagerRedux.History.HistoryRecordingDisabled").CapitalizeFirst(),
                Tooltip = () => ModText("ColonyManagerRedux.History.ClickToEnableHistoryRecording").CapitalizeFirst(),
                Role = ElementRole.Button,
                Activate = CmrCompat.History.EnableRecording,
            });
            return true;
        }

        public static string PeriodLabel(int period)
        {
            return ModText("ColonyManagerRedux.History.PeriodShown." + CmrCompat.History.PeriodName(period))
                .CapitalizeFirst();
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
