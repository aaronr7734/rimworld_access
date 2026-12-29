using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// Quartermaster's exclusion manager: the Gear and Materials views, the filters, then the two
    /// panels as grouped lists whose folding is the window's own. Enter excludes or restores an
    /// item; the bracket menu on a group acts on all of it behind the window's own confirmation.
    /// </summary>
    internal sealed class QmExclusionScope : QmScopeBase
    {
        private const int ViewsRegion = 0;
        private const int FiltersRegion = 1;
        private const int AvailableRegion = 2;
        private const int ExcludedRegion = 3;

        private const float RowHeight = 30f;
        private const float SectionHeight = 26f;

        private sealed class Entry
        {
            public string Header;
            public object Items;
            public int Count;
            public object Candidate;
            public float Top;
        }

        private readonly List<QmControl> views = new List<QmControl>();
        private readonly List<QmControl> filters = new List<QmControl>();
        private readonly List<Entry> available = new List<Entry>();
        private readonly List<Entry> excluded = new List<Entry>();
        private bool materials;
        private bool landed;

        public QmExclusionScope(Window window) : base(window)
        {
            Claim(SharedMenuGrammar.Info, e => OpenInfoCard(), when: () => CursorEntry()?.Candidate != null);
            Claim(ContextMenuActionId, e => OpenRowMenu(CursorEntry()), when: () => CursorEntry() != null);
        }

        public override string Name => "quartermaster-exclusions";

        private static QmMembers Dialog => QmCompat.Exclusions;

        protected override string ComposeOpenAnnouncement()
        {
            return QmCompat.Text("Excl_Title");
        }

        /// <summary>Opens on the available items with every group folded.</summary>
        public override void OnPush()
        {
            if (!landed)
            {
                Dialog.Call(window, "EnsureView");
                Dialog.Call(window, "CollapseAll");
            }
            RefreshModel();
            if (!landed)
            {
                landed = true;
                Model.MoveToRegion(AvailableRegion);
            }
            base.OnPush();
        }

        protected override int ContentRegionCount => 4;

        protected override string ContentRegionName(int region)
        {
            string kind = materials ? "Materials" : "Items";
            switch (region)
            {
                case ViewsRegion: return "RimWorldAccess.Compat.Quartermaster.Views".Translate();
                case FiltersRegion: return "RimWorldAccess.Compat.Quartermaster.Filters".Translate();
                case AvailableRegion: return QmCompat.Text("Excl_Available" + kind, available.Sum(e => e.Header != null ? e.Count : 0));
                default: return QmCompat.Text("Excl_Excluded" + kind, HiddenCount);
            }
        }

        private int HiddenCount => (materials ? QmCompat.HiddenMaterials : QmCompat.HiddenGear).Get<int>(null, "Count");

        protected override string ContentRegionEntryDetail(int region)
        {
            return region == ExcludedRegion && materials ? QmCompat.Text("Excl_HintMaterials") : null;
        }

        protected override List<QmControl> Controls(int region)
        {
            return region == ViewsRegion ? views : region == FiltersRegion ? filters : null;
        }

        // ---- Model ----

        protected override void RefreshContent()
        {
            Dialog.Call(window, "EnsureView");
            object view = Dialog.Get<object>(window, "_view");
            materials = view.ToString() == "Materials";

            views.Clear();
            AddView("Gear", view.GetType());
            AddView("Materials", view.GetType());

            filters.Clear();
            filters.Add(QmControl.TextField(editSession, QmCompat.Caption("Excl_SearchLabel"),
                QmCompat.Text(materials ? "Tip_ExclSearchMaterials" : "Tip_ExclSearch"),
                () => Dialog.Get<string>(window, "_search"), SetSearch, RingWidget(WidgetKind.TextField, ""), AfterEdit));
            if (!materials)
            {
                AddSuggestion("HeavyWeapons", "HeavyWeaponExt");
                AddSuggestion("Oversized", "KeywordScan");
                foreach (string grouping in new[] { "Mod", "Type", "ClassTag", "Bench" })
                    AddGrouping(grouping);
            }

            BuildPanel(available, materials ? "_matLeftSections" : "_leftSections", "_leftCollapsed");
            BuildPanel(excluded, materials ? "_matRightSections" : "_rightSections", "_rightCollapsed");
        }

        private void AddView(string name, Type type)
        {
            object value = Enum.Parse(type, name);
            string label = QmCompat.Text("Excl_" + name);
            views.Add(QmControl.Choice(label, null, ElementRole.Tab, () => Dialog.Get<object>(window, "_view").Equals(value), delegate
            {
                // MUTATION-C: mirrors DrawViewTabs' tab click, inline in the draw.
                Dialog.Set(window, "_view", value);
                Dialog.Set(window, "_filter", null); // MUTATION-C: mirrors the same click.
                Refold();
            }, RingLabel(label)));
        }

        private void AddSuggestion(string key, string detector)
        {
            Type type = Nullable.GetUnderlyingType(Dialog.Type.GetField("_filter",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).FieldType);
            object value = Enum.Parse(type, detector);
            string label = QmCompat.Text("Excl_" + key);
            Func<bool> on = () => value.Equals(Dialog.Get<object>(window, "_filter"));
            filters.Add(QmControl.Check("RimWorldAccess.Compat.Quartermaster.Suggest".Translate(label), QmCompat.Text("Tip_ExclSuggest"), on,
                delegate
                {
                    // MUTATION-C: mirrors DrawFilterButton's click, inline in the draw.
                    Dialog.Set(window, "_filter", on() ? null : value);
                    Refold();
                }, RingLabel(label)));
        }

        private void AddGrouping(string name)
        {
            object value = Enum.Parse(Dialog.Get<object>(window, "_grouping").GetType(), name);
            string label = QmCompat.Text("Excl_By" + name);
            filters.Add(QmControl.Choice("RimWorldAccess.Compat.Quartermaster.Group".Translate(label.UncapitalizeFirst()), null, ElementRole.RadioButton,
                () => Dialog.Get<object>(window, "_grouping").Equals(value), delegate
                {
                    // MUTATION-C: mirrors DrawGroupButton's click, inline in the draw.
                    Dialog.Set(window, "_grouping", value);
                    Refold();
                }, RingLabel(label)));
        }

        private void SetSearch(string value)
        {
            // MUTATION-C: mirrors DrawControlRow1's Widgets.TextField write-back to _search.
            Dialog.Set(window, "_search", value ?? "");
            Refold();
        }

        /// <summary>A changed list folds again, unless a search or a suggestion has narrowed it to what the player asked for.</summary>
        private void Refold()
        {
            Dialog.Call(window, "EnsureView");
            bool narrowed = !Dialog.Get<string>(window, "_search").NullOrEmpty() || Dialog.Get<object>(window, "_filter") != null;
            Dialog.Call(window, narrowed ? "ClearCollapse" : "CollapseAll");
        }

        private HashSet<string> Folds(int region)
        {
            return Dialog.Get<HashSet<string>>(window, region == AvailableRegion ? "_leftCollapsed" : "_rightCollapsed");
        }

        private void BuildPanel(List<Entry> entries, string sectionsField, string foldsField)
        {
            entries.Clear();
            var folds = Dialog.Get<HashSet<string>>(window, foldsField);
            float top = 0f;
            foreach (object section in QmCompat.ListOf(Dialog.Get<object>(window, sectionsField)))
            {
                string header = QmCompat.Item<string>(section, 0);
                object raw = QmCompat.Item<object>(section, 1);
                List<object> items = QmCompat.ListOf(raw);
                entries.Add(new Entry { Header = header, Items = raw, Count = items.Count, Top = top });
                top += SectionHeight;
                if (folds.Contains(header))
                    continue;
                foreach (object item in items)
                {
                    entries.Add(new Entry { Candidate = item, Top = top });
                    top += RowHeight;
                }
            }
        }

        private List<Entry> EntriesOf(int region)
        {
            return region == AvailableRegion ? available : region == ExcludedRegion ? excluded : null;
        }

        private Entry CursorEntry()
        {
            List<Entry> entries = EntriesOf(Model.RegionIndex);
            int row = CursorRow();
            return entries != null && row >= 0 && row < entries.Count ? entries[row] : null;
        }

        private QmMembers CandidateMembers => materials ? QmCompat.Material : QmCompat.Candidate;

        protected override int ContentItemCount(int region)
        {
            List<Entry> entries = EntriesOf(region);
            return entries != null ? Mathf.Max(entries.Count, 1) : base.ContentItemCount(region);
        }

        protected override ElementDescription DescribeContentItem(int region, int index)
        {
            List<Entry> entries = EntriesOf(region);
            if (entries == null)
                return base.DescribeContentItem(region, index);
            if (index >= entries.Count)
            {
                string key = region == ExcludedRegion && HiddenCount == 0 ? "Excl_NothingExcluded" : materials ? "Excl_NoMaterials" : "Excl_NoItems";
                return new ElementDescription { Label = QmCompat.Text(key), ReadOnly = true };
            }
            Entry entry = entries[index];
            if (entry.Header != null)
            {
                return new ElementDescription
                {
                    Label = entry.Header + " (" + entry.Count + ")",
                    Role = ElementRole.TreeItem,
                    Expanded = !Folds(region).Contains(entry.Header),
                };
            }
            QmMembers members = CandidateMembers;
            return new ElementDescription
            {
                Label = members.Get<string>(entry.Candidate, "DisplayLabel"),
                Level = 2,
                KeepsAccept = true,
                Extras = materials
                    ? StatDefOf.MarketValue.LabelCap.ToString() + ": " + members.Get<string>(entry.Candidate, "ValueLabel")
                    : CompatText.JoinSentences(new List<string>
                    {
                        members.Get<string>(entry.Candidate, "SlotSummary"),
                        members.Get<string>(entry.Candidate, "KeyStatLabel"),
                        members.Get<string>(entry.Candidate, "ReasonSummary"),
                    }),
            };
        }

        protected override string ContentRowSearchText(int region, int row)
        {
            List<Entry> entries = EntriesOf(region);
            return entries != null && row < entries.Count
                ? entries[row].Header ?? CandidateMembers.Get<string>(entries[row].Candidate, "DisplayLabel")
                : base.ContentRowSearchText(region, row);
        }

        protected override string SectionOf(int region, int row)
        {
            List<Entry> entries = EntriesOf(region);
            if (entries == null || row >= entries.Count)
                return null;
            return entries[entries.FindLastIndex(row, e => e.Header != null)].Header;
        }

        // ---- Actions ----

        protected override void ActivateContentItem(int region, int index)
        {
            List<Entry> entries = EntriesOf(region);
            if (entries == null)
            {
                base.ActivateContentItem(region, index);
                return;
            }
            if (index >= entries.Count)
                AnnounceCurrentItem();
            else if (entries[index].Header != null)
                SetFold(region, entries[index], !Folds(region).Contains(entries[index].Header));
            else
                MoveAcross(region, entries[index]);
        }

        private void MoveAcross(int region, Entry entry)
        {
            bool exclude = region == AvailableRegion;
            string name = CandidateMembers.Get<string>(entry.Candidate, "DisplayLabel");
            string defName = CandidateMembers.Get<ThingDef>(entry.Candidate, "Def").defName;
            if (materials)
                QmCompat.HiddenMaterials.Call(null, "SetExcluded", new[] { defName }, exclude);
            else
                QmCompat.HiddenGear.Call(null, exclude ? "Exclude" : "Include", defName);
            RefreshModel();
            TolkHelper.Speak((exclude ? "RimWorldAccess.Compat.Quartermaster.Excluded" : "RimWorldAccess.Compat.Quartermaster.Restored").Loc(name));
            AnnounceNext();
        }

        /// <summary>The row left the list, so the cursor now rests on its neighbor.</summary>
        private void AnnounceNext()
        {
            int row = CursorRow();
            if (row >= 0)
                TolkHelper.SpeakData(AnnouncementComposer.ComposeFocus(DescribeContentItem(Model.RegionIndex, row),
                    TranslatedShellVocabulary.Instance, TextDialogShared.StandardComposeOptions()), SpeechPriority.Low);
        }

        private void SetFold(int region, Entry header, bool fold)
        {
            // The set is the window's own; its header click adds and removes in place.
            if (fold)
                Folds(region).Add(header.Header);
            else
                Folds(region).Remove(header.Header);
            AnnounceState();
        }

        protected override bool CanAdjustContentItem(int region, int index)
        {
            List<Entry> entries = EntriesOf(region);
            return entries != null ? index < entries.Count : base.CanAdjustContentItem(region, index);
        }

        protected override void AdjustContentItem(int region, int index, int direction)
        {
            List<Entry> entries = EntriesOf(region);
            if (entries == null)
            {
                base.AdjustContentItem(region, index, direction);
                return;
            }
            Entry entry = entries[index];
            if (entry.Header != null && Folds(region).Contains(entry.Header) == direction > 0)
                SetFold(region, entry, direction < 0);
            else if (entry.Header == null && direction < 0)
                LandCursorAt(region, entries.FindLastIndex(index, e => e.Header != null));
            else
                MenuHelper.PlayEdgeTone();
        }

        private void OpenInfoCard()
        {
            ThingDef def = CandidateMembers.Get<ThingDef>(CursorEntry().Candidate, "Def");
            QmCompat.OpenInfoCard(def, null, null);
        }

        private void OpenRowMenu(Entry entry)
        {
            int region = Model.RegionIndex;
            bool exclude = region == AvailableRegion;
            var options = new List<FloatMenuOption>();
            if (entry.Header != null)
            {
                options.Add(new FloatMenuOption(QmCompat.Text(exclude ? "Excl_ExcludeCategory" : "Excl_RemoveCategory"),
                    () => Dialog.Call(window, materials ? "ApplyToMaterialCategory" : "ApplyToCategory", entry.Header, entry.Items, exclude)));
            }
            else
            {
                options.Add(new FloatMenuOption(QmCompat.Text(exclude ? "Excl_ExcludeOne" : "Excl_RemoveOne"), () => MoveAcross(region, entry)));
                options.Add(new FloatMenuOption("RimWorldAccess.UI.GenericWindow.InfoCardButton".Translate(), OpenInfoCard));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        // ---- Toolbar ----

        // Each row's and group's own button is that row's Enter or bracket menu here.
        protected override bool KeepCapturedButton(string rawLabel)
        {
            return rawLabel == CompatText.ModText("QM_Excl_ExpandAll") || rawLabel == CompatText.ModText("QM_Excl_CollapseAll")
                || (HiddenCount > 0 && rawLabel == CompatText.ModArgs("QM_Excl_ClearAll", HiddenCount));
        }

        protected override string CapturedButtonTip(int captureIndex, string rawLabel)
        {
            return rawLabel == CompatText.ModArgs("QM_Excl_ClearAll", HiddenCount) ? QmCompat.Text("Tip_ExclClearAll") : null;
        }

        protected override IReadOnlyList<ScreenAction> DeclaredActions =>
            new[] { new ScreenAction("CloseButton".Translate(), () => window.Close()) };

        // ---- Geometry ----

        internal void RecordPanel(bool left, Rect rect)
        {
            RecordList(left ? AvailableRegion : ExcludedRegion, rect);
        }

        protected override void RowSpan(int region, int row, out float top, out float height)
        {
            List<Entry> entries = EntriesOf(region);
            bool real = row < entries.Count;
            top = real ? entries[row].Top : 0f;
            height = real && entries[row].Header != null ? SectionHeight : RowHeight;
        }

        protected override Vector2 Scroll(int region)
        {
            return Dialog.Get<Vector2>(window, region == AvailableRegion ? "_leftScroll" : "_rightScroll");
        }

        // The panel scrolls through a by-ref parameter bound before this runs, so a new position shows from the next pass.
        protected override void SetScroll(int region, Vector2 value)
        {
            // MUTATION-C: mirrors Widgets.BeginScrollView's ref write to the panel's scroll field; view state only.
            Dialog.Set(window, region == AvailableRegion ? "_leftScroll" : "_rightScroll", value);
        }
    }
}
