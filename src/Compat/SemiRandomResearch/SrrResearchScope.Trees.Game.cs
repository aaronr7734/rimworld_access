using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace RimWorldAccess.Shell
{
    internal sealed partial class SrrResearchScope
    {
        private string projectsSignature;
        private string projectsMode;
        private string detailsSignature;
        private ResearchProjectDef detailsProject;

        internal static string TimingKey(int index)
        {
            return "timing:" + index; // l10n-exempt: rect key
        }

        // ------------------------------------------------------------------
        // Projects tree: the left column, in whichever of its three views the window draws.
        // ------------------------------------------------------------------

        private void RebuildProjectsTree()
        {
            var signature = new StringBuilder();
            string mode;
            InspectionTreeItem root = BuildProjectsRoot(signature, out mode);
            string sig = signature.ToString();
            if (sig == projectsSignature)
            {
                return;
            }
            bool fresh = projectsSignature == null || mode != projectsMode;
            projectsSignature = sig;
            projectsMode = mode;
            ApplyRoot(PanelFor(ProjectsRegion), ProjectsRegion, root, fresh);
        }

        // The heading each offer sits under in the window (its era, or Anomaly/Gravship/category), spoken on the card.
        private readonly Dictionary<ResearchProjectDef, string> offerGroups = new Dictionary<ResearchProjectDef, string>();

        /// <summary>
        /// One flat list: the window's headings only frame a handful of cards, so each card carries its
        /// heading instead ("Currently researching: X", an offer's era).
        /// </summary>
        private InspectionTreeItem BuildProjectsRoot(StringBuilder sig, out string mode)
        {
            var root = new InspectionTreeItem { IndentLevel = -1, IsExpanded = true, IsExpandable = false };
            if (SrrCompat.ShowingHistory(window) && SrrCompat.ShowingSnoozed(window))
            {
                mode = "snoozed"; // l10n-exempt: mode token
                List<ResearchProjectDef> list = SrrCompat.Snoozed();
                if (list.Count == 0)
                {
                    AddNote(root, CompatText.ModText("CM_Semi_Random_Research_SnoozedEmpty"));
                }
                foreach (ResearchProjectDef p in list)
                {
                    AddLeaf(root, new SrrNode(SrrNodeKind.SnoozedCard, p), sig);
                }
                foreach (ResearchProjectDef p in SrrCompat.BlockedBySnooze())
                {
                    AddLeaf(root, new SrrNode(SrrNodeKind.BlockedCard, p), sig);
                }
            }
            else if (SrrCompat.ShowingHistory(window))
            {
                mode = "history"; // l10n-exempt: mode token
                List<Pair<ResearchProjectDef, int>> entries = SrrCompat.CompletedHistory(window);
                if (entries.Count == 0)
                {
                    AddNote(root, CompatText.ModText("CM_Semi_Random_Research_HistoryEmpty"));
                }
                foreach (Pair<ResearchProjectDef, int> entry in entries)
                {
                    AddLeaf(root, new SrrNode(SrrNodeKind.HistoryCard, entry.First, entry.Second), sig);
                }
            }
            else
            {
                mode = "offers"; // l10n-exempt: mode token
                SrrCompat.RebuildLeftColumnLists(window);
                BuildOffers(root, sig);
            }
            sig.Insert(0, mode);
            return root;
        }

        private void BuildOffers(InspectionTreeItem root, StringBuilder sig)
        {
            foreach (ResearchProjectDef p in SrrCompat.ActiveProjects(window))
            {
                AddLeaf(root, new SrrNode(SrrNodeKind.ActiveCard, p), sig);
                if (SrrCompat.CategoryKey(p) != "Standard") // l10n-exempt: the mod's category key
                {
                    continue;
                }
                List<SrrCompat.Timing> timings = SrrCompat.Timings(window);
                for (int i = 0; i < timings.Count; i++)
                {
                    AddLeaf(root, new SrrNode(SrrNodeKind.Timing, index: i, rectKey: TimingKey(i)), sig, timings[i].Label);
                }
                if (SrrCompat.ShowGraph())
                {
                    AddLeaf(root, new SrrNode(SrrNodeKind.Graph, rectKey: GraphKey), sig,
                        "RimWorldAccess.Compat.SemiRandomResearch.RateGraph".Translate());
                }
            }

            offerGroups.Clear();
            bool grouped = SrrCompat.ColorAndGroupByTechLevel();
            foreach (Pair<TechLevel, List<ResearchProjectDef>> group in SrrCompat.StandardGroups(window))
            {
                AddOffers(root, group.Second, grouped ? group.First.ToStringHuman().CapitalizeFirst() : null, sig);
            }
            AddOffers(root, SrrCompat.AnomalyBasic(window), CompatText.ModText("CM_Semi_Random_Research_AvailableDark"), sig);
            AddOffers(root, SrrCompat.AnomalyAdvanced(window), CompatText.ModText("CM_Semi_Random_Research_AvailableAdvancedDark"), sig);
            AddOffers(root, SrrCompat.Gravship(window), CompatText.ModText("CM_Semi_Random_Research_AvailableGravtech"), sig);
            foreach (Pair<KnowledgeCategoryDef, List<ResearchProjectDef>> group in SrrCompat.OtherGroups(window))
            {
                AddOffers(root, group.Second, group.First?.LabelCap.ToString(), sig);
            }
        }

        private void AddOffers(InspectionTreeItem parent, List<ResearchProjectDef> projects, string heading, StringBuilder sig)
        {
            if (projects == null)
            {
                return;
            }
            foreach (ResearchProjectDef p in projects)
            {
                if (p != null)
                {
                    AddLeaf(parent, new SrrNode(SrrNodeKind.OfferCard, p), sig);
                    if (!string.IsNullOrEmpty(heading))
                    {
                        offerGroups[p] = heading;
                    }
                }
            }
        }

        private static void AddNote(InspectionTreeItem parent, string text)
        {
            parent.Children.Add(new InspectionTreeItem
            {
                Type = InspectionTreeItem.ItemType.DetailText,
                Label = text,
                Data = new SrrNode(SrrNodeKind.Note),
                IndentLevel = parent.IndentLevel + 1,
                Parent = parent,
            });
        }

        private static void AddLeaf(InspectionTreeItem parent, SrrNode node, StringBuilder sig, string label = null)
        {
            parent.Children.Add(new InspectionTreeItem
            {
                Type = InspectionTreeItem.ItemType.Item,
                Label = label ?? SrrCompat.Label(node.Project),
                Data = node,
                LinkedDef = node.Project,
                IndentLevel = parent.IndentLevel + 1,
                Parent = parent,
            });
            sig.Append('|').Append(node.Kind).Append(':').Append(node.Project?.defName).Append(':').Append(node.Index);
        }

        private static InspectionTreeItem FindCard(InspectionTreeItem item, ResearchProjectDef project)
        {
            if (item == null)
            {
                return null;
            }
            if (item.Data is SrrNode node && node.IsCard && node.Project == project)
            {
                return item;
            }
            foreach (InspectionTreeItem child in item.Children)
            {
                InspectionTreeItem found = FindCard(child, project);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        /// <summary>
        /// Swaps a panel's root. A rebuild of the same view keeps the cursor on its logical row
        /// (the window re-sorts and re-groups cards as research advances); a new view starts at
        /// its top.
        /// </summary>
        private void ApplyRoot(TreePanel panel, int region, InspectionTreeItem root, bool fresh)
        {
            ListModel list = region < Model.RegionCount ? Model.Region(region) : null;
            if (fresh || list == null)
            {
                SetTreeRoot(panel, root);
                list?.MoveTo(0);
                return;
            }
            int restored = SetTreeRootPreservingState(panel, root, list.Index);
            if (restored >= 0)
            {
                list.SetCount(ContentItemCount(region));
                list.MoveTo(restored);
            }
        }

        // ------------------------------------------------------------------
        // Details tree: the right column for the selected card.
        // ------------------------------------------------------------------

        protected override int PrefixRowCountFor(int region)
        {
            if (region == DetailsRegion)
            {
                return SrrCompat.RelatedHistoryCount(window) > 0 ? 1 : 0;
            }
            return base.PrefixRowCountFor(region);
        }

        protected override ElementDescription DescribePrefixRow(int region, int index)
        {
            if (region != DetailsRegion)
            {
                return base.DescribePrefixRow(region, index);
            }
            ResearchProjectDef back = SrrCompat.RelatedHistoryTop(window);
            return new ElementDescription
            {
                Role = ElementRole.Button,
                Label = back != null ? CompatText.ModArgs("CM_Semi_Random_Research_BackToResearch", SrrCompat.Label(back)) : "",
            };
        }

        protected override void ActivatePrefixRow(int region, int index)
        {
            if (region == DetailsRegion)
            {
                PerformDetailsBack();
                return;
            }
            base.ActivatePrefixRow(region, index);
        }

        private void RebuildDetailsTree()
        {
            ResearchProjectDef project = SrrCompat.Selected(window);
            InspectionTreeItem root = BuildDetailsRoot(project);
            string sig = DetailsSignature(project, root);
            if (sig == detailsSignature)
            {
                return;
            }
            detailsSignature = sig;
            bool fresh = project != detailsProject;
            detailsProject = project;
            ApplyRoot(detailsPanel, DetailsRegion, root, fresh);
        }

        /// <summary>Every row's text plus the action states, so a row that changes in place rebuilds the tree.</summary>
        private string DetailsSignature(ResearchProjectDef project, InspectionTreeItem root)
        {
            if (project == null)
            {
                return "";
            }
            var sig = new StringBuilder(project.defName);
            sig.Append('|').Append(SrrCompat.RelatedHistoryCount(window))
                .Append('|').Append(SrrCompat.FooterMode(window))
                .Append('|').Append(SrrCompat.IsPaused(window, project));
            AppendRowText(root, sig);
            return sig.ToString();
        }

        private static void AppendRowText(InspectionTreeItem item, StringBuilder sig)
        {
            foreach (InspectionTreeItem child in item.Children)
            {
                sig.Append('|').Append(child.Label).Append('~').Append(child.Description);
                if (child.Data is SrrNode node)
                {
                    sig.Append('~').Append(node.Kind);
                }
                AppendRowText(child, sig);
            }
        }

        private bool Snoozable(ResearchProjectDef project)
        {
            return SrrCompat.SnoozingEnabled() && !SrrCompat.ShowingHistory(window)
                && SrrCompat.CurrentOffers(window).Contains(project) && !SrrCompat.IsActiveProject(window, project);
        }

        private static void AddAction(InspectionTreeItem root, SrrNode node)
        {
            root.Children.Add(new InspectionTreeItem
            {
                Type = InspectionTreeItem.ItemType.Action,
                Label = "",
                Data = node,
                IndentLevel = 0,
                Parent = root,
            });
        }

        // ------------------------------------------------------------------
        // Describe.
        // ------------------------------------------------------------------

        protected override ElementDescription DescribeTreeNode(InspectionTreeItem item)
        {
            var d = new ElementDescription { Role = ElementRole.TreeItem };
            if (item.Data is DetailNodeType detail)
            {
                string label = item.Label.TrimEnd('.', '!', '?');
                if (detail == DetailNodeType.Category)
                {
                    label += TreeNavigationHelper.FormatExpansionSpaceSuffix(item);
                }
                d.Label = label;
                if (detail != DetailNodeType.Category && !string.IsNullOrEmpty(item.Description))
                {
                    d.Extras = item.Description;
                }
                return d;
            }
            if (!(item.Data is SrrNode node))
            {
                d.Label = item.Label;
                return d;
            }
            switch (node.Kind)
            {
                case SrrNodeKind.Note:
                    d.Label = item.Label;
                    d.ReadOnly = true;
                    break;
                case SrrNodeKind.Timing:
                    DescribeTiming(node.Index, d);
                    break;
                case SrrNodeKind.Graph:
                    d.Label = item.Label;
                    d.Value = GraphText();
                    d.ReadOnly = true;
                    break;
                case SrrNodeKind.StartAction:
                case SrrNodeKind.StopAction:
                    DescribeAction(node, d);
                    break;
                default:
                    DescribeCard(node, d);
                    break;
            }
            return d;
        }

        private void DescribeCard(SrrNode node, ElementDescription d)
        {
            ResearchProjectDef p = node.Project;
            d.Label = node.Kind == SrrNodeKind.ActiveCard
                ? (string)"RimWorldAccess.Compat.SemiRandomResearch.LabeledList".Translate(
                    CompatText.ModText("CM_Semi_Random_Research_CurrentlyResearching"), SrrCompat.Label(p))
                : SrrCompat.Label(p);
            d.Role = ElementRole.Button;
            var parts = new List<string>();
            bool hidden = SrrCompat.HidesCost(p);
            switch (node.Kind)
            {
                case SrrNodeKind.ActiveCard:
                    parts.Add(SrrCompat.NodeTechTag(window, p));
                    if (SrrCompat.IsPaused(window, p))
                    {
                        parts.Add(CompatText.ModText("CM_Semi_Random_Research_PausedTag"));
                    }
                    parts.Add(hidden && p.ProgressApparent > 0f ? SrrCompat.PercentText(window, p) : hidden ? null : SrrCompat.CostText(window, p));
                    parts.Add(SrrCompat.DurationText(window, p));
                    break;
                case SrrNodeKind.OfferCard:
                    parts.Add(offerGroups.TryGetValue(p, out string heading) ? heading : null);
                    parts.Add(SrrCompat.NodeTechTag(window, p));
                    parts.Add(hidden ? null : SrrCompat.CostText(window, p));
                    parts.Add(SrrCompat.DurationText(window, p));
                    d.Extras = CompatText.Flatten(TooltipAfterLabel(SrrCompat.DependentTooltip(window, p)));
                    break;
                case SrrNodeKind.HistoryCard:
                    parts.Add(SrrCompat.CompletedAgo(node.Tick));
                    parts.Add(hidden ? null : p.CostApparent.ToString("N0"));
                    break;
                case SrrNodeKind.SnoozedCard:
                    d.Extras = CompatText.ModText("CM_Semi_Random_Research_UnsnoozeTip");
                    break;
                case SrrNodeKind.BlockedCard:
                    d.ReadOnly = true;
                    d.Extras = BlockedTip(p);
                    break;
            }
            d.Value = CompatText.JoinSentences(parts);
        }

        /// <summary>A card's hover text leads with its own label, then a blank line; the rest is what it adds.</summary>
        private static string TooltipAfterLabel(string tip)
        {
            if (string.IsNullOrEmpty(tip) || tip.IndexOf("\n\n", System.StringComparison.Ordinal) < 0)
            {
                return null;
            }
            // The list's bullet glyphs are layout, not text.
            return CompatText.AfterFirstParagraph(tip).Replace("\n• ", "\n");
        }

        private static string BlockedTip(ResearchProjectDef p)
        {
            return CompatText.ModArgs("CM_Semi_Random_Research_BlockedBySnoozeTip",
                string.Join(", ", SrrCompat.SnoozedPrerequisites(p).Select(SrrCompat.Label)));
        }

        private void DescribeTiming(int index, ElementDescription d)
        {
            List<SrrCompat.Timing> timings = SrrCompat.Timings(window);
            if (index < 0 || index >= timings.Count)
            {
                return;
            }
            d.Label = timings[index].Label;
            d.Value = timings[index].Value;
            d.Extras = CompatText.Flatten(CompatText.AfterFirstParagraph(timings[index].Tip));
            d.ReadOnly = true;
        }

        private string GraphText()
        {
            List<float> samples = SrrCompat.GraphSamples(window);
            if (samples.Count == 0)
            {
                return CompatText.ModText("CM_Semi_Random_Research_CollectingData");
            }
            return "RimWorldAccess.Compat.SemiRandomResearch.GraphSummary".Translate(
                SrrCompat.FormatRate(SrrCompat.GraphAverage(window)),
                SrrCompat.FormatRate(samples.Min()),
                SrrCompat.FormatRate(samples.Max()),
                SrrCompat.FormatRate(samples[samples.Count - 1]));
        }

        private void DescribeAction(SrrNode node, ElementDescription d)
        {
            d.Role = ElementRole.Button;
            if (node.Kind == SrrNodeKind.StopAction)
            {
                d.Label = "StopResearch".Translate();
                return;
            }
            ScreenAction start = StartButton();
            d.Label = start.Label;
            d.Disabled = start.Disabled;
            d.Extras = start.Tooltip;
        }

        // ------------------------------------------------------------------
        // Activate.
        // ------------------------------------------------------------------

        protected override void ActivateTreeNode(InspectionTreeItem item)
        {
            if (item.Data is DetailNodeType detail)
            {
                ActivateDetail(item, detail);
                return;
            }
            if (!(item.Data is SrrNode node))
            {
                return;
            }
            switch (node.Kind)
            {
                case SrrNodeKind.OfferCard:
                case SrrNodeKind.ActiveCard:
                case SrrNodeKind.HistoryCard:
                    RefreshModel();
                    LandCursorAt(DetailsRegion, 0);
                    return;
                case SrrNodeKind.SnoozedCard:
                    PlayClick();
                    SrrCompat.Unsnooze(window, node.Project);
                    RefreshModel();
                    return;
                case SrrNodeKind.BlockedCard:
                    TolkHelper.SpeakData(BlockedTip(node.Project));
                    return;
                case SrrNodeKind.StartAction:
                    PerformStart();
                    return;
                case SrrNodeKind.StopAction:
                    PerformStop(node.Project);
                    return;
                default:
                    SoundDefOf.ClickReject.PlayOneShotOnCamera();
                    return;
            }
        }

        private void ActivateDetail(InspectionTreeItem item, DetailNodeType detail)
        {
            switch (detail)
            {
                case DetailNodeType.Category:
                    AdjustContentItem(DetailsRegion, PrefixRowCountFor(DetailsRegion) + Tree.SelectedIndex, item.IsExpanded ? -1 : 1);
                    return;
                case DetailNodeType.ResearchItem:
                    if (item.LinkedDef is ResearchProjectDef linked)
                    {
                        DrillInto(linked);
                    }
                    return;
                case DetailNodeType.UnlockedItem:
                    // The column's bench, facility, study and unlock links all open the info card.
                    InfoCardState.TryOpenInfoCardForDef(item.LinkedDef);
                    return;
                default:
                    if (!string.IsNullOrEmpty(item.Description))
                    {
                        TolkHelper.SpeakData(item.Description);
                    }
                    return;
            }
        }

        /// <summary>A prerequisite or dependent row: the window's own related-project jump, which "Back to" undoes.</summary>
        private void DrillInto(ResearchProjectDef project)
        {
            PlayClick();
            SrrCompat.SelectRelatedProject(window, project);
            RefreshModel();
            LandCursorAt(DetailsRegion, PrefixRowCountFor(DetailsRegion));
        }

        private bool DetailsBackLive()
        {
            return Model.RegionIndex == DetailsRegion && !TypeaheadHasActiveSearch;
        }

        /// <summary>
        /// Escape in the details column undoes one "Back to" step, then returns to the selected
        /// card, as Escape leaves a project's details in the vanilla research menu.
        /// </summary>
        private void PerformDetailsBack()
        {
            if (SrrCompat.RelatedHistoryCount(window) == 0)
            {
                ReturnToCard();
                return;
            }
            PlayClick();
            SrrCompat.ReturnToPreviousRelated(window);
            RefreshModel();
            LandCursorAt(DetailsRegion, PrefixRowCountFor(DetailsRegion));
        }

        private void ReturnToCard()
        {
            TreePanel projects = PanelFor(ProjectsRegion);
            InspectionTreeItem card = FindCard(projects.Tree.Root, SrrCompat.Selected(window));
            Model.MoveToRegion(ProjectsRegion);
            if (card != null && TryRevealAndSelect(card))
            {
                RefreshModel();
                LandCursorAt(ProjectsRegion, PrefixRowCountFor(ProjectsRegion) + projects.Tree.SelectedIndex);
                return;
            }
            LandCursorAt(ProjectsRegion, Model.CurrentRegion?.Index ?? 0);
        }

        // ------------------------------------------------------------------
        // Footer and card actions.
        // ------------------------------------------------------------------

        /// <summary>The footer's Start button, whichever state the window computed for the selection.</summary>
        private void PerformStart()
        {
            ResearchProjectDef selected = SrrCompat.Selected(window);
            if (selected == null)
            {
                SoundDefOf.ClickReject.PlayOneShotOnCamera();
                return;
            }
            switch (SrrCompat.FooterMode(window))
            {
                case SrrCompat.StartMode.CanStart:
                    SrrCompat.StartSelectedProject(window);
                    RefreshModel();
                    if (SrrCompat.IsActiveProject(window, selected))
                    {
                        TolkHelper.Speak("RimWorldAccess.Research.Action.Started".Loc(selected.LabelCap));
                    }
                    return;
                case SrrCompat.StartMode.InProgress:
                    if (SrrCompat.IsPaused(window, selected))
                    {
                        SrrCompat.ResumeSelected(window, selected);
                        RefreshModel();
                        AnnounceCurrentItem();
                    }
                    else
                    {
                        // The mod's own "Research paused." message is the spoken result.
                        SrrCompat.PauseSelected(window, selected);
                        RefreshModel();
                    }
                    return;
                default:
                    SoundDefOf.ClickReject.PlayOneShotOnCamera();
                    return;
            }
        }

        private void PerformStop(ResearchProjectDef project)
        {
            PlayClick();
            SrrCompat.StopActiveProject(window, project);
            RefreshModel();
            TolkHelper.Speak("RimWorldAccess.Research.Action.Stopped".Loc(project.LabelCap));
        }

        /// <summary>CanReroll gates the mod's own Reroll; the new offers are what a sighted player sees change.</summary>
        private void PerformReroll()
        {
            if (!SrrCompat.CanReroll(window))
            {
                SoundDefOf.ClickReject.PlayOneShotOnCamera();
                return;
            }
            PlayClick();
            SoundDefOf.TabOpen.PlayOneShotOnCamera();
            SrrCompat.Reroll(window);
            SrrCompat.CopyAvailableProjects(window);
            SrrCompat.InvalidateLeftColumn(window);
            RefreshModel();
            List<string> offers = SrrCompat.CurrentOffers(window)
                .Where(p => p != null && !SrrCompat.IsActiveProject(window, p))
                .Select(SrrCompat.Label)
                .ToList();
            TolkHelper.Speak("RimWorldAccess.Compat.SemiRandomResearch.LabeledList".Loc(
                CompatText.ModText("CM_Semi_Random_Research_Available_Projects"), offers.ToCommaList()));
        }

        /// <summary>Mirrors DrawHistoryToggleButton: offers, then recently completed, then snoozed when snoozing is on.</summary>
        private void PerformHistoryCycle()
        {
            PlayClick();
            if (!SrrCompat.ShowingHistory(window))
            {
                SrrCompat.OpenHistory(window);
            }
            else if (SrrCompat.SnoozingEnabled() && !SrrCompat.ShowingSnoozed(window))
            {
                SrrCompat.OpenSnoozed(window);
            }
            else
            {
                SrrCompat.CloseHistory(window);
            }
            AfterListChange("history"); // l10n-exempt: rect key
        }

        private void ToggleSetting(bool autoPick)
        {
            PlayClick();
            SrrCompat.ToggleSetting(autoPick);
            AfterListChange(autoPick ? "auto" : "autoOpen"); // l10n-exempt: rect keys
        }

        private void PerformDevFinish()
        {
            ResearchProjectDef selected = SrrCompat.Selected(window);
            if (selected == null || selected.IsFinished)
            {
                SoundDefOf.ClickReject.PlayOneShotOnCamera();
                return;
            }
            SrrCompat.DevFinishSelected(window, selected);
            RefreshModel();
        }

        /// <summary>The footer's buttons change with the view, so the cursor follows the pressed button by key.</summary>
        private void AfterListChange(string pressedKey)
        {
            RefreshModel();
            int index = actionKeys.IndexOf(pressedKey);
            if (index >= 0 && HasActionsRegion() && Model.RegionIndex == ActionsRegionIndex())
            {
                Model.CurrentRegion?.MoveTo(index);
            }
            AnnounceCurrentItem();
        }

        // ------------------------------------------------------------------
        // Alt+I.
        // ------------------------------------------------------------------

        private void PerformInfoCard()
        {
            InspectionTreeItem item = CursorInTreeRegion ? CurrentTreeItem() : null;
            ResearchProjectDef project = null;
            if (item?.Data is DetailNodeType detail)
            {
                if (detail == DetailNodeType.Category)
                {
                    SoundDefOf.ClickReject.PlayOneShotOnCamera();
                    TolkHelper.Speak("RimWorldAccess.Research.Detail.NoInfoCardForSection".Loc());
                    return;
                }
                if (detail == DetailNodeType.UnlockedItem)
                {
                    InfoCardState.TryOpenInfoCardForDef(item.LinkedDef);
                    return;
                }
                project = item.LinkedDef as ResearchProjectDef ?? SrrCompat.Selected(window);
            }
            else if (item?.Data is SrrNode node)
            {
                project = node.Project ?? (Model.RegionIndex == DetailsRegion ? SrrCompat.Selected(window) : null);
            }
            if (project == null)
            {
                SoundDefOf.ClickReject.PlayOneShotOnCamera();
                return;
            }
            if (project.IsHidden)
            {
                SoundDefOf.ClickReject.PlayOneShotOnCamera();
                TolkHelper.SpeakData(WindowlessResearchDetailHelper.HiddenResearchLabel(), SpeechPriority.High);
                return;
            }
            Find.WindowStack.Add(new Dialog_InfoCard(project));
        }
    }
}
