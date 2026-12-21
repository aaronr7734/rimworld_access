using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using RimWorld;
using Verse;
using static RimWorldAccess.Shell.CompatText;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// The Trading tab's rows. The tab edits one map-wide job and draws no job list: a sub-tab strip
    /// (Available, Sell, Buy) on the left and a side panel on the right. Each sub-tab is a region whose
    /// rows settle the strip to it, so all three stay reachable; then the side panel's settings, then
    /// its two graphs through <see cref="CmrHistoryRows"/>.
    ///
    /// An entry is a run of rows in the order <c>ManagerTab_Trading.DrawEntryRow</c> draws them:
    /// its header (Ctrl+Up/Down is the reorder arrows), the warning, conflict and note lines, the
    /// count, the unsellable toggle, the two presence buttons, the two range sliders, then the
    /// duplicate and remove icons. Every row of an entry carries its position as the section heading,
    /// which tells apart the identically labelled twins Duplicate makes.
    /// </summary>
    internal sealed class CmrTradingDetails : ICmrJobDetailsProvider
    {
        private const int Sell = 0;
        private const int Buy = 1;

        // The Available list can hold every tradeable def; its rows are rebuilt only when the tab
        // swaps or refills the list it draws. Keyed weakly so a closed game's tab is not kept alive.
        private sealed class TargetRowCache
        {
            public IList Source;
            public int Count = -1;
            public readonly List<CmrDetailRow> Rows = new List<CmrDetailRow>();
        }

        private static readonly ConditionalWeakTable<object, TargetRowCache> targetRowCaches =
            new ConditionalWeakTable<object, TargetRowCache>();

        public bool Handles(object tab)
        {
            return CmrCompat.Trading.HandlesTab(tab);
        }

        public List<CmrDetailRegion> Build(object tab, object job)
        {
            var regions = new List<CmrDetailRegion>();
            if (tab == null || job == null || !CmrCompat.Trading.Ready)
            {
                return regions;
            }
            regions.Add(BuildAvailable(tab));
            regions.Add(BuildEntries(tab, job, Sell));
            regions.Add(BuildEntries(tab, job, Buy));
            regions.Add(BuildSidePanel(tab, job));

            object silver = CmrCompat.History.JobHistory(job);
            if (silver != null)
            {
                regions.Add(BuildHistory(ModText("ColonyManagerRedux.Trading.SilverBalance"), silver));
            }
            object volume = CmrCompat.Trading.TradeVolumeHistory(job);
            if (volume != null)
            {
                regions.Add(BuildHistory(ModText("ColonyManagerRedux.Trading.TradeVolume"), volume));
            }
            return regions;
        }

        // ------------------------------------------------------------------
        // Available: the search box, then one row per target with its Sell and Buy buttons.
        // ------------------------------------------------------------------

        private static CmrDetailRegion BuildAvailable(object tab)
        {
            var region = new CmrDetailRegion(ModText("ColonyManagerRedux.Thresholds.Available"));
            CmrDetailRow search = CmrTabRows.SearchRow("RimWorldAccess.Cmr.Trading.SearchTargets",
                () => CmrCompat.Trading.TargetSearch(tab), () => CmrCompat.Trading.UpdateVisibleTargets(tab));
            search.OnSettle = () => CmrCompat.Trading.ShowSubTab(tab, 0);
            region.Rows.Add(search);

            List<CmrDetailRow> targets = TargetRows(tab);
            if (targets.Count == 0)
            {
                region.Rows.Add(new CmrDetailRow
                {
                    Label = ModText("ColonyManagerRedux.Trading.NoTargetsFound"),
                    OnSettle = () => CmrCompat.Trading.ShowSubTab(tab, 0),
                });
            }
            region.Rows.AddRange(targets);
            return region;
        }

        private static List<CmrDetailRow> TargetRows(object tab)
        {
            IList source = CmrCompat.Trading.VisibleTargetsList(tab);
            TargetRowCache cache = targetRowCaches.GetOrCreateValue(tab);
            if (source != null && ReferenceEquals(source, cache.Source) && source.Count == cache.Count)
            {
                return cache.Rows;
            }
            cache.Source = source;
            cache.Count = source == null ? -1 : source.Count;
            cache.Rows.Clear();
            foreach (object target in CmrCompat.Trading.VisibleTargets(tab))
            {
                cache.Rows.Add(TargetRow(tab, target));
            }
            return cache.Rows;
        }

        private static CmrDetailRow TargetRow(object tab, object target)
        {
            string label = CmrCompat.Trading.TargetLabel(target);
            return new CmrDetailRow
            {
                Label = label,
                Role = ElementRole.Button,
                Identity = target,
                InfoCardDef = CmrCompat.Trading.TargetThing(target),
                OnSettle = () => CmrCompat.Trading.ShowSubTab(tab, 0),
                Choices = () => new List<CmrPickerChoice>
                {
                    AddChoice(tab, target, label, Sell),
                    AddChoice(tab, target, label, Buy),
                },
            };
        }

        /// <summary>One of the row's two add buttons, with its own label and tooltip.</summary>
        private static CmrPickerChoice AddChoice(object tab, object target, string label, int direction)
        {
            string name = CmrCompat.Trading.DirectionName(direction);
            object added = null;
            return new CmrPickerChoice(ModText("ColonyManagerRedux.Trading." + name),
                () => added = CmrCompat.Trading.AddEntry(tab, CmrCompat.TabSelectedJob(tab), target, direction),
                Flatten(ModArgs("ColonyManagerRedux.Trading.Add" + name + ".Tip", label)),
                (direction == Sell ? "RimWorldAccess.Cmr.Trading.SellEntryAdded" : "RimWorldAccess.Cmr.Trading.BuyEntryAdded")
                    .Translate(label))
            {
                DrillTo = () => added,
            };
        }

        // ------------------------------------------------------------------
        // Sell and Buy: one row per entry, its settings on the entry's drill page.
        // ------------------------------------------------------------------

        private static CmrDetailRegion BuildEntries(object tab, object job, int direction)
        {
            string name = CmrCompat.Trading.DirectionName(direction);
            var region = new CmrDetailRegion(ModText("ColonyManagerRedux.Trading." + name));
            List<object> entries = CmrCompat.Trading.Entries(job, direction);
            Dictionary<object, CmrTradeEntryNotes> notes = CmrCompat.Trading.EntryNotes(job, direction);
            for (int i = 0; i < entries.Count; i++)
            {
                CmrTradeEntryNotes entryNotes;
                notes.TryGetValue(entries[i], out entryNotes);
                region.Rows.Add(EntryRow(tab, job, entries[i], entryNotes ?? new CmrTradeEntryNotes(), direction, i,
                    entries.Count));
            }
            if (entries.Count == 0)
            {
                region.Rows.Add(new CmrDetailRow { Label = ModText("ColonyManagerRedux.Common.None") });
            }
            int subTab = 1 + direction;
            foreach (CmrDetailRow row in region.Rows)
            {
                row.OnSettle = () => CmrCompat.Trading.ShowSubTab(tab, subTab);
            }
            return region;
        }

        /// <summary>
        /// The entry as one row: its target, then what it does in a sentence ("Sell if more than 25",
        /// the ranges it trades in), with the mod's warnings after. Enter opens its settings.
        /// </summary>
        private static CmrDetailRow EntryRow(object tab, object job, object entry, CmrTradeEntryNotes notes,
            int direction, int index, int count)
        {
            int subTab = 1 + direction;
            var problems = new List<string>(notes.Warnings);
            if (notes.Conflict != null)
            {
                problems.Add(notes.Conflict);
            }
            if (notes.Note != null)
            {
                problems.Add(notes.Note);
            }
            string label = CmrCompat.Trading.EntryLabel(entry);
            var remove = new CmrPickerChoice("RimWorldAccess.Cmr.Trading.Remove".Translate(),
                () => CmrCompat.Trading.RemoveEntry(job, direction, IndexOf(job, direction, entry)),
                confirmation: "RimWorldAccess.Cmr.Trading.Removed".Translate(label));
            var duplicate = new CmrPickerChoice("RimWorldAccess.Cmr.Trading.Duplicate".Translate(),
                () => CmrCompat.Trading.DuplicateEntry(job, direction, IndexOf(job, direction, entry)),
                Flatten(ModText("ColonyManagerRedux.Trading.DuplicateEntry")),
                "RimWorldAccess.Cmr.Trading.Duplicated".Translate(label));
            return new CmrDetailRow
            {
                Label = label,
                Role = ElementRole.Button,
                ContextMenu = () => new List<CmrPickerChoice> { duplicate, remove },
                Delete = remove,
                Value = () => EntrySummary(entry, direction),
                Tooltip = problems.Count == 0 ? (Func<string>)null : () => AnnouncementComposer.JoinSentences(problems),
                InfoCardDef = CmrCompat.Trading.EntryThing(entry),
                Identity = entry,
                CanReorder = delta => index + delta >= 0 && index + delta < count,
                Reorder = delta =>
                {
                    int at = IndexOf(job, direction, entry);
                    CmrCompat.Trading.SwapEntries(job, direction, at, at + delta);
                },
                Drill = delegate
                {
                    List<CmrDetailRow> rows = EntrySettingsRows(tab, job, entry, notes, direction);
                    foreach (CmrDetailRow row in rows)
                    {
                        row.OnSettle = () => CmrCompat.Trading.ShowSubTab(tab, subTab);
                    }
                    return rows;
                },
            };
        }

        private static string EntrySummary(object entry, int direction)
        {
            var parts = new List<string>
            {
                (direction == Sell ? "RimWorldAccess.Cmr.Trading.SellIfMore" : "RimWorldAccess.Cmr.Trading.BuyIfLess")
                    .Translate(CmrCompat.Trading.EntryCount(entry).ToString("N0")).ToString(),
            };
            if (CmrCompat.Trading.CanChooseQualityPresence(entry))
            {
                parts.Add(PresenceLabel(entry, hitPoints: false));
            }
            if (CmrCompat.Trading.SupportsQuality(entry))
            {
                parts.Add("RimWorldAccess.Cmr.Trading.RangeSummary".Translate("Quality".Translate(),
                    RangeValue(CmrCompat.Trading.EntryQualityRange(entry))).ToString());
            }
            if (CmrCompat.Trading.CanChooseHitPointsPresence(entry))
            {
                parts.Add(PresenceLabel(entry, hitPoints: true));
            }
            if (CmrCompat.Trading.SupportsHitPoints(entry))
            {
                parts.Add("RimWorldAccess.Cmr.Trading.RangeSummary".Translate("HitPointsBasic".Translate().CapitalizeFirst(),
                    RangeValue(CmrCompat.Trading.EntryHitPointsRange(entry))).ToString());
            }
            return AnnouncementComposer.JoinSentences(parts);
        }

        /// <summary>The settings <c>ManagerTab_Trading.DrawEntryRow</c> draws for one entry, in its order.</summary>
        private static List<CmrDetailRow> EntrySettingsRows(object tab, object job, object entry,
            CmrTradeEntryNotes notes, int direction)
        {
            var rows = new List<CmrDetailRow>();

            foreach (string warning in notes.Warnings)
            {
                rows.Add(new CmrDetailRow { Label = warning });
            }
            if (notes.Conflict != null)
            {
                rows.Add(new CmrDetailRow { Label = notes.Conflict });
            }
            if (notes.Note != null)
            {
                Func<string> noteTip = notes.NoteTooltip;
                rows.Add(new CmrDetailRow { Label = notes.Note, Tooltip = () => Flatten(noteTip()) });
            }

            string countKey = direction == Sell ? "ColonyManagerRedux.Trading.SellOver" : "ColonyManagerRedux.Trading.BuyUnder";
            rows.Add(new CmrDetailRow
            {
                Label = ModText(countKey),
                Tooltip = ModTip(countKey + ".Tip"),
                Role = ElementRole.Stepper,
                Value = () => CmrCompat.Trading.EntryCount(entry).ToString(CultureInfo.InvariantCulture),
                CanAdjust = delta => delta > 0 || CmrCompat.Trading.EntryCount(entry) > 0,
                Adjust = delta => CmrCompat.Trading.SetEntryCount(tab, entry, CmrCompat.Trading.EntryCount(entry) + delta),
                Numeric = new CmrNumericSpec
                {
                    Min = 0,
                    Max = int.MaxValue,
                    Current = () => CmrCompat.Trading.EntryCount(entry),
                    Apply = value => CmrCompat.Trading.SetEntryCount(tab, entry, value),
                },
            });

            if (CmrCompat.Trading.CanChooseCountUnsellable(entry))
            {
                rows.Add(CmrTabRows.Toggle(null, "ColonyManagerRedux.Trading.CountUnsellable",
                    () => CmrCompat.Trading.CountUnsellable(entry),
                    value => CmrCompat.Trading.SetCountUnsellable(entry, value)));
            }
            if (CmrCompat.Trading.CanChooseQualityPresence(entry))
            {
                rows.Add(PresenceRow(entry, hitPoints: false));
            }
            if (CmrCompat.Trading.CanChooseHitPointsPresence(entry))
            {
                rows.Add(PresenceRow(entry, hitPoints: true));
            }

            Func<string> filterTip = ModTip("ColonyManagerRedux.Trading." + CmrCompat.Trading.DirectionName(direction) + "Filter.Tip");
            if (CmrCompat.Trading.SupportsQuality(entry))
            {
                rows.Add(new CmrDetailRow
                {
                    Label = "Quality".Translate(),
                    Role = ElementRole.Slider,
                    Tooltip = filterTip,
                    Value = () => RangeValue(CmrCompat.Trading.EntryQualityRange(entry)),
                    Activate = () => RangeEditMenuState.OpenQualityRange(
                        () => CmrCompat.Trading.EntryQualityRange(entry),
                        value => CmrCompat.Trading.SetQualityRange(entry, value)),
                    OpensWindow = true,
                });
            }
            if (CmrCompat.Trading.SupportsHitPoints(entry))
            {
                rows.Add(new CmrDetailRow
                {
                    Label = "HitPointsBasic".Translate().CapitalizeFirst(),
                    Role = ElementRole.Slider,
                    Tooltip = filterTip,
                    Value = () => RangeValue(CmrCompat.Trading.EntryHitPointsRange(entry)),
                    Activate = () => RangeEditMenuState.OpenHitPointsRange(
                        () => CmrCompat.Trading.EntryHitPointsRange(entry),
                        value => CmrCompat.Trading.SetHitPointsRange(entry, value)),
                    OpensWindow = true,
                });
            }

            return rows;
        }


        /// <summary>The entry's live position, so a row built before a change never acts on a neighbour.</summary>
        private static int IndexOf(object job, int direction, object entry)
        {
            return CmrCompat.Trading.Entries(job, direction).IndexOf(entry);
        }

        /// <summary>The presence button: its own text is the current choice, and its menu offers all three.</summary>
        private static CmrDetailRow PresenceRow(object entry, bool hitPoints)
        {
            string keyBase = PresenceKeyBase(hitPoints);
            string[] names = CmrCompat.Trading.PresenceNames();
            return new CmrDetailRow
            {
                Label = PresenceLabel(entry, hitPoints),
                Tooltip = ModTip(keyBase + "Tip"),
                Role = ElementRole.ComboBox,
                Choices = delegate
                {
                    var choices = new List<CmrPickerChoice>(names.Length);
                    for (int i = 0; i < names.Length; i++)
                    {
                        int choice = i;
                        choices.Add(new CmrPickerChoice(ModText(keyBase + names[i]),
                            () => CmrCompat.Trading.SetPresence(entry, hitPoints, choice)));
                    }
                    return choices;
                },
            };
        }

        private static string PresenceKeyBase(bool hitPoints)
        {
            return "ColonyManagerRedux.Trading.Presence." + (hitPoints ? "HitPoints" : "Quality") + ".";
        }

        /// <summary>The presence button's own text: the entry's current choice.</summary>
        private static string PresenceLabel(object entry, bool hitPoints)
        {
            string[] names = CmrCompat.Trading.PresenceNames();
            int current = CmrCompat.Trading.Presence(entry, hitPoints);
            return current >= 0 && current < names.Length ? ModText(PresenceKeyBase(hitPoints) + names[current]) : "";
        }

        private static string RangeValue(QualityRange range)
        {
            return "RimWorldAccess.Shell.FilterTree.RangeValue".Translate(range.min.GetLabel(), range.max.GetLabel());
        }

        private static string RangeValue(FloatRange range)
        {
            return "RimWorldAccess.Shell.FilterTree.RangeValue".Translate(range.min.ToStringPercent(), range.max.ToStringPercent());
        }

        // ------------------------------------------------------------------
        // Side panel: ManagerTab_Trading.DrawSidePanel's sections, then its two graphs.
        // ------------------------------------------------------------------

        private static CmrDetailRegion BuildSidePanel(object tab, object job)
        {
            var region = new CmrDetailRegion("RimWorldAccess.Cmr.OptionsRegion".Translate());

            string modeSection = ModText("ColonyManagerRedux.Trading.Mode");
            string[] modes = CmrCompat.Trading.ModeNames();
            for (int i = 0; i < modes.Length; i++)
            {
                int mode = i;
                string key = "ColonyManagerRedux.Trading.Mode." + modes[i];
                region.Rows.Add(new CmrDetailRow
                {
                    Label = ModText(key),
                    Tooltip = ModTip(key + ".Tip"),
                    Role = ElementRole.RadioButton,
                    SectionTitle = modeSection,
                    Selected = () => CmrCompat.Trading.Mode(job) == mode,
                    Activate = () => CmrCompat.Trading.SetMode(job, mode),
                });
            }

            region.Rows.Add(new CmrDetailRow
            {
                Label = ModText("ColonyManagerRedux.Trading.ReserveSilver.Heading"),
                Tooltip = ModTip("ColonyManagerRedux.Trading.ReserveSilver.Tip"),
                Role = ElementRole.Stepper,
                Value = () => CmrCompat.Trading.ReserveSilver(job).ToString(CultureInfo.InvariantCulture),
                CanAdjust = delta => delta > 0 || CmrCompat.Trading.ReserveSilver(job) > 0,
                Adjust = delta => CmrCompat.Trading.SetReserveSilver(tab, job, CmrCompat.Trading.ReserveSilver(job) + delta),
                Numeric = new CmrNumericSpec
                {
                    Min = 0,
                    Max = int.MaxValue,
                    Current = () => CmrCompat.Trading.ReserveSilver(job),
                    Apply = value => CmrCompat.Trading.SetReserveSilver(tab, job, value),
                },
            });

            region.Rows.Add(CmrTabRows.Toggle(null, "ColonyManagerRedux.Trading.ExcludeImpairedPawns",
                () => CmrCompat.Trading.ExcludeImpairedPawns(job),
                value => CmrCompat.Trading.SetExcludeImpairedPawns(job, value)));
            region.Rows.Add(CmrTabRows.Toggle(null, "ColonyManagerRedux.Trading.SendAutoTradeLetter",
                () => CmrCompat.Trading.SendAutoTradeLetter(job),
                value => CmrCompat.Trading.SetSendAutoTradeLetter(job, value)));

            region.Rows.Add(CmrTabRows.AreaRow(ModText("ColonyManagerRedux.Trading.StockArea"),
                () => CmrCompat.Trading.StockArea(job),
                area => CmrCompat.Trading.SetStockArea(job, area),
                () => CmrCompat.JobBase.MapOf(job)));
            return region;
        }

        private static CmrDetailRegion BuildHistory(string name, object history)
        {
            var region = new CmrDetailRegion(name);
            CmrDetailRow options = CmrHistoryRows.OptionsRow(history);
            if (options != null)
            {
                region.Rows.Add(options);
            }
            CmrHistoryRows.AddChapterRows(region, history, sign: 1, signed: false, sortByLatest: false);
            return region;
        }
    }
}
