using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorldAccess.Shell;
using UnityEngine;
using Verse;

namespace RimWorldAccess
{
    /// <summary>
    /// Records where Semi Random Research's window draws each card, stat, era segment and footer
    /// control so the focus ring follows <see cref="SrrResearchScope"/>'s cursor, and scrolls the
    /// column holding the cursor so its row is on screen. Read-only: nothing here touches input.
    /// Footer geometry repeats the window's own layout arithmetic, cited per method.
    /// </summary>
    internal static class SrrDrawPatch
    {
        private const float CardHeight = 48f;
        private const float CardGap = 16f;
        private const float TimingsHeight = 54f;
        private const float GraphHeight = 140f;
        private const float GraphInset = 6f;
        private const float RelatedRowHeight = 42f;
        private const float BackButtonHeight = 32f;
        private const float ScrollbarWidth = 16f;

        private static SrrResearchScope drawing;
        private static Window drawingWindow;
        private static int techLevelTextCalls;
        private static float rightViewHeight;

        public static void Install(Harmony harmony)
        {
            Patch(harmony, SrrCompat.DoWindowContents, nameof(WindowPrefix), nameof(WindowFinalizer), finalizer: true);
            Patch(harmony, SrrCompat.DrawResearchButton, nameof(OfferCardPrefix), null);
            Patch(harmony, SrrCompat.DrawResearchRateUI, nameof(ActiveCardPrefix), null);
            Patch(harmony, SrrCompat.DrawTimings, null, nameof(TimingsPostfix));
            Patch(harmony, SrrCompat.DrawHistoryCard, nameof(HistoryCardPrefix), null);
            Patch(harmony, SrrCompat.DrawSnoozedCard, nameof(SnoozedCardPrefix), null);
            Patch(harmony, SrrCompat.DrawBlockedBySnoozeCard, nameof(SnoozedCardPrefix), null);
            Patch(harmony, SrrCompat.DrawTechLevelProgress, nameof(TechLevelProgressPrefix), null);
            Patch(harmony, SrrCompat.DrawTechLevelText, nameof(TechLevelTextPrefix), null);
            Patch(harmony, SrrCompat.DrawLeftColumnFooter, nameof(LeftFooterPrefix), null);
            Patch(harmony, SrrCompat.DrawHistoryFooter, nameof(HistoryFooterPrefix), null);
            Patch(harmony, SrrCompat.DrawFooterIconButton, nameof(IconButtonPrefix), null);
            Patch(harmony, SrrCompat.DrawHistoryToggleButton, nameof(HistoryTogglePrefix), null);
            Patch(harmony, SrrCompat.DrawAutoPickToggle, null, nameof(AutoPickPostfix));
            Patch(harmony, SrrCompat.DrawAutoOpenToggle, nameof(AutoOpenPrefix), null);
            Patch(harmony, SrrCompat.DrawRightColumn, nameof(RightColumnPrefix), null);
            Patch(harmony, SrrCompat.DrawPrereqRow, nameof(PrereqRowPrefix), null);
            Patch(harmony, SrrCompat.DrawDependentResearchRow, nameof(DependentRowPrefix), null);
            Patch(harmony, SrrCompat.DrawUnlockTile, nameof(UnlockTilePrefix), null);
            Patch(harmony, SrrCompat.DrawDefLink, nameof(DefLinkPrefix), null);
        }

        private static void Patch(Harmony harmony, MethodInfo target, string prefix, string after, bool finalizer = false)
        {
            if (target == null)
            {
                return;
            }
            HarmonyMethod before = prefix != null ? new HarmonyMethod(typeof(SrrDrawPatch), prefix) : null;
            HarmonyMethod tail = after != null ? new HarmonyMethod(typeof(SrrDrawPatch), after) { priority = Priority.Last } : null;
            if (finalizer)
            {
                harmony.Patch(target, prefix: before, finalizer: tail);
            }
            else
            {
                harmony.Patch(target, prefix: before, postfix: tail);
            }
        }

        public static void WindowPrefix(Window __instance)
        {
            drawing = ScreenScopeDrawPatch.ForContentRing(__instance) as SrrResearchScope;
            drawingWindow = drawing != null ? __instance : null;
            techLevelTextCalls = 0;
            // The window returns early on some events, so only the frame's opening Layout pass
            // may clear what the previous frame recorded.
            if (Event.current.type == EventType.Layout)
            {
                drawing?.BeginPass();
            }
        }

        public static Exception WindowFinalizer(Exception __exception)
        {
            drawing = null;
            drawingWindow = null;
            return __exception;
        }

        // ------------------------------------------------------------------
        // Left column: cards and the stats under the current project.
        // ------------------------------------------------------------------

        /// <summary>DrawResearchButton narrows the card by its 8-pixel right gutter before drawing.</summary>
        public static void OfferCardPrefix(ref Rect drawRect, ResearchProjectDef projectDef)
        {
            if (drawing == null)
            {
                return;
            }
            var card = new Rect(drawRect.x, drawRect.y, drawRect.width - 8f, CardHeight);
            RecordLeft(projectDef, card, SrrCompat.LeftScrollRef, SrrCompat.LeftScrollOutHeight(drawingWindow));
        }

        /// <summary>DrawResearchRateUI: the card, then (main project only) the timings strip and the rate graph.</summary>
        public static void ActiveCardPrefix(Rect rect, ResearchProjectDef project, bool isMainProject)
        {
            if (drawing == null)
            {
                return;
            }
            float view = SrrCompat.LeftScrollOutHeight(drawingWindow);
            RecordLeft(project, new Rect(rect.x, rect.y, rect.width, CardHeight), SrrCompat.LeftScrollRef, view);
            if (isMainProject && SrrCompat.ShowGraph())
            {
                float y = rect.y + CardHeight + CardGap + TimingsHeight + CardGap;
                var graph = new Rect(rect.x + GraphInset, y, rect.width - GraphInset * 2f, GraphHeight);
                RecordLeft(SrrResearchScope.GraphKey, graph, SrrCompat.LeftScrollRef, view);
            }
        }

        /// <summary>DrawTimings splits its 8-by-4 contracted rect evenly between the stats.</summary>
        public static void TimingsPostfix(Rect rect)
        {
            if (drawing == null)
            {
                return;
            }
            int count = SrrCompat.Timings(drawingWindow).Count;
            if (count == 0)
            {
                return;
            }
            Rect inner = rect.ContractedBy(8f, 4f);
            float width = inner.width / count;
            float view = SrrCompat.LeftScrollOutHeight(drawingWindow);
            for (int i = 0; i < count; i++)
            {
                var cell = new Rect(inner.x + width * i, inner.y, width, inner.height);
                RecordLeft(SrrResearchScope.TimingKey(i), cell, SrrCompat.LeftScrollRef, view);
            }
        }

        public static void HistoryCardPrefix(Rect drawRect, object entry)
        {
            if (drawing == null)
            {
                return;
            }
            ResearchProjectDef project = SrrCompat.HistoryEntryProject(entry);
            if (project != null)
            {
                RecordLeft(project, drawRect, SrrCompat.HistoryScrollRef, SrrCompat.HistoryOutHeight(drawingWindow));
            }
        }

        public static void SnoozedCardPrefix(Rect drawRect, ResearchProjectDef projectDef)
        {
            if (drawing != null)
            {
                RecordLeft(projectDef, drawRect, SrrCompat.SnoozedScrollRef, SrrCompat.SnoozedOutHeight(drawingWindow));
            }
        }

        private static void RecordLeft(object key, Rect local, AccessTools.FieldRef<object, Vector2> scrollRef, float viewHeight)
        {
            drawing.LeftRects[key] = GuiSpace.VisibleScreenRect(local);
            if (Equals(drawing.LeftFollow, key))
            {
                Follow(scrollRef, local, viewHeight);
                drawing.LeftFollow = null;
            }
        }

        /// <summary>Scrolls the least distance that brings the row fully into the viewport, applied on the next pass.</summary>
        private static void Follow(AccessTools.FieldRef<object, Vector2> scrollRef, Rect local, float viewHeight)
        {
            if (scrollRef == null || viewHeight <= 0f)
            {
                return;
            }
            ref Vector2 scroll = ref scrollRef(drawingWindow);
            if (local.y < scroll.y)
            {
                scroll.y = local.y;
            }
            else if (local.yMax > scroll.y + viewHeight)
            {
                scroll.y = local.yMax - viewHeight;
            }
        }

        // ------------------------------------------------------------------
        // Overview.
        // ------------------------------------------------------------------

        /// <summary>
        /// DrawTechLevelProgress lays each era out as a 50-pixel-tall segment whose width is its
        /// share of all projects; the unified bar is one segment.
        /// </summary>
        public static void TechLevelProgressPrefix(Rect rect)
        {
            if (drawing == null)
            {
                return;
            }
            var bar = new Rect(rect.x, rect.y, rect.width, 50f);
            if (!SrrCompat.ColorAndGroupByTechLevel())
            {
                drawing.OverviewRects[SrrResearchScope.UnifiedProgressKey] = GuiSpace.VisibleScreenRect(bar);
                return;
            }
            TechLevel[] levels = SrrCompat.ProgressTechLevels();
            float sum = 0f;
            foreach (TechLevel level in levels)
            {
                if (SrrCompat.TechLevelCounts(drawingWindow, level, out int _, out int total))
                {
                    sum += total;
                }
            }
            if (sum <= 0f)
            {
                return;
            }
            float x = bar.x;
            foreach (TechLevel level in levels)
            {
                if (!SrrCompat.TechLevelCounts(drawingWindow, level, out int _, out int total) || total == 0)
                {
                    continue;
                }
                float width = total / sum * bar.width;
                drawing.OverviewRects[level] = GuiSpace.VisibleScreenRect(new Rect(x, bar.y, width, bar.height));
                x += width;
            }
        }

        /// <summary>DrawLeftColumn draws the faction's tech level, then the world's.</summary>
        public static void TechLevelTextPrefix(Rect rect)
        {
            if (drawing == null)
            {
                return;
            }
            string key = techLevelTextCalls == 0 ? SrrResearchScope.FactionKey : SrrResearchScope.WorldKey;
            techLevelTextCalls++;
            drawing.OverviewRects[key] = GuiSpace.VisibleScreenRect(rect);
        }

        // ------------------------------------------------------------------
        // Footer.
        // ------------------------------------------------------------------

        /// <summary>Mirrors DrawLeftColumnFooter's layout: two or three equal buttons centered in the footer band.</summary>
        public static void LeftFooterPrefix(Rect leftRect, float totalFooterHeight, float footerPaddingTop,
            float footerHeight, float footerButtonWidth, float buttonSpacing)
        {
            if (drawing == null)
            {
                return;
            }
            var band = new Rect(leftRect.x, leftRect.yMax - totalFooterHeight, leftRect.width, totalFooterHeight);
            bool reroll = SrrCompat.RerollShown();
            int count = reroll ? 3 : 2;
            if (!reroll)
            {
                buttonSpacing = Mathf.Max(buttonSpacing, (band.width - footerButtonWidth * 2f) / 3f);
            }
            float total = footerButtonWidth * count + buttonSpacing * (count - 1);
            float x = band.x + (band.width - total) / 2f;
            float y = band.y + footerPaddingTop;
            string[] keys = reroll ? new[] { "tree", "reroll", "start" } : new[] { "tree", "start" }; // l10n-exempt: rect keys
            for (int i = 0; i < keys.Length; i++)
            {
                RecordFooter(keys[i], new Rect(x + (footerButtonWidth + buttonSpacing) * i, y, footerButtonWidth, footerHeight));
            }
        }

        /// <summary>Mirrors DrawHistoryFooter: one 120-pixel Back button centered in the band.</summary>
        public static void HistoryFooterPrefix(Rect leftRect, float totalFooterHeight, float footerPaddingTop, float footerHeight)
        {
            if (drawing == null)
            {
                return;
            }
            var band = new Rect(leftRect.x, leftRect.yMax - totalFooterHeight, leftRect.width, totalFooterHeight);
            RecordFooter("back", new Rect(band.x + (band.width - 120f) / 2f, band.y + footerPaddingTop, 120f, footerHeight)); // l10n-exempt: rect key
        }

        public static void IconButtonPrefix(Rect rect, string tooltipKey)
        {
            if (drawing != null && tooltipKey != null)
            {
                RecordFooter(tooltipKey, rect);
            }
        }

        public static void HistoryTogglePrefix(Rect rect)
        {
            if (drawing != null)
            {
                RecordFooter("history", rect); // l10n-exempt: rect key
            }
        }

        /// <summary>DrawAutoPickToggle returns the right edge of its label.</summary>
        public static void AutoPickPostfix(Rect toggleRect, float __result)
        {
            if (drawing != null)
            {
                RecordFooter("auto", new Rect(toggleRect.x, toggleRect.y, __result - toggleRect.x, toggleRect.height)); // l10n-exempt: rect key
            }
        }

        /// <summary>Mirrors DrawFooterToggle: the label sits 6 pixels right of the switch, 4 pixels wider than its text.</summary>
        public static void AutoOpenPrefix(Rect toggleRect)
        {
            if (drawing == null)
            {
                return;
            }
            GameFont font = Text.Font;
            Text.Font = GameFont.Small;
            float labelWidth = Text.CalcSize(CompatText.ModText("CM_Semi_Random_Research_AutoOpenToggleLabel")).x + 4f;
            Text.Font = font;
            RecordFooter("autoOpen", new Rect(toggleRect.x, toggleRect.y, toggleRect.width + 6f + labelWidth, toggleRect.height)); // l10n-exempt: rect key
        }

        private static void RecordFooter(string key, Rect rect)
        {
            drawing.FooterRects[key] = GuiSpace.VisibleScreenRect(rect);
        }

        // ------------------------------------------------------------------
        // Right column.
        // ------------------------------------------------------------------

        /// <summary>
        /// DrawRightColumn scrolls everything below its optional full-width "Back to" button,
        /// which sits at the top of the scrolled content.
        /// </summary>
        public static void RightColumnPrefix(Rect rightRect)
        {
            if (drawing == null)
            {
                return;
            }
            rightViewHeight = rightRect.height;
            drawing.RightColumnRect = GuiSpace.VisibleScreenRect(rightRect);
            if (Equals(drawing.RightFollow, SrrResearchScope.BackRowKey))
            {
                SrrCompat.RightScrollRef(drawingWindow).y = 0f;
                drawing.RightFollow = null;
            }
            float scrolled = SrrCompat.RightScrollRef(drawingWindow).y;
            var back = new Rect(rightRect.x, rightRect.y - scrolled, rightRect.width - ScrollbarWidth, BackButtonHeight);
            drawing.BackButtonRect = GuiSpace.VisibleScreenRect(back);
        }

        /// <summary>DrawPrereqRow and DrawDependentResearchRow draw a 42-pixel row inset 6 pixels from the left.</summary>
        public static void PrereqRowPrefix(ResearchProjectDef prereq, ref Rect rect)
        {
            RecordRight(prereq, new Rect(rect.xMin + 6f, rect.yMin, rect.width - 6f, RelatedRowHeight));
        }

        public static void DependentRowPrefix(ResearchProjectDef dependent, ref Rect rect)
        {
            RecordRight(dependent, new Rect(rect.xMin + 6f, rect.yMin, rect.width - 6f, RelatedRowHeight));
        }

        public static void UnlockTilePrefix(Rect tile, Def def)
        {
            RecordRight(def, tile);
        }

        public static void DefLinkPrefix(Rect rect, Def def)
        {
            RecordRight(def, rect);
        }

        private static void RecordRight(Def def, Rect local)
        {
            if (drawing == null || def == null)
            {
                return;
            }
            drawing.RightRects[def] = GuiSpace.VisibleScreenRect(local);
            if (ReferenceEquals(drawing.RightFollow, def))
            {
                Follow(SrrCompat.RightScrollRef, local, rightViewHeight);
                drawing.RightFollow = null;
            }
        }
    }
}
