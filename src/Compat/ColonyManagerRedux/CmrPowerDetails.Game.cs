using System.Collections.Generic;
using Verse;
using static RimWorldAccess.Shell.CompatText;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// The Power tab's detail rows. The mod draws three history graphs here (overview, consumption,
    /// production); each region carries the shared <see cref="CmrHistoryRows"/> for its graph: the
    /// overview's own period button, which writes both histories
    /// (<c>ManagerTab_Power.DrawOverview</c>), or the consumption and production plots' own options
    /// cog, then the legend's chapter rows.
    /// </summary>
    internal sealed class CmrPowerDetails : ICmrJobDetailsProvider
    {
        public bool Handles(object tab)
        {
            return CmrCompat.Power.HandlesTab(tab);
        }

        public List<CmrDetailRegion> Build(object tab, object job)
        {
            var regions = new List<CmrDetailRegion>();
            if (tab == null || job == null || !CmrCompat.Power.Ready)
            {
                return regions;
            }

            object overall = CmrCompat.Power.OverallHistory(job);
            object trading = CmrCompat.Power.TradingHistory(job);

            if (overall != null)
            {
                var region = new CmrDetailRegion("RimWorldAccess.Cmr.Power.OverallRegion".Translate());
                region.Rows.Add(PeriodRow(overall, trading));
                CmrHistoryRows.AddChapterRows(region, overall, sign: 1, signed: false, sortByLatest: true);
                regions.Add(region);
            }
            if (trading != null)
            {
                regions.Add(BuildSigned("RimWorldAccess.Cmr.Power.ConsumptionRegion".Translate(), trading, -1));
                regions.Add(BuildSigned("RimWorldAccess.Cmr.Power.ProductionRegion".Translate(), trading, 1));
            }
            return regions;
        }

        /// <summary>The overview's period button and its float menu: one choice per period, each writing BOTH histories.</summary>
        private static CmrDetailRow PeriodRow(object overall, object trading)
        {
            return new CmrDetailRow
            {
                Label = ModText("ColonyManagerRedux.Energy.PeriodShown"),
                Role = ElementRole.ComboBox,
                Value = () => CmrHistoryRows.PeriodLabel(CmrCompat.History.PeriodShown(overall)),
                Tooltip = () => Flatten(ModArgs("ColonyManagerRedux.Energy.PeriodShownTooltip",
                    ModText("ColonyManagerRedux.History.PeriodShown."
                        + CmrCompat.History.PeriodName(CmrCompat.History.PeriodShown(overall))))),
                Choices = () => PeriodChoices(overall, trading),
            };
        }

        private static List<CmrPickerChoice> PeriodChoices(object overall, object trading)
        {
            int count = CmrCompat.History.PeriodCount();
            var choices = new List<CmrPickerChoice>(count);
            for (int i = 0; i < count; i++)
            {
                int index = i;
                choices.Add(new CmrPickerChoice(CmrHistoryRows.PeriodLabel(index), delegate
                {
                    CmrCompat.History.SetPeriodShown(overall, index);
                    CmrCompat.History.SetPeriodShown(trading, index);
                }));
            }
            return choices;
        }

        private static CmrDetailRegion BuildSigned(string name, object trading, int sign)
        {
            var region = new CmrDetailRegion(name);
            CmrDetailRow options = CmrHistoryRows.OptionsRow(trading);
            if (options != null)
            {
                region.Rows.Add(options);
            }
            CmrHistoryRows.AddChapterRows(region, trading, sign, signed: true, sortByLatest: true);
            return region;
        }
    }
}
