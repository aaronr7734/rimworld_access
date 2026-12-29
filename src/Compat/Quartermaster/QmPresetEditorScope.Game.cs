using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// Quartermaster's preset editor: the name and the nudist options, then every stat as one
    /// checkbox under its category (the window draws a box and a separately clickable label for
    /// each). Its search box only narrows that list, which typing already searches here.
    /// Delete, Cancel and Save are the window's own buttons.
    /// </summary>
    internal sealed class QmPresetEditorScope : QmScopeBase
    {
        private const int DetailsRegion = 0;
        private const int BuffsRegion = 1;

        private const float RowHeight = 26f;
        private const float SectionHeight = 24f;

        private readonly List<QmControl> details = new List<QmControl>();
        private readonly List<object> catalog = new List<object>();
        private readonly List<float> tops = new List<float>();
        private readonly SectionPrefixTracker sectionPrefix = new SectionPrefixTracker(trackSilentRows: true, speakFirstLanding: true);

        public QmPresetEditorScope(Window window) : base(window)
        {
        }

        public override string Name => "quartermaster-preset-editor";

        private static QmMembers Editor => QmCompat.Editor;

        private HashSet<StatDef> Selected => Editor.Get<HashSet<StatDef>>(window, "_selected");

        protected override string ComposeOpenAnnouncement()
        {
            object original = Editor.Get<object>(window, "_original");
            string title = original == null
                ? QmCompat.Text("Editor_TitleNew")
                : QmCompat.Text("Editor_TitleEdit", QmCompat.Preset.Get<string>(original, "Label"));
            return CompatText.JoinSentences(new List<string> { title, QmCompat.Text("Editor_Intro") });
        }

        protected override int ContentRegionCount => 2;

        protected override string ContentRegionName(int region)
        {
            return region == DetailsRegion
                ? "RimWorldAccess.Compat.Quartermaster.PresetDetails".Translate().ToString()
                : QmCompat.Text("Group_Buffs");
        }

        protected override string ContentRegionEntryDetail(int region)
        {
            return region == BuffsRegion
                ? CombinePrefixFragments(QmCompat.Text("Editor_PickedCount", Selected.Count), EnterSection(sectionPrefix, region))
                : null;
        }

        protected override List<QmControl> Controls(int region)
        {
            return region == DetailsRegion ? details : null;
        }

        protected override void RefreshContent()
        {
            details.Clear();
            string auto = QmCompat.Text("Editor_AutoName");
            details.Add(QmControl.TextField(editSession, QmCompat.Caption("Editor_Name"),
                Editor.Get<string>(window, "_name").NullOrEmpty() ? auto : null,
                () => Editor.Get<string>(window, "_name"),
                value => Editor.Set(window, "_name", value ?? ""), // MUTATION-C: mirrors DoWindowContents' Widgets.TextField write-back to _name.
                RingWidget(WidgetKind.TextField, ""), AfterEdit));
            AddFlag("Nudist", "_nudist", false);
            AddFlag("NudistStrict", "_nudistStrict", !Editor.Get<bool>(window, "_nudist"));

            if (catalog.Count > 0)
                return;
            float top = 0f;
            string section = null;
            foreach (object entry in QmCompat.ListOf(Editor.Get<object>(window, "_catalog")))
            {
                string category = QmCompat.Item<string>(entry, 0);
                if (category != section)
                {
                    section = category;
                    top += SectionHeight;
                }
                catalog.Add(entry);
                tops.Add(top);
                top += RowHeight;
            }
        }

        private void AddFlag(string key, string field, bool disabled)
        {
            string label = QmCompat.Text("Editor_" + key);
            details.Add(QmControl.Check(label, QmCompat.Text("Tip_Editor" + key), () => Editor.Get<bool>(window, field),
                () => Editor.Set(window, field, !Editor.Get<bool>(window, field)), // MUTATION-C: mirrors DoWindowContents' by-ref Widgets.CheckboxLabeled.
                RingWidget(WidgetKind.Checkbox, label), disabled));
        }

        protected override int ContentItemCount(int region)
        {
            return region == BuffsRegion ? catalog.Count : base.ContentItemCount(region);
        }

        protected override ElementDescription DescribeContentItem(int region, int index)
        {
            if (region != BuffsRegion)
                return base.DescribeContentItem(region, index);
            var stat = QmCompat.Item<StatDef>(catalog[index], 1);
            return new ElementDescription
            {
                Label = StatLabel(stat),
                Role = ElementRole.Checkbox,
                Check = Selected.Contains(stat) ? CheckState.Checked : CheckState.Unchecked,
                Extras = CompatText.JoinSentences(new List<string>
                {
                    QmCompat.Item<float>(catalog[index], 2) < 0f ? QmCompat.Text("Editor_LowerIsBetter") : null,
                    CompatText.Flatten(stat.description),
                }),
            };
        }

        private static string StatLabel(StatDef stat)
        {
            return Editor.Call<string>(null, "StatLabel", stat);
        }

        protected override string ContentRowSearchText(int region, int row)
        {
            return region == BuffsRegion && row < catalog.Count
                ? StatLabel(QmCompat.Item<StatDef>(catalog[row], 1))
                : base.ContentRowSearchText(region, row);
        }

        protected override void ActivateContentItem(int region, int index)
        {
            if (region != BuffsRegion)
            {
                base.ActivateContentItem(region, index);
                return;
            }
            var stat = QmCompat.Item<StatDef>(catalog[index], 1);
            // MUTATION-C: mirrors DrawStatRow's add to and remove from _selected, inline in the draw.
            bool on = Selected.Add(stat);
            if (!on)
                Selected.Remove(stat);
            (on ? SoundDefOf.Checkbox_TurnedOn : SoundDefOf.Checkbox_TurnedOff).PlayOneShotOnCamera();
            AnnounceState();
        }

        protected override string SectionOf(int region, int row)
        {
            return region == BuffsRegion && row < catalog.Count ? QmCompat.Item<string>(catalog[row], 0) : null;
        }

        protected override string AnnouncePrefix(int region, int index)
        {
            return sectionPrefix.Cross(SectionOf(region, index));
        }

        /// <summary>The window's list has no draw method of its own; its rect follows DoWindowContents' layout.</summary>
        internal void RecordContents(Rect inRect)
        {
            float top = inRect.y + 36f + 48f + 36f + 30f + 36f;
            RecordList(BuffsRegion, new Rect(inRect.x, top, inRect.width, inRect.yMax - top - 34f - 8f));
        }

        protected override void RowSpan(int region, int row, out float top, out float height)
        {
            top = tops[row];
            height = RowHeight;
        }

        protected override Vector2 Scroll(int region)
        {
            return Editor.Get<Vector2>(window, "_scroll");
        }

        protected override void SetScroll(int region, Vector2 value)
        {
            // MUTATION-C: mirrors Widgets.BeginScrollView's ref write to _scroll; view state only.
            Editor.Set(window, "_scroll", value);
        }
    }
}
