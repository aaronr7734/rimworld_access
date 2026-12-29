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
    /// panels as trees of groups. Enter excludes or restores an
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
        }

        private readonly List<QmControl> views = new List<QmControl>();
        private readonly List<QmControl> filters = new List<QmControl>();
        private readonly TreePanel available;
        private readonly TreePanel excluded;
        private bool materials;
        private bool landed;

        public QmExclusionScope(Window window) : base(window)
        {
            available = CreatePanel();
            excluded = CreatePanel();
            Claim(SharedMenuGrammar.Info, e => OpenInfoCard(), when: () => CursorEntry()?.Candidate != null);
            Claim(ContextMenuActionId, e => OpenRowMenu(CursorEntry()), when: () => CursorEntry() != null);
        }

        public override string Name => "quartermaster-exclusions";

        private static QmMembers Dialog => QmCompat.Exclusions;

        protected override string ComposeOpenAnnouncement()
        {
            return QmCompat.Text("Excl_Title");
        }

        /// <summary>Opens on the view in use, with every group folded.</summary>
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
                Model.MoveToRegion(ViewsRegion);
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
                case AvailableRegion: return QmCompat.Text("Excl_Available" + kind, ShownCount);
                default: return QmCompat.Text("Excl_Excluded" + kind, HiddenCount);
            }
        }

        // Grouped by class or tag, an item is in several groups.
        private int ShownCount => (Dialog.Get<object>(window, materials ? "_matLeftShown" : "_leftShown") as System.Collections.ICollection)?.Count ?? 0;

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

            MirrorPanel(AvailableRegion, materials ? "_matLeftSections" : "_leftSections");
            MirrorPanel(ExcludedRegion, materials ? "_matRightSections" : "_rightSections");
            base.RefreshContent();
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
            Type type = Nullable.GetUnderlyingType(Dialog.FieldTypeOf("_filter"));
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

        private void MirrorPanel(int region, string sectionsField)
        {
            MirrorTree(PanelFor(region), region, QmCompat.ListOf(Dialog.Get<object>(window, sectionsField)).ConvertAll(delegate(object section)
            {
                string header = QmCompat.Item<string>(section, 0);
                object raw = QmCompat.Item<object>(section, 1);
                List<object> items = QmCompat.ListOf(raw);
                return new TreeMirrorNode
                {
                    Key = header,
                    Label = header,
                    Payload = new Entry { Header = header, Items = raw, Count = items.Count },
                    Source = raw,
                    SourceStamp = items.Count,
                    BuildChildren = () => items.ConvertAll(item => new TreeMirrorNode
                    {
                        Key = CandidateMembers.Get<ThingDef>(item, "Def"),
                        Label = CandidateMembers.Get<string>(item, "DisplayLabel"),
                        Payload = new Entry { Candidate = item },
                    }),
                    IsOpen = () => !Folds(region).Contains(header),
                    // MUTATION-C: mirrors the panels' section header click on _leftCollapsed and _rightCollapsed, inline in the draw.
                    SetOpen = delegate(bool open)
                    {
                        if (open)
                            Folds(region).Remove(header);
                        else
                            Folds(region).Add(header);
                    },
                };
            }));
        }

        protected override TreePanel PanelFor(int region)
        {
            return region == AvailableRegion ? available : region == ExcludedRegion ? excluded : null;
        }

        private static Entry EntryOf(InspectionTreeItem item)
        {
            return MirrorNodeOf(item)?.Payload as Entry;
        }

        private Entry CursorEntry()
        {
            return EntryOf(CurrentTreeItem());
        }

        /// <summary>A line saying why, in place of an empty tree.</summary>
        protected override int PrefixRowCountFor(int region)
        {
            TreePanel panel = PanelFor(region);
            return panel != null && panel.Tree.Count == 0 ? 1 : 0;
        }

        protected override ElementDescription DescribePrefixRow(int region, int index)
        {
            string key = region == ExcludedRegion && HiddenCount == 0 ? "Excl_NothingExcluded" : materials ? "Excl_NoMaterials" : "Excl_NoItems";
            return new ElementDescription { Label = QmCompat.Text(key), ReadOnly = true };
        }

        protected override void ActivatePrefixRow(int region, int index)
        {
            AnnounceCurrentItem();
        }

        private QmMembers CandidateMembers => materials ? QmCompat.Material : QmCompat.Candidate;

        protected override ElementDescription DescribeTreeNode(InspectionTreeItem item)
        {
            Entry entry = EntryOf(item);
            if (entry.Header != null)
            {
                return new ElementDescription
                {
                    Label = entry.Header + " (" + entry.Count + ")",
                    Role = ElementRole.TreeItem,
                    Expanded = item.IsExpanded,
                };
            }
            QmMembers members = CandidateMembers;
            return new ElementDescription
            {
                Label = members.Get<string>(entry.Candidate, "DisplayLabel"),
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

        // ---- Actions ----

        protected override void ActivateTreeNode(InspectionTreeItem item)
        {
            if (item.IsExpandable)
                PerformActivateExpandToggle(item);
            else
                MoveAcross(Model.RegionIndex, EntryOf(item));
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

        /// <summary>Close, which the window has no button for, and Clear all while it does nothing.</summary>
        protected override IReadOnlyList<ScreenAction> DeclaredActions
        {
            get
            {
                var close = new ScreenAction("CloseButton".Translate(), () => window.Close());
                return HiddenCount > 0
                    ? new[] { close }
                    : new[] { new ScreenAction(QmCompat.Text("Excl_ClearAll", 0), null, disabled: true), close };
            }
        }

        // ---- Geometry ----

        internal void RecordPanel(bool left, Rect rect)
        {
            RecordList(left ? AvailableRegion : ExcludedRegion, rect);
        }

        protected override void RowSpan(int region, int row, out float top, out float height)
        {
            TreeRowSpan(PanelFor(region), row, SectionHeight, RowHeight, out top, out height);
        }

        protected override Vector2 Scroll(int region)
        {
            return Dialog.Get<Vector2>(window, region == AvailableRegion ? "_leftScroll" : "_rightScroll");
        }

        protected override void SetScroll(int region, Vector2 value)
        {
            // MUTATION-C: mirrors Widgets.BeginScrollView's ref write to the panel's scroll field; view state only.
            Dialog.Set(window, region == AvailableRegion ? "_leftScroll" : "_rightScroll", value);
        }
    }
}
