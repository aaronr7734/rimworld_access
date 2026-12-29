using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// Quartermaster's pin picker: the body sections, the filters, then the section's apparel as
    /// checkboxes, checked meaning pinned. The clear and Done buttons are the window's own.
    /// </summary>
    internal sealed class QmSetItemPickerScope : QmScopeBase
    {
        private const int SectionsRegion = 0;
        private const int FiltersRegion = 1;
        private const int ItemsRegion = 2;

        private const float RowHeight = 30f;

        private readonly List<QmControl> sections = new List<QmControl>();
        private readonly List<QmControl> filters = new List<QmControl>();
        private readonly List<object> items = new List<object>();
        private bool landed;

        public QmSetItemPickerScope(Window window) : base(window)
        {
            Claim(SharedMenuGrammar.Info, e => OpenInfoCard(), when: () => Model.RegionIndex == ItemsRegion && items.Count > 0);
        }

        public override string Name => "quartermaster-set-items";

        private static QmMembers Picker => QmCompat.Picker;

        private static ThingDef DefOf(object rec)
        {
            return QmCompat.Armor.Get<ThingDef>(rec, "ArmorDef");
        }

        protected override string ComposeOpenAnnouncement()
        {
            return CompatText.JoinSentences(new List<string> { QmCompat.Text("Picker_TitleAll"), QmCompat.Text("Picker_Intro") });
        }

        public override void OnPush()
        {
            RefreshModel();
            if (!landed)
            {
                landed = true;
                Model.MoveToRegion(ItemsRegion);
            }
            base.OnPush();
        }

        protected override int ContentRegionCount => 3;

        protected override string ContentRegionName(int region)
        {
            switch (region)
            {
                case SectionsRegion: return "RimWorldAccess.Compat.Quartermaster.BodySections".Translate();
                case FiltersRegion: return "RimWorldAccess.Compat.Quartermaster.Filters".Translate();
                default: return SectionLabel(Picker.Get<string>(window, "_section"));
            }
        }

        protected override string ContentRegionEntryDetail(int region)
        {
            return region == ItemsRegion ? QmCompat.Text("Picker_PinnedCount", QmCompat.Pins.Get<int>(null, "Count")) : null;
        }

        private static string SectionLabel(string key)
        {
            return QmCompat.Texts.Call<string>(null, "BodySection", key);
        }

        protected override List<QmControl> Controls(int region)
        {
            return region == SectionsRegion ? sections : region == FiltersRegion ? filters : null;
        }

        protected override void RefreshContent()
        {
            sections.Clear();
            foreach (string key in Picker.Get<string[]>(null, "SectionKeys"))
            {
                string captured = key;
                int pinned = Picker.Call<int>(window, "PinnedIn", key);
                string label = SectionLabel(key);
                sections.Add(QmControl.Choice(label, pinned > 0 ? "RimWorldAccess.Compat.Quartermaster.PinnedHere".Translate(pinned).ToString() : null,
                    ElementRole.Tab, () => Picker.Get<string>(window, "_section") == captured, () => SelectSection(captured),
                    RingWidget(WidgetKind.Label, pinned > 0 ? label + "  (" + pinned + ")" : label)));
            }

            filters.Clear();
            filters.Add(QmControl.TextField(editSession, QmCompat.Caption("Excl_SearchLabel"), null, () => Picker.Get<string>(window, "_search"),
                value => Picker.Set(window, "_search", value ?? ""), // MUTATION-C: mirrors DrawControlRow's Widgets.TextField write-back to _search.
                RingWidget(WidgetKind.TextField, ""), AfterEdit));
            string pinnedOnly = QmCompat.Text("Picker_PinnedOnly");
            filters.Add(QmControl.Check(pinnedOnly, null, () => Picker.Get<bool>(window, "_pinnedOnly"),
                () => Picker.Set(window, "_pinnedOnly", !Picker.Get<bool>(window, "_pinnedOnly")), // MUTATION-C: mirrors DrawControlRow's inline tick button.
                RingLabel(pinnedOnly)));

            // DrawList's own filter, which it runs only while drawing.
            string query = Picker.Get<string>(window, "_search").Trim().ToLowerInvariant();
            bool onlyPinned = Picker.Get<bool>(window, "_pinnedOnly");
            items.Clear();
            items.AddRange(QmCompat.ListOf(Picker.Get<object>(window, "Pool")).Where(rec =>
                (!onlyPinned || QmCompat.IsPinned(DefOf(rec)))
                && (query.Length == 0 || DefOf(rec).label.IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0
                    || QmCompat.Slots.Call<bool>(null, "Matches", DefOf(rec), query))));
        }

        private void SelectSection(string key)
        {
            // MUTATION-C: mirrors DrawSectionTabs' tab click, inline in the draw.
            Picker.Set(window, "_section", key);
            SetScroll(ItemsRegion, Vector2.zero);
        }

        protected override int ContentItemCount(int region)
        {
            return region == ItemsRegion ? Mathf.Max(items.Count, 1) : base.ContentItemCount(region);
        }

        protected override ElementDescription DescribeContentItem(int region, int index)
        {
            if (region != ItemsRegion)
                return base.DescribeContentItem(region, index);
            if (index >= items.Count)
            {
                bool none = QmCompat.ListOf(Picker.Get<object>(window, "Pool")).Count == 0;
                return new ElementDescription { Label = QmCompat.Text(none ? "Picker_NoApparel" : "Picker_NoMatch"), ReadOnly = true };
            }
            object rec = items[index];
            ThingDef def = DefOf(rec);
            return new ElementDescription
            {
                Label = def.LabelCap,
                Role = ElementRole.Checkbox,
                Check = QmCompat.IsPinned(def) ? CheckState.Checked : CheckState.Unchecked,
                Extras = CompatText.JoinSentences(new List<string>
                {
                    "RimWorldAccess.Compat.Quartermaster.Ratings".Translate(
                        QmCompat.Armor.Get<float>(rec, "SharpRating").ToStringPercent("F0"),
                        QmCompat.Armor.Get<float>(rec, "BluntRating").ToStringPercent("F0"),
                        QmCompat.Armor.Get<float>(rec, "HeatRating").ToStringPercent("F0")),
                    StateText(rec, def),
                }),
            };
        }

        /// <summary>The red state text and, for a pin that cannot take effect, its tooltip.</summary>
        private static string StateText(object rec, ThingDef def)
        {
            if (QmCompat.Armor.Get<bool>(rec, "UserExcluded"))
                return CompatText.JoinSentences(new List<string> { QmCompat.Text("Picker_Hidden"), QmCompat.Text("Tip_PinnedButHidden") });
            if (!QmCompat.Wearer.Call<bool>(null, "Fits", def))
            {
                return CompatText.JoinSentences(new List<string>
                {
                    QmCompat.Text("Picker_WrongWearer"),
                    QmCompat.IsPinned(def) ? QmCompat.Text("Tip_PinnedWrongWearer", QmCompat.Wearer.Get<string>(null, "CurrentLabel")) : null,
                });
            }
            return QmCompat.Armor.Get<bool>(rec, "IsFullyAvailable")
                ? null
                : QmCompat.Text("NeedsReason", QmCompat.Armor.Get<string>(rec, "BlockReason"));
        }

        protected override void ActivateContentItem(int region, int index)
        {
            if (region != ItemsRegion)
            {
                base.ActivateContentItem(region, index);
                return;
            }
            if (index >= items.Count)
            {
                AnnounceCurrentItem();
                return;
            }
            ThingDef def = DefOf(items[index]);
            bool pin = !QmCompat.IsPinned(def);
            QmCompat.Pins.Call(null, "SetEnforced", def.defName, pin);
            (pin ? SoundDefOf.Checkbox_TurnedOn : SoundDefOf.Checkbox_TurnedOff).PlayOneShotOnCamera();
            if (!pin && Picker.Get<bool>(window, "_pinnedOnly"))
            {
                // The row just left the list.
                RefreshModel();
                AnnounceCurrentItem();
                return;
            }
            AnnounceState();
        }

        private void OpenInfoCard()
        {
            object rec = items[CursorRow()];
            QmCompat.OpenInfoCard(DefOf(rec), QmCompat.Armor.Get<ThingDef>(rec, "StuffDef"), null);
        }

        protected override string ContentRowSearchText(int region, int row)
        {
            return region == ItemsRegion && row < items.Count ? DefOf(items[row]).LabelCap.ToString() : base.ContentRowSearchText(region, row);
        }

        protected override void RowSpan(int region, int row, out float top, out float height)
        {
            top = row * RowHeight;
            height = RowHeight;
        }

        protected override Vector2 Scroll(int region)
        {
            return Picker.Get<Vector2>(window, "_scroll");
        }

        protected override void SetScroll(int region, Vector2 value)
        {
            // MUTATION-C: mirrors Widgets.BeginScrollView's ref write to _scroll; view state only.
            Picker.Set(window, "_scroll", value);
        }

        internal void RecordItems(Rect rect)
        {
            RecordList(ItemsRegion, rect);
        }

        // The clear-search "x" and each row's Pin button are modelled as rows here.
        protected override bool KeepCapturedButton(string rawLabel)
        {
            return rawLabel == CompatText.ModText("QM_Done")
                || rawLabel == CompatText.ModArgs("QM_Picker_ClearAllPins", QmCompat.Pins.Get<int>(null, "Count"))
                || rawLabel == CompatText.ModArgs("QM_Picker_ClearPins", SectionLabel(Picker.Get<string>(window, "_section")));
        }

        protected override string CapturedButtonTip(int captureIndex, string rawLabel)
        {
            return rawLabel == CompatText.ModArgs("QM_Picker_ClearAllPins", QmCompat.Pins.Get<int>(null, "Count"))
                ? QmCompat.Text("Tip_ClearAllPins")
                : null;
        }
    }
}
