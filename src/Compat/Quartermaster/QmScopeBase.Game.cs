using System.Collections.Generic;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// Shared by the Quartermaster windows: regions made of <see cref="QmControl"/> rows, and lists
    /// the window virtualizes, whose rows are ringed and scrolled into view from the list's own rect.
    /// </summary>
    internal abstract class QmScopeBase : ScreenScope
    {
        protected const string ContextMenuActionId = "quartermaster.contextMenu";
        protected const string DeleteActionId = "quartermaster.hideItem";
        protected const string NextSectionActionId = "quartermaster.jumpToNextSection";
        protected const string PreviousSectionActionId = "quartermaster.jumpToPreviousSection";

        protected readonly Window window;
        protected readonly TextFieldEditSession editSession = new TextFieldEditSession();
        private readonly Dictionary<int, Rect> listRects = new Dictionary<int, Rect>();
        private int scrolledRegion = -1;
        private int scrolledIndex = -1;

        protected QmScopeBase(Window window)
        {
            this.window = window;
            RegisterPopTeardown(editSession.CancelIfActive);
            Claim(NextSectionActionId, e => JumpSection(1), when: InSectionedRegion);
            Claim(PreviousSectionActionId, e => JumpSection(-1), when: InSectionedRegion);
        }

        protected internal override Window OwnedWindow => window;

        protected override bool EnableTypeahead => true;

        protected override bool CaptureWidgetRects => true;

        /// <summary>The control rows of a region, or null when the region is a list the scope describes itself.</summary>
        protected abstract List<QmControl> Controls(int region);

        /// <summary>The data row the cursor is on, or -1 (a table's header, or an empty region).</summary>
        protected int CursorRow()
        {
            ListModel region = Model.CurrentRegion;
            if (region == null || region.IsEmpty)
                return -1;
            return Model.CurrentTable != null ? region.Index - 1 : region.Index;
        }

        protected override int ContentItemCount(int region)
        {
            return Controls(region)?.Count ?? 0;
        }

        protected override ElementDescription DescribeContentItem(int region, int index)
        {
            List<QmControl> controls = Controls(region);
            return controls != null && index < controls.Count ? controls[index].Description() : new ElementDescription();
        }

        protected override void ActivateContentItem(int region, int index)
        {
            QmControl control = Controls(region)[index];
            if (control.Activate == null)
            {
                AnnounceCurrentItem();
                return;
            }
            control.Activate();
            if (!control.OpensUi)
                AnnounceState();
        }

        protected override bool CanAdjustContentItem(int region, int index)
        {
            List<QmControl> controls = Controls(region);
            return controls != null && index < controls.Count && controls[index].Adjust != null;
        }

        protected override void AdjustContentItem(int region, int index, int direction)
        {
            Controls(region)[index].Adjust(direction);
            RimWorld.SoundDefOf.DragSlider.PlayOneShotOnCamera();
            AnnounceState();
        }

        /// <summary>The focused row's new state alone, after an action on it.</summary>
        protected void AnnounceState()
        {
            RefreshModel();
            int row = CursorRow();
            if (row >= 0 && !RelocatedThisRefresh)
            {
                TolkHelper.SpeakData(AnnouncementComposer.ComposeStateChange(
                    DescribeContentItem(Model.RegionIndex, row), TranslatedShellVocabulary.Instance));
            }
        }

        // The edit session's exit already re-reads the row when the scope regains focus.
        protected void AfterEdit()
        {
            RefreshModel();
        }

        // ---- Sections ----

        /// <summary>The section a list row belongs to, or null when the region has none.</summary>
        protected virtual string SectionOf(int region, int row)
        {
            return null;
        }

        /// <summary>The section under the cursor for a region's entry announcement, which also stops the next row repeating it.</summary>
        protected string EnterSection(SectionPrefixTracker tracker, int region)
        {
            tracker.Reset();
            int row = CursorRow();
            return row >= 0 ? tracker.Cross(SectionOf(region, row)) : null;
        }

        private bool InSectionedRegion()
        {
            int row = CursorRow();
            return Model.RegionIndex < ContentRegionCount && SectionOf(Model.RegionIndex, row < 0 ? 0 : row) != null;
        }

        private void JumpSection(int direction)
        {
            int region = Model.RegionIndex;
            int count = ContentItemCount(region);
            int row = CursorRow();
            int target = -1;
            if (direction > 0)
            {
                for (int i = Mathf.Max(row, 0) + 1; i < count && target < 0; i++)
                {
                    if (SectionOf(region, i) != SectionOf(region, i - 1))
                        target = i;
                }
            }
            else if (row > 0)
            {
                target = row - 1;
                while (target > 0 && SectionOf(region, target - 1) == SectionOf(region, target))
                    target--;
            }
            if (target < 0)
            {
                MenuHelper.PlayEdgeTone();
                return;
            }
            LandCursorAt(region, Model.CurrentTable != null ? target + 1 : target);
        }

        // ---- Focus ring and scrolling ----

        /// <summary>Called as the window draws a virtualized list, before its scroll view opens.</summary>
        internal void RecordList(int region, Rect listRect)
        {
            listRects[region] = GuiSpace.ToScreen(listRect);
            if (region != Model.RegionIndex)
                return;
            int row = CursorRow();
            if (row < 0 || (region == scrolledRegion && row == scrolledIndex))
                return;
            scrolledRegion = region;
            scrolledIndex = row;
            RowSpan(region, row, out float top, out float height);
            Vector2 scroll = Scroll(region);
            if (top < scroll.y)
                scroll.y = top;
            else if (top + height > scroll.y + listRect.height)
                scroll.y = top + height - listRect.height;
            else
                return;
            SetScroll(region, scroll);
        }

        /// <summary>A row's offset and height inside its list's scroll view.</summary>
        protected abstract void RowSpan(int region, int row, out float top, out float height);

        protected abstract Vector2 Scroll(int region);

        protected abstract void SetScroll(int region, Vector2 value);

        protected internal override Rect FocusedContentRect()
        {
            int region = Model.RegionIndex;
            int row = CursorRow();
            if (region >= ContentRegionCount || row < 0)
                return default(Rect);
            List<QmControl> controls = Controls(region);
            if (controls != null)
                return row < controls.Count && controls[row].Ring != null ? controls[row].Ring() : default(Rect);
            if (!listRects.TryGetValue(region, out Rect list) || row >= ContentItemCount(region))
                return default(Rect);
            RowSpan(region, row, out float top, out float height);
            float y = list.y + top - Scroll(region).y;
            return Rect.MinMaxRect(list.x, Mathf.Max(y, list.y), list.xMax - 16f, Mathf.Min(y + height, list.yMax));
        }

        protected System.Func<Rect> RingLabel(string label, int ordinal = 0)
        {
            return () => FindCapturedWidgetRect(WidgetKind.Label, label, ordinal);
        }

        protected System.Func<Rect> RingWidget(WidgetKind kind, string label, int ordinal = 0)
        {
            return () => FindCapturedWidgetRect(kind, label, ordinal);
        }
    }
}
