using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// Semi Random Research's research tab (<c>MainTabWindow_NextResearch</c>), shaped like the
    /// vanilla research menu and detail pair but laid out as the window is: an overview (the era
    /// progress bar, faction and world tech levels), the left column's project cards as a tree,
    /// the right column's details for the selected card as a second tree, and the footer buttons.
    /// The cursor on a card is the window's own selection, so the details column and the footer's
    /// Start button follow it exactly as they follow a click.
    ///
    /// Rows are read from the window's cached lists and text builders. The left column also has a
    /// history and a snoozed view; the projects tree shows whichever one the window draws.
    /// </summary>
    internal sealed partial class SrrResearchScope : TreeRegionScope
    {
        private const int OverviewRegion = 0;
        private const int ProjectsRegion = 1;
        private const int DetailsRegion = 2;

        private readonly Window window;
        private readonly TreePanel detailsPanel;
        private readonly List<OverviewRow> overview = new List<OverviewRow>();
        private readonly List<string> actionKeys = new List<string>();
        private List<ScreenAction> actions = new List<ScreenAction>();

        // Screen rects SrrDrawPatch recorded during the window's latest pass, keyed by row.
        internal readonly Dictionary<object, Rect> LeftRects = new Dictionary<object, Rect>();
        internal readonly Dictionary<object, Rect> RightRects = new Dictionary<object, Rect>();
        internal readonly Dictionary<object, Rect> OverviewRects = new Dictionary<object, Rect>();
        internal readonly Dictionary<string, Rect> FooterRects = new Dictionary<string, Rect>();
        internal Rect RightColumnRect;
        internal Rect BackButtonRect;

        /// <summary>The left- or right-column row the next pass scrolls into view, consumed once applied.</summary>
        internal object LeftFollow;
        internal object RightFollow;

        private sealed class OverviewRow
        {
            public object Key;
            public string Label;
            public string Value;
            public string Extras;
        }

        private const string SnoozeActionId = "semiRandomResearch.snooze"; // l10n-exempt: action id

        public SrrResearchScope(Window window)
        {
            this.window = window;
            detailsPanel = CreatePanel();
            Claim(SharedMenuGrammar.Info, e => PerformInfoCard());
            Claim(SharedMenuGrammar.Cancel, e => PerformDetailsBack(), when: DetailsBackLive);
            Claim(SnoozeActionId, e => PerformSnooze(), when: SnoozeOffered);
        }

        public override string Name => "semiRandomResearch";

        protected internal override Window OwnedWindow => window;

        protected override bool EnableTypeahead => true;

        protected override int TreeRegionIndex => ProjectsRegion;

        protected override string TreeRegionLabel => "RimWorldAccess.Compat.SemiRandomResearch.ProjectsRegion".Translate();

        /// <summary>The window draws no text buttons of its own; its footer is declared below.</summary>
        protected override bool CaptureWindowButtons => false;

        /// <summary>Escape in the details column steps back to the list before the tab may close.</summary>
        public override bool OwnsCancel => base.OwnsCancel || DetailsBackLive();

        protected override string ComposeOpenAnnouncement()
        {
            return CompatText.ModText("CM_Semi_Random_Research_SettingsCategory");
        }

        public override void OnPush()
        {
            RefreshModel();
            if (ForeignResearchTab.OpeningFor != null)
            {
                // The link's selector lands and announces once the mod has selected its project.
                SuppressNextEntryAnnouncement();
            }
            else
            {
                LandOnFirstCard();
            }
            base.OnPush();
        }

        /// <summary>
        /// Opens at the top of the list. The window's own starting selection is the first offer in
        /// its internal order, not the drawn one, so the cursor selects the top card instead.
        /// </summary>
        private void LandOnFirstCard()
        {
            Model.MoveToRegion(ProjectsRegion);
            TreePanel projects = PanelFor(ProjectsRegion);
            if (projects.Tree.Count == 0)
            {
                return;
            }
            projects.Tree.SetSelectedIndex(0);
            SyncRegionFromCurrentTree();
            OnCursorSettled(ProjectsRegion, PrefixRowCountFor(ProjectsRegion));
        }

        /// <summary>
        /// Lands on the selected card. A project picked from outside the tab (a letter's link)
        /// is often not offered at all, so the cursor then opens on its details instead.
        /// </summary>
        private void LandOnSelection()
        {
            ResearchProjectDef selected = SrrCompat.Selected(window);
            InspectionTreeItem card = selected != null ? FindCard(PanelFor(ProjectsRegion).Tree.Root, selected) : null;
            if (card == null && selected != null)
            {
                Model.MoveToRegion(DetailsRegion);
                Model.CurrentRegion?.MoveTo(PrefixRowCountFor(DetailsRegion));
                return;
            }
            Model.MoveToRegion(ProjectsRegion);
            if (card != null && TryRevealAndSelect(card))
            {
                RefreshModel();
                SyncRegionFromCurrentTree();
            }
        }

        /// <summary>A link selects its project after the tab has opened, so the cursor follows it there.</summary>
        internal void FollowExternalSelection()
        {
            RefreshModel();
            LandOnSelection();
            AnnounceCurrentItem();
        }

        // ------------------------------------------------------------------
        // Regions.
        // ------------------------------------------------------------------

        protected override int ContentRegionCount => 3;

        protected override string ContentRegionName(int region)
        {
            switch (region)
            {
                case OverviewRegion: return "RimWorldAccess.Compat.SemiRandomResearch.OverviewRegion".Translate();
                case DetailsRegion: return "RimWorldAccess.Compat.SemiRandomResearch.DetailsRegion".Translate();
                default: return TreeRegionLabel;
            }
        }

        protected override TreePanel PanelFor(int region)
        {
            if (region == DetailsRegion)
            {
                return detailsPanel;
            }
            return base.PanelFor(region);
        }

        protected override int ContentItemCount(int region)
        {
            if (region == OverviewRegion)
            {
                return overview.Count;
            }
            return base.ContentItemCount(region);
        }

        protected override void RefreshContent()
        {
            base.RefreshContent();
            RebuildOverview();
            RebuildProjectsTree();
            RebuildDetailsTree();
            RebuildActions();
        }

        protected override ElementDescription DescribeContentItem(int region, int index)
        {
            if (region != OverviewRegion)
            {
                return base.DescribeContentItem(region, index);
            }
            var d = new ElementDescription();
            if (index < 0 || index >= overview.Count)
            {
                return d;
            }
            OverviewRow row = overview[index];
            d.Label = row.Label;
            d.Value = row.Value;
            d.Extras = row.Extras;
            d.ReadOnly = true;
            return d;
        }

        protected override void ActivateContentItem(int region, int index)
        {
            if (region == OverviewRegion)
            {
                SoundDefOf.ClickReject.PlayOneShotOnCamera();
                return;
            }
            base.ActivateContentItem(region, index);
        }

        protected override void OnCursorSettled(int region, int index)
        {
            if (region == ProjectsRegion)
            {
                SrrNode node = CurrentTreeItem()?.Data as SrrNode;
                if (node == null)
                {
                    return;
                }
                LeftFollow = node.RectKey;
                if (node.Kind == SrrNodeKind.ActiveCard || node.Kind == SrrNodeKind.OfferCard)
                {
                    SrrCompat.SelectCard(window, node.Project);
                }
                else if (node.Kind == SrrNodeKind.HistoryCard)
                {
                    SrrCompat.SelectHistoryCard(window, node.Project);
                }
            }
            else if (region == DetailsRegion)
            {
                // The title and the "Back to" row sit at the column's top.
                InspectionTreeItem item = CurrentTreeItem();
                RightFollow = item == null || (item.Data is SrrNode node && node.Kind == SrrNodeKind.Note)
                    ? BackRowKey
                    : (object)item.LinkedDef;
            }
        }

        // ------------------------------------------------------------------
        // Overview: the era progress bar and the faction and world tech levels.
        // ------------------------------------------------------------------

        private void RebuildOverview()
        {
            overview.Clear();
            if (SrrCompat.ColorAndGroupByTechLevel())
            {
                foreach (TechLevel level in SrrCompat.ProgressTechLevels())
                {
                    if (!SrrCompat.TechLevelCounts(window, level, out int completed, out int total) || total == 0)
                    {
                        continue;
                    }
                    overview.Add(new OverviewRow
                    {
                        Key = level,
                        Label = level.ToStringHuman().CapitalizeFirst(),
                        Value = SrrCompat.AdvanceCaption(window, level),
                        Extras = TooltipBody(SrrCompat.EraTooltip(window, level)),
                    });
                }
            }
            else
            {
                SrrCompat.SumAllTechLevels(window, out int completed, out int total);
                overview.Add(new OverviewRow
                {
                    Key = UnifiedProgressKey,
                    Label = CompatText.ModArgs("CM_Semi_Random_Research_ProgressTotal", completed, total),
                    Extras = CompatText.Flatten(SrrCompat.UnifiedTooltip(window)),
                });
            }
            overview.Add(new OverviewRow
            {
                Key = FactionKey,
                Label = CompatText.ModText("CM_Semi_Random_Research_FactionPrefix") + Faction.OfPlayer.def.techLevel.ToStringHuman().CapitalizeFirst(),
            });
            overview.Add(new OverviewRow
            {
                Key = WorldKey,
                Label = CompatText.ModText("CM_Semi_Random_Research_WorldPrefix") + SrrCompat.WorldTech(window).ToStringHuman().CapitalizeFirst(),
            });
        }

        /// <summary>The era tooltip minus its first line, which repeats the era's name.</summary>
        private static string TooltipBody(string tip)
        {
            if (string.IsNullOrEmpty(tip))
            {
                return null;
            }
            int split = tip.IndexOf('\n');
            return CompatText.Flatten(split < 0 ? tip : tip.Substring(split + 1));
        }

        internal const string UnifiedProgressKey = "era:all"; // l10n-exempt: rect key
        internal const string FactionKey = "faction"; // l10n-exempt: rect key
        internal const string WorldKey = "world"; // l10n-exempt: rect key
        internal const string GraphKey = "graph"; // l10n-exempt: rect key
        internal const string BackRowKey = "back"; // l10n-exempt: rect key

        // ------------------------------------------------------------------
        // Footer.
        // ------------------------------------------------------------------

        protected override IReadOnlyList<ScreenAction> DeclaredActions => actions;

        private void RebuildActions()
        {
            var list = new List<ScreenAction>();
            actionKeys.Clear();
            if (SrrCompat.ShowingHistory(window))
            {
                Add(list, "back", new ScreenAction(CompatText.ModText("CM_Semi_Random_Research_HistoryBack"),
                    () => { PlayClick(); SrrCompat.CloseHistory(window); AfterListChange("tree"); },
                    tooltip: CompatText.ModText("CM_Semi_Random_Research_HistoryBackTip")));
            }
            else
            {
                bool node = SrrCompat.TreeButtonIsNodeResearch();
                Add(list, "tree", new ScreenAction(
                    CompatText.ModText(node ? "CM_Semi_Random_Research_Tree_NodeResearch" : "CM_Semi_Random_Research_TreeButton"),
                    () => { PlayClick(); SrrCompat.SwitchToPreferredTree(window); },
                    tooltip: CompatText.ModText(node ? "CM_Semi_Random_Research_TreeButtonTip_Node" : "CM_Semi_Random_Research_TreeButtonTip")));
                if (SrrCompat.RerollShown())
                {
                    bool canReroll = SrrCompat.CanReroll(window);
                    Add(list, "reroll", new ScreenAction(
                        CompatText.ModText(canReroll ? "CM_Semi_Random_Research_Reroll_Label" : "CM_Semi_Random_Research_NoRerolls"),
                        PerformReroll, disabled: !canReroll));
                }
                Add(list, "start", StartButton());
                if (SnoozeOffered())
                {
                    ResearchProjectDef offer = SrrCompat.Selected(window);
                    Add(list, "snooze", new ScreenAction(CompatText.ModText("CM_Semi_Random_Research_SnoozeButton"),
                        PerformSnooze, actionId: SnoozeActionId, disabled: offer == null || !Snoozable(offer)));
                }
            }
            Add(list, "auto", new ScreenAction(CompatText.ModText("CM_Semi_Random_Research_AutoToggleLabel"),
                () => ToggleSetting(autoPick: true),
                check: SrrCompat.AutoPick() ? CheckState.Checked : CheckState.Unchecked,
                tooltip: CompatText.Flatten(CompatText.ModText("CM_Semi_Random_Research_AutoToggleTip"))));
            Add(list, "autoOpen", new ScreenAction(CompatText.ModText("CM_Semi_Random_Research_AutoOpenToggleLabel"),
                () => ToggleSetting(autoPick: false),
                check: SrrCompat.AutoOpen() ? CheckState.Checked : CheckState.Unchecked,
                tooltip: CompatText.Flatten(CompatText.ModText("CM_Semi_Random_Research_Setting_AutoOpen_Description"))));
            AddPackedMod(list, "ferny.pacingmanager", "CM_Semi_Random_Research_PacingSettingsTip"); // l10n-exempt: package id
            AddPackedMod(list, "cruesoe.research.total", "CM_Semi_Random_Research_TotalSettingsTip"); // l10n-exempt: package id
            AddPackedMod(list, "cruesoe.research.inflation", "CM_Semi_Random_Research_InflationSettingsTip"); // l10n-exempt: package id
            ResearchProjectDef selected = SrrCompat.Selected(window);
            if (Prefs.DevMode && selected != null && !selected.IsFinished)
            {
                Add(list, "CM_Semi_Random_Research_FinishNowTip", new ScreenAction(
                    CompatText.ModText("CM_Semi_Random_Research_FinishNowTip"), PerformDevFinish));
            }
            Add(list, "history", HistoryButton());
            if (!SrrCompat.SettingsInTitle(window))
            {
                Add(list, "CM_Semi_Random_Research_SettingsTip", new ScreenAction(
                    CompatText.ModText("CM_Semi_Random_Research_SettingsTip"),
                    () => { PlayClick(); OpenModSettings(SrrCompat.ModInstance()); }));
            }
            actions = list;
        }

        /// <summary>Stands in for the mod's right-click on an offered card, which snoozes the selected project.</summary>
        private bool SnoozeOffered()
        {
            return SrrCompat.SnoozingEnabled() && !SrrCompat.ShowingHistory(window);
        }

        private void PerformSnooze()
        {
            ResearchProjectDef offer = SrrCompat.Selected(window);
            if (offer == null || !Snoozable(offer))
            {
                SoundDefOf.ClickReject.PlayOneShotOnCamera();
                return;
            }
            PlayClick();
            int windows = Find.WindowStack.Count;
            SrrCompat.SnoozeOffer(window, offer);
            RefreshModel();
            // A confirmation, when the mod asks for one, re-announces this screen as it closes.
            if (Find.WindowStack.Count == windows && Model.RegionIndex == ProjectsRegion)
            {
                AnnounceCurrentItem();
            }
        }

        private void Add(List<ScreenAction> list, string key, ScreenAction action)
        {
            list.Add(action);
            actionKeys.Add(key);
        }

        private void AddPackedMod(List<ScreenAction> list, string packageId, string tipKey)
        {
            if (!SrrCompat.PackedModInstalled(packageId))
            {
                return;
            }
            Add(list, tipKey, new ScreenAction(CompatText.ModText(tipKey), delegate
            {
                PlayClick();
                OpenModSettings(SrrCompat.FindModByPackageId(packageId));
            }));
        }

        private static void OpenModSettings(Mod mod)
        {
            if (mod != null)
            {
                Find.WindowStack.Add(new Dialog_ModSettings(mod));
            }
        }

        /// <summary>The footer's Start button in whichever of its five states the window computed for the selection.</summary>
        private ScreenAction StartButton()
        {
            ResearchProjectDef selected = SrrCompat.Selected(window);
            switch (SrrCompat.FooterMode(window))
            {
                case SrrCompat.StartMode.CanStart:
                    return new ScreenAction(CompatText.ModText("CM_Semi_Random_Research_StartResearch"), PerformStart);
                case SrrCompat.StartMode.Finished:
                    return new ScreenAction(CompatText.ModText("CM_Semi_Random_Research_Finished"), null, disabled: true);
                case SrrCompat.StartMode.InProgress:
                    return SrrCompat.IsPaused(window, selected)
                        ? new ScreenAction(CompatText.ModText("CM_Semi_Random_Research_ResumeResearch"), PerformStart,
                            tooltip: CompatText.ModText("CM_Semi_Random_Research_ResumeResearchTip"))
                        : new ScreenAction(CompatText.ModText("CM_Semi_Random_Research_PauseResearch"), PerformStart,
                            tooltip: CompatText.ModText("CM_Semi_Random_Research_PauseResearchTip"));
                case SrrCompat.StartMode.Locked:
                    return new ScreenAction(CompatText.ModText("CM_Semi_Random_Research_Locked"), null, disabled: true);
                default:
                    return new ScreenAction(CompatText.ModText("CM_Semi_Random_Research_StartResearch"), null, disabled: true);
            }
        }

        /// <summary>The history icon cycles current offers, recently completed and (when snoozing is on) snoozed.</summary>
        private ScreenAction HistoryButton()
        {
            bool history = SrrCompat.ShowingHistory(window);
            bool snoozed = SrrCompat.ShowingSnoozed(window);
            bool snoozing = SrrCompat.SnoozingEnabled();
            string label;
            string tip;
            if (!history)
            {
                label = "CM_Semi_Random_Research_HistoryHeader";
                tip = snoozing ? "CM_Semi_Random_Research_HistoryCycleTip" : "CM_Semi_Random_Research_HistoryTip";
            }
            else if (snoozing && !snoozed)
            {
                label = "CM_Semi_Random_Research_SnoozedHeader";
                tip = "CM_Semi_Random_Research_HistoryToSnoozedTip";
            }
            else
            {
                label = "CM_Semi_Random_Research_HistoryBack";
                tip = snoozed ? "CM_Semi_Random_Research_SnoozedBackTip" : "CM_Semi_Random_Research_HistoryBackTip";
            }
            return new ScreenAction(CompatText.ModText(label), PerformHistoryCycle, tooltip: CompatText.ModText(tip));
        }

        // ------------------------------------------------------------------
        // Focus ring.
        // ------------------------------------------------------------------

        internal void BeginPass()
        {
            LeftRects.Clear();
            RightRects.Clear();
            OverviewRects.Clear();
            FooterRects.Clear();
            RightColumnRect = default(Rect);
            BackButtonRect = default(Rect);
        }

        protected internal override Rect FocusedContentRect()
        {
            ListModel region = Model.CurrentRegion;
            if (region == null || region.IsEmpty)
            {
                return default(Rect);
            }
            if (HasActionsRegion() && Model.RegionIndex == ActionsRegionIndex())
            {
                if (region.Index >= actionKeys.Count)
                {
                    return default(Rect);
                }
                // Snooze has no footer button; it acts on the selected card.
                string key = actionKeys[region.Index];
                ResearchProjectDef selected = SrrCompat.Selected(window);
                Rect target = default(Rect);
                bool found = key == "snooze" // l10n-exempt: rect key
                    ? selected != null && LeftRects.TryGetValue(selected, out target)
                    : FooterRects.TryGetValue(key, out target);
                return found ? target : default(Rect);
            }
            switch (Model.RegionIndex)
            {
                case OverviewRegion:
                    return region.Index < overview.Count && OverviewRects.TryGetValue(overview[region.Index].Key, out Rect row)
                        ? row
                        : default(Rect);
                case ProjectsRegion:
                    return LeftRectOf(CurrentTreeItem());
                case DetailsRegion:
                    if (region.Index < PrefixRowCountFor(DetailsRegion))
                    {
                        return BackButtonRect;
                    }
                    InspectionTreeItem item = CurrentTreeItem();
                    if (item?.Data is SrrNode action && action.Kind != SrrNodeKind.Note)
                    {
                        // The Start row is the footer button; Stop acts on the card itself.
                        Rect target;
                        bool found = action.Kind == SrrNodeKind.StartAction
                            ? FooterRects.TryGetValue("start", out target) // l10n-exempt: rect key
                            : LeftRects.TryGetValue(action.Project, out target);
                        return found ? target : RightColumnRect;
                    }
                    if (item?.LinkedDef != null && RightRects.TryGetValue(item.LinkedDef, out Rect detail))
                    {
                        return detail;
                    }
                    Rect section = default(Rect);
                    foreach (InspectionTreeItem child in item?.Children ?? new List<InspectionTreeItem>())
                    {
                        if (child.LinkedDef != null && RightRects.TryGetValue(child.LinkedDef, out Rect r) && r.width > 0f)
                        {
                            section = section.width > 0f ? GuiSpace.Union(section, r) : r;
                        }
                    }
                    return section.width > 0f ? section : RightColumnRect;
                default:
                    return default(Rect);
            }
        }

        private Rect LeftRectOf(InspectionTreeItem item)
        {
            return item?.Data is SrrNode node && node.RectKey != null && LeftRects.TryGetValue(node.RectKey, out Rect own)
                ? own
                : default(Rect);
        }

        private static void PlayClick()
        {
            SoundDefOf.Click.PlayOneShotOnCamera();
        }
    }
}
