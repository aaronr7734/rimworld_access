using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using static RimWorldAccess.Shell.CompatText;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// Keyboard support for Colony Manager Redux's threshold details window
    /// (<c>ColonyManagerRedux.WindowTriggerThresholdDetails</c>), the window a job's threshold line
    /// opens. The window is one vanilla <c>ThingFilterUI</c> panel with controls under it, so this is a
    /// <see cref="FilterTreeScopeBase"/> subclass attached to a real window, and the controls are its
    /// leading rows: the operator and exact count, how the target is set, and the stockpile strip.
    /// The mod drops and adds controls with the operator and the target mode, so the rows are rebuilt
    /// on every refresh.
    ///
    /// ROW ORDER DEVIATION, deliberate: the mod draws the filter tree FIRST and the controls under
    /// it, while the base puts leading rows above the tree. The base's order stands — the controls are
    /// one short run reachable with Home, and it matches every other filter screen.
    ///
    /// ESCAPE CLOSES THIS WINDOW; ENTER NEVER DOES. The window's own body closes it on ANY Return
    /// KeyDown it sees (Window_TriggerThresholdDetails.cs:168-172), which is not
    /// <c>Window.OnAcceptKeyPressed</c> and so out of <see cref="WindowKeyRouter"/>'s reach, while
    /// Enter here belongs to the focused row. <see cref="CmrThresholdWindowAcceptGuardPatch"/>
    /// therefore masks the keyCode around that body while this scope owns the window — the QA R6
    /// mask/restore, never an <c>Event.current.Use()</c> that would starve this scope's own claims on
    /// one of the two pass orderings. <see cref="OwnsCancel"/> is true, so vanilla's two independent
    /// cancel passes stay blocked and <see cref="OnFilterTreeClose"/> removes the window once,
    /// stamping the cancel frame first so the same Escape cannot walk on and close the manager window
    /// underneath.
    /// </summary>
    internal sealed class CmrThresholdWindowScope : FilterTreeScopeBase
    {
        private readonly Window window;
        private readonly object trigger;
        private readonly CmrRowEditor editor = new CmrRowEditor();
        private readonly List<CmrDetailRow> rows = new List<CmrDetailRow>();
        private readonly List<Func<Rect>> rowRects = new List<Func<Rect>>();
        private int targetModeLines;

        private CmrThresholdWindowScope(Window window, object trigger)
        {
            this.window = window;
            this.trigger = trigger;

            RegisterPopTeardown(editor.CancelIfActive);
        }

        /// <summary>
        /// Declines (null) when the trigger cannot be read: with no trigger there is no filter,
        /// operator or count, and a modal scope over an empty screen would be worse than none.
        /// </summary>
        public static FocusScope TryCreate(Window window)
        {
            object trigger = CmrCompat.Threshold.TriggerOf(window);
            return trigger == null ? null : new CmrThresholdWindowScope(window, trigger);
        }

        public override string Name
        {
            get { return "cmr-threshold"; }
        }

        protected internal override Window OwnedWindow
        {
            get { return window; }
        }

        /// <summary>The mod's own bare noun for what this window configures; the window itself carries no title.</summary>
        protected override string TreeRegionLabel
        {
            get { return ModText("ColonyManagerRedux.Threshold"); }
        }

        protected override ThingFilterSessionCore.FilterContext BuildFilterContext()
        {
            ThingFilter current = CmrCompat.Threshold.ThresholdFilter(trigger);
            ThingFilter parent = CmrCompat.Threshold.ParentFilter(trigger);
            return new ThingFilterSessionCore.FilterContext
            {
                CurrentFilter = current,
                ParentFilter = parent,
                // The window passes no force-hidden filters of its own
                // (Window_TriggerThresholdDetails.cs:56-61).
                ForceHiddenFilters = null,
                DisplayRoot = RootNode(parent, current),
            };
        }

        /// <summary>
        /// Every text button this window draws is already a row of this screen's content — the
        /// operator button, and the filter panel's ClearAll/AllowAll prefix rows — so capturing them
        /// would build a Buttons region of duplicates, one reading as the operator's bare glyph.
        /// There is no other text button, so nothing is lost.
        /// </summary>
        protected override bool CaptureWindowButtons
        {
            get { return false; }
        }

        protected override bool ShowHitPointsRange
        {
            get { return CmrCompat.Threshold.ParentFilter(trigger).allowedHitPointsConfigurable; }
        }

        protected override bool ShowQualityRange
        {
            get { return CmrCompat.Threshold.ParentFilter(trigger).allowedQualitiesConfigurable; }
        }

        // The controls the window draws around the filter tree.

        protected override void RefreshContent()
        {
            BuildRows();
            base.RefreshContent();
        }

        private void BuildRows()
        {
            rows.Clear();
            rowRects.Clear();
            targetModeLines = 0;
            bool hasThreshold = CmrCompat.Threshold.HasThreshold(trigger);
            bool scaled = hasThreshold && CmrCompat.Threshold.IsScaled(trigger);

            AddRow(OperatorRow(), () => hasThreshold ? HalfLine(0, right: false) : Line(0));
            if (scaled)
            {
                AddRow(ComputedTargetRow(), () => HalfLine(0, right: true));
            }
            else if (hasThreshold)
            {
                AddRow(CmrThresholdRows.CountRow(null, trigger,
                    () => CmrCompat.Threshold.TargetCount(trigger).ToString(CultureInfo.InvariantCulture),
                    OperatorTip), () => HalfLine(0, right: true));
            }
            if (hasThreshold && CmrCompat.Threshold.CanScale)
            {
                AddLine(CmrThresholdRows.TargetModeRow(null, trigger, includeFixed: true));
            }
            if (scaled)
            {
                int line = ++targetModeLines;
                AddRow(CmrThresholdRows.AmountRow(null, trigger), () => AmountOrBase(line, isBase: false));
                AddRow(CmrThresholdRows.BaseRow(null, trigger), () => AmountOrBase(line, isBase: true));
                foreach (CmrDetailRow row in CmrThresholdRows.ScalerRows(null, trigger))
                {
                    AddLine(row);
                }
            }
            AddRow(StockpileRow(), StockpileStrip);
        }

        private void AddRow(CmrDetailRow row, Func<Rect> rect)
        {
            rows.Add(row);
            rowRects.Add(rect);
        }

        /// <summary>A row with a full-width line of its own under the operator.</summary>
        private void AddLine(CmrDetailRow row)
        {
            int line = ++targetModeLines;
            AddRow(row, () => Line(line));
        }

        private CmrDetailRow RowAt(int index)
        {
            return index >= 0 && index < rows.Count ? rows[index] : null;
        }

        protected override int SubclassLeadingRowCount
        {
            get { return rows.Count; }
        }

        protected override ElementDescription DescribeSubclassLeadingRow(int index)
        {
            CmrDetailRow row = RowAt(index);
            if (row == null)
            {
                return new ElementDescription();
            }
            ElementDescription d = row.Describe();
            if (row.CanAdjust != null)
            {
                d.AtMinimum = !row.CanAdjust(-1);
                d.AtMaximum = !row.CanAdjust(1);
            }
            return d;
        }

        protected override void ActivateSubclassLeadingRow(int index)
        {
            CmrDetailRow row = RowAt(index);
            if (row == null)
            {
                return;
            }
            Action announce = delegate
            {
                RefreshModel();
                AnnounceLeadingRowChange(index);
            };
            if (editor.TryBeginEdit(row, () => RowAt(index), RefreshModel, announce))
            {
                return;
            }
            if (row.Choices != null && CmrRowEditor.OpenPicker(row.Choices(), row.Value(), row.Label, announce))
            {
                return;
            }
            if (row.Activate == null)
            {
                AnnounceCurrentItem();
                return;
            }
            row.Activate();
            announce();
        }

        protected override bool CanAdjustSubclassLeadingRow(int index)
        {
            CmrDetailRow row = RowAt(index);
            return row != null && row.CanAdjust != null && (row.CanAdjust(-1) || row.CanAdjust(1));
        }

        protected override void AdjustSubclassLeadingRow(int index, int direction)
        {
            CmrDetailRow row = RowAt(index);
            if (row == null || !row.CanAdjust(direction))
            {
                // Already at that bound: re-announce in place so the boundary word is heard.
                AnnounceCurrentItem();
                return;
            }
            row.Adjust(direction);
            SoundDefOf.DragSlider.PlayOneShotOnCamera();
            RefreshModel();
            AnnounceLeadingRowChange(index);
        }

        // The focus ring for the controls above: the window draws nothing the capture engines can see
        // for them, but its layout is closed-form (WindowTriggerThresholdDetails.DoWindowContents).

        private static readonly Func<Window, float> MarginOf =
            AccessTools.MethodDelegate<Func<Window, float>>(AccessTools.PropertyGetter(typeof(Window), "Margin"));

        private const float TitleHeight = 25f;

        protected internal override Rect FocusedContentRect()
        {
            if (!CursorInTreeRegion)
            {
                return default(Rect);
            }
            ListModel region = Model.CurrentRegion;
            if (region == null || region.IsEmpty)
            {
                return default(Rect);
            }
            if (region.Index < 0 || region.Index >= rowRects.Count)
            {
                // A tree row or a filter-action row: ThingFilterTreeSync rings those.
                return default(Rect);
            }
            return GuiSpace.ToScreen(rowRects[region.Index]());
        }

        private const float LineHeight = 30f;

        /// <summary>The strip shows its cells two to a row and scrolls past three rows. The mod draws a button per stockpile inside it; here it is one row.</summary>
        private Rect StockpileStrip()
        {
            float margin = MarginOf(window);
            int cellRows = Math.Min((CmrCompat.Threshold.Stockpiles(trigger).Count + 2) / 2, 3);
            Rect content = WindowContentRect(margin).ContractedBy(6f);
            float linesBelow = (targetModeLines + 1) * (margin + LineHeight);
            return new Rect(content.xMin, content.yMax - linesBelow - cellRows * LineHeight, content.width,
                cellRows * LineHeight);
        }

        /// <summary>Line 0 holds the operator and the count; the target mode and its settings follow.</summary>
        private Rect Line(int line)
        {
            float margin = MarginOf(window);
            Rect strip = StockpileStrip();
            return new Rect(strip.xMin, strip.yMax + margin + line * (margin + LineHeight), strip.width, LineHeight);
        }

        private Rect HalfLine(int line, bool right)
        {
            float margin = MarginOf(window);
            Rect half = Line(line);
            half.width = (half.width - margin) / 2f;
            if (right)
            {
                half.x = half.xMax + margin;
            }
            return half;
        }

        /// <summary>The amount and base fields share a line, each beside its own label (ScaledTargetFields.Draw).</summary>
        private Rect AmountOrBase(int line, bool isBase)
        {
            Rect rect = Line(line);
            GameFont font = Text.Font;
            Text.Font = GameFont.Small;
            float amountLabel = CmrCompat.Threshold.ModeLabelWidth(trigger);
            float baseLabel = Mathf.Ceil(Text.CalcSize(ModText("ColonyManagerRedux.Threshold.Scaled.Base")).x);
            Text.Font = font;
            float field = (rect.width - amountLabel - baseLabel - 18f) / 2f;
            float amountWidth = amountLabel + 6f + field;
            return isBase
                ? new Rect(rect.x + amountWidth + 6f, rect.y, baseLabel + 6f + field, rect.height)
                : new Rect(rect.x, rect.y, amountWidth, rect.height);
        }

        /// <summary>
        /// The rect Window.InnerWindowOnGUI hands DoWindowContents, in window-local space: the
        /// window contracted by its own Margin, pushed down further by Margin plus the title bar
        /// when the window carries an optionalTitle (this one does not).
        /// </summary>
        private Rect WindowContentRect(float margin)
        {
            float titleOffset = string.IsNullOrEmpty(window.optionalTitle) ? 0f : margin + TitleHeight;
            return new Rect(
                margin,
                margin + titleOffset,
                window.windowRect.width - margin * 2f,
                window.windowRect.height - margin * 2f - titleOffset);
        }

        // Operator: the window's own button, whose click opens a float menu of every operator the job
        // accepts.

        /// <summary>
        /// The operator's own NAME, the same key its float-menu option carries, rather than the
        /// button's glyph: the glyphs render the same fact, and the mod localizes the names in every
        /// language it ships.
        /// </summary>
        private CmrDetailRow OperatorRow()
        {
            List<object> ops = CmrCompat.Threshold.SupportedOps(trigger);
            var choices = new List<CmrPickerChoice>(ops.Count);
            foreach (object value in ops)
            {
                object op = value;
                choices.Add(new CmrPickerChoice(ModText(CmrCompat.Threshold.OpLabelKey(op)),
                    () => CmrCompat.Threshold.SetOp(trigger, op)));
            }
            return CmrThresholdRows.ChoiceRow(null, "RimWorldAccess.Cmr.Threshold.OperatorRow".Translate(),
                OperatorTip, choices, () => ops.IndexOf(CmrCompat.Threshold.Op(trigger)));
        }

        /// <summary>The window puts this same tip, with the current count folded in, on the operator button and on the count field beside it.</summary>
        private string OperatorTip()
        {
            string key = CmrCompat.Threshold.OpLabelKey(CmrCompat.Threshold.Op(trigger));
            return key.Length == 0
                ? ""
                : Flatten(ModArgs(key + ".Tip", CmrCompat.Threshold.TargetCount(trigger)));
        }

        /// <summary>A scaled target works its count out, so the window draws a label where the count field was.</summary>
        private CmrDetailRow ComputedTargetRow()
        {
            return new CmrDetailRow
            {
                Label = "RimWorldAccess.Cmr.Threshold.TargetCountRow".Translate(),
                Value = () => CmrCompat.Threshold.TargetCount(trigger).ToString(CultureInfo.InvariantCulture),
                Tooltip = () => Flatten(CmrCompat.Threshold.ScaledFormula(trigger)),
            };
        }

        /// <summary>The window's own strip (StockpileGUI.DoStockpileSelectors): the mod's "any stockpile" cell first, then every stockpile.</summary>
        private CmrDetailRow StockpileRow()
        {
            var zones = new List<Zone_Stockpile> { null };
            zones.AddRange(CmrCompat.Threshold.Stockpiles(trigger));
            var choices = new List<CmrPickerChoice>(zones.Count);
            foreach (Zone_Stockpile stockpile in zones)
            {
                Zone_Stockpile zone = stockpile;
                choices.Add(new CmrPickerChoice(
                    zone != null ? zone.label : ModText("ColonyManagerRedux.AnyStockpile"),
                    () => CmrCompat.Threshold.SetStockpile(trigger, zone)));
            }
            return CmrThresholdRows.ChoiceRow(null, "RimWorldAccess.Cmr.Threshold.StockpileRow".Translate(),
                null, choices, () => zones.IndexOf(CmrCompat.Threshold.Stockpile(trigger)));
        }

        // Shared row behavior.

        /// <summary>The state-change echo: the row's identity was spoken on focus, so only its new value re-announces.</summary>
        private void AnnounceLeadingRowChange(int index)
        {
            TolkHelper.SpeakData(AnnouncementComposer.ComposeStateChange(
                DescribeSubclassLeadingRow(index), TranslatedShellVocabulary.Instance));
        }

        // Escape: this window's close key (see the class remarks).

        /// <summary>
        /// Unconditional, a superset of the base's typeahead-only ownership: both of vanilla's
        /// independent cancel passes must stay blocked so the close below is the only one, whichever
        /// order the window pass and the dispatcher run in.
        /// </summary>
        public override bool OwnsCancel
        {
            get { return true; }
        }

        protected override void OnFilterTreeClose()
        {
            // Blocks vanilla's cancel handling for the REST of this frame: once the window below is
            // topmost, Notify_PressedCancel would close the manager window with the same press.
            ShellFrameStamps.MarkCancelConsumed();
            // The window's own close statement (Window_TriggerThresholdDetails.cs:171).
            Find.WindowStack.TryRemove(window);
        }

        // Lifecycle.

        /// <summary>
        /// A fresh scope per window, so the tree is built once. The filter pair cannot change shape
        /// while this window has the keyboard: only the job's "allow any item" toggle replaces the
        /// parent filter, and that lives on the manager screen underneath.
        /// </summary>
        public override void OnPush()
        {
            base.OnPush();
            SetTreeRoot(BuildCategoryTreeRoot());
            RefreshModel();
            Model.CurrentRegion?.MoveFirst();
        }

        public override void OnFocus()
        {
            base.OnFocus();
            AnnounceCurrentItem();
        }

        /// <summary>The category/thing-def tree under a synthetic, non-navigable root -- the leading rows are rows, not tree nodes (see <see cref="FilterTreeScopeBase"/>'s header).</summary>
        private InspectionTreeItem BuildCategoryTreeRoot()
        {
            var root = new InspectionTreeItem
            {
                Label = "Root",
                IndentLevel = -1,
                IsExpanded = true,
                IsExpandable = false,
            };
            ThingFilterSessionCore.FilterContext ctx = ContextForBuild(TreeRegionIndex);
            if (ctx.DisplayRoot != null)
            {
                ThingFilterSessionCore.AddCategoryChildren(ctx, ctx.DisplayRoot, root, 0, isRoot: true);
            }
            return root;
        }

        /// <summary>Vanilla's own root resolution for the panel this window draws (decompiled Verse/ThingFilterUI.cs:48-53).</summary>
        private static TreeNode_ThingCategory RootNode(ThingFilter parentFilter, ThingFilter currentFilter)
        {
            if (parentFilter != null)
            {
                return parentFilter.DisplayRootCategory;
            }
            return currentFilter != null ? currentFilter.RootNode : null;
        }

        // Text shaping through the mod's own Keyed data, so every language rides the mod's
        // translation rather than a copy of ours.

    }

    /// <summary>
    /// Keeps the threshold details window's own Return handler away from an Enter this scope owns.
    /// The window closes itself on any Return KeyDown its <c>DoWindowContents</c> body sees
    /// (Window_TriggerThresholdDetails.cs:168-172), bypassing <c>Window.OnAcceptKeyPressed</c> and
    /// so out of <see cref="WindowKeyRouter"/>'s reach; that body can run BEFORE the dispatcher pass
    /// and shares <see cref="Event.current"/> with it.
    ///
    /// The mask fires in every state, because Escape closes this window and so the window's own
    /// Return poll is always wrong while the scope is attached. Masking rather than <c>Use()</c>ing
    /// leaves a pristine KeyDown for the dispatcher to claim exactly once.
    ///
    /// The gate is ATTACHMENT, deliberately not <see cref="FocusStack.Top"/>: the value rows open
    /// their pickers as windowless float menus, which put an overlay scope above this one, and a
    /// top-only gate would lift the mask for exactly the Enter that picks an operator. Attachment is
    /// also immune to the two pass orderings, and this window type has one registered factory, so
    /// "has an attached scope" is precisely "this scope is driving it".
    ///
    /// MANUAL PATCH: the window type is mod-internal and reflection-resolved, so there is no
    /// <c>Type</c> for an attribute-based <c>[HarmonyPatch]</c>;
    /// <see cref="RimWorldAccess.CmrModule"/> calls <see cref="Install"/> once, behind the same
    /// Ready gate as the scope registration.
    /// </summary>
    internal static class CmrThresholdWindowAcceptGuardPatch
    {
        /// <summary>No-op with a logged reason when <c>DoWindowContents</c> cannot be resolved: silently reopening the Return leak would be worse than saying why.</summary>
        public static void Install(Harmony harmony, Type windowType)
        {
            if (harmony == null || windowType == null)
            {
                return;
            }
            try
            {
                MethodInfo target = AccessTools.DeclaredMethod(windowType, "DoWindowContents");
                if (target == null)
                {
                    ModLogger.Error("Colony Manager Redux compat: could not resolve "
                        + windowType.FullName
                        + ".DoWindowContents; declining the threshold window's Return guard.");
                    return;
                }
                harmony.Patch(target,
                    prefix: new HarmonyMethod(typeof(CmrThresholdWindowAcceptGuardPatch), nameof(Prefix)),
                    postfix: new HarmonyMethod(typeof(CmrThresholdWindowAcceptGuardPatch), nameof(Postfix)));
            }
            catch (Exception ex)
            {
                ModLogger.LimitedError("CMR threshold window Return guard", ex);
            }
        }

        public static void Prefix(object __instance)
        {
            try
            {
                var window = __instance as Window;
                TextFieldRawPollGuard.MaskAcceptPoll(
                    window != null && ScopeForWindow.HasAttachedScope(window));
            }
            catch (Exception ex)
            {
                ModLogger.LimitedError("CMR threshold window Return guard", ex);
            }
        }

        public static void Postfix()
        {
            try
            {
                TextFieldRawPollGuard.RestoreAcceptPoll();
            }
            catch (Exception ex)
            {
                ModLogger.LimitedError("CMR threshold window Return guard", ex);
            }
        }
    }
}
