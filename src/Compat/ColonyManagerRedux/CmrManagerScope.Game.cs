using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.Sound;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// Keyboard support for Colony Manager Redux's manager window
    /// (<c>ColonyManagerRedux.MainTabWindow_Manager</c>), registered through
    /// <see cref="ScopeForWindow.Register"/>. Content regions, plus the automatic Buttons region:
    /// the manager tab strip (labelled by each icon's own hover tooltip; icons switched off in mod
    /// settings are not drawn and not presented, while a tab the game blocks stays a navigable,
    /// disabled row carrying its reason); the selected tab's job list as the mod draws it (Overview's
    /// with its group headers; none on Import/Export and Power; on Logs Enter toggles the log
    /// filter); then one region per column of the selected job's detail pane, from whichever
    /// <see cref="ICmrJobDetailsProvider"/> handles the tab. Selection follows the cursor: landing on
    /// a job row writes the tab's <c>Selected</c> exactly as a mouse click does, silently.
    /// <c>MainTabWindow</c> overrides neither <c>OnAcceptKeyPressed</c> nor <c>OnCancelKeyPressed</c>,
    /// so <see cref="ScreenScope"/>'s defaults are correct.
    /// </summary>
    internal sealed class CmrManagerScope : TreeRegionScope
    {
        private const int TabsRegion = 0;
        private const int JobsRegion = 1;

        /// <summary>The first region index a job's detail pane occupies; everything from here on is provider-supplied.</summary>
        private const int FirstDetailRegion = 2;

        private readonly Window window;
        private readonly List<object> tabs = new List<object>();
        private readonly List<object> jobs = new List<object>();

        private static readonly object JobSearchSentinel = new object();
        private CmrDetailRow jobSearchRow;

        private readonly List<CmrDetailRegion> detailRegions = new List<CmrDetailRegion>();
        private readonly HashSet<string> capturedTwins = new HashSet<string>();
        private readonly TreePanel jobsPanel; // the Overview's jobs while they are grouped
        private readonly TreePanel detailPanel; // a detail region's CmrDetailRegion.Tree; no tab has two
        private bool jobsGrouped;
        private object currentTab;
        private object jobTracker;

        // Voices the Manage! commit: the button flips this job's IsManaged but says nothing itself.
        private object manageWatchJob;
        private bool manageWatchWasManaged;

        private readonly CmrRowEditor editor = new CmrRowEditor();

        /// <summary>
        /// The section heading of the most recently landed-on detail row, spoken once when the cursor
        /// crosses into a new group so a flat row list keeps the grouping a sighted player reads off
        /// the headings. No rebuild-reset is needed: the row list is rebuilt from live job state every
        /// pass and the comparison is by heading TEXT. Headingless rows count as landings, so leaving
        /// a group and returning re-announces it.
        /// </summary>
        private readonly SectionPrefixTracker sectionPrefix = new SectionPrefixTracker(trackSilentRows: true, speakFirstLanding: true);

        public CmrManagerScope(Window window)
        {
            this.window = window;
            jobsPanel = CreatePanel();
            detailPanel = CreatePanel();
            // The unified Alt+I drill-in, claimed only while the focused row names a carded def, so
            // the chord falls through everywhere else on this screen.
            Claim(SharedMenuGrammar.Info, e => OpenRowInfoCard(), when: CurrentRowHasInfoCard);
            Claim(SharedMenuGrammar.Cancel, e => ExitDrill(), when: () => drill != null);
            Claim("cmrManager.contextMenu", e => OpenRowContextMenu(),
                when: () => CurrentDetailRow()?.ContextMenu != null || CurrentJobRow() != null || CurrentGroup() != null);
            Claim("cmrManager.delete", e => DeleteCurrentRow(), when: () => CurrentDetailRow()?.Delete != null);

            Claim("cmrManager.cyclePriorityDown", e => AdjustCurrentCell(-1), when: () => CurrentCellAdjustable());
            Claim("cmrManager.cyclePriorityUp", e => AdjustCurrentCell(1), when: () => CurrentCellAdjustable());
            Claim("cmrManager.paintDown", e => PaintDetailRow(1), when: () => CurrentRowPaintable());
            Claim("cmrManager.paintUp", e => PaintDetailRow(-1), when: () => CurrentRowPaintable());
            Claim("cmrManager.shortcutRestrict", e => ShortcutClick(CmrShortcutClick.Restrict), when: CurrentRowIsShortcut);
            Claim("cmrManager.shortcutAdd", e => ShortcutClick(CmrShortcutClick.Add), when: CurrentRowIsShortcut);
            Claim("cmrManager.shortcutRemove", e => ShortcutClick(CmrShortcutClick.Remove), when: CurrentRowIsShortcut);

            RegisterPopTeardown(editor.CancelIfActive);
        }

        public override string Name
        {
            get { return "cmr-manager"; }
        }

        protected internal override Window OwnedWindow
        {
            get { return window; }
        }

        /// <summary>Tabs and jobs are both named lists worth searching.</summary>
        protected override bool EnableTypeahead
        {
            get { return true; }
        }

        /// <summary>The hover text of the toolbar buttons that have any.</summary>
        protected override string CapturedButtonTip(int captureIndex, string rawLabel)
        {
            const string copyKey = "ColonyManagerRedux.Common.Copy";
            const string manageKey = "ColonyManagerRedux.Common.Manage";
            const string deleteKey = "ColonyManagerRedux.Common.Delete";
            const string purgeKey = "ColonyManagerRedux.History.PurgeAll";
            if (rawLabel == CompatText.ModText(copyKey))
            {
                return FlattenTooltip(CompatText.ModText(copyKey + ".Tip"));
            }
            if (rawLabel == CompatText.ModText(manageKey))
            {
                return FlattenTooltip(CompatText.ModText(manageKey + ".Tip"));
            }
            if (rawLabel == CompatText.ModText(deleteKey))
            {
                // The rest is a Shift-click shortcut.
                return FlattenTooltip(CompatText.FirstParagraph(CompatText.ModText(deleteKey + ".Tip")));
            }
            if (rawLabel == CompatText.ModText(purgeKey))
            {
                return FlattenTooltip(CompatText.ModText(CmrCompat.TabJobs(currentTab).Count > 0
                    ? purgeKey + ".Tip"
                    : purgeKey + ".NoJobs.Tip"));
            }
            return null;
        }

        /// <summary>
        /// The job tabs' Manage/Delete buttons are real window actions worth capturing; on
        /// Import/Export and Power every text button is content the provider already models with its
        /// target attached, so capturing there would duplicate rows stripped of their context.
        /// </summary>
        protected override bool CaptureWindowButtons
        {
            get
            {
                object tab = CmrCompat.CurrentTab;
                return !CmrCompat.ImportExport.HandlesTab(tab) && !CmrCompat.Power.HandlesTab(tab)
                    && !CmrCompat.Trading.HandlesTab(tab);
            }
        }

        protected override int ContentRegionCount
        {
            get { return FirstDetailRegion + detailRegions.Count; }
        }

        protected override string ContentRegionName(int region)
        {
            if (region == TabsRegion)
            {
                return "RimWorldAccess.Cmr.TabsRegion".Translate();
            }
            if (region == JobsRegion)
            {
                return "RimWorldAccess.Cmr.JobsRegion".Translate();
            }
            CmrDetailRegion detail = DetailRegion(region);
            return detail == null ? "" : detail.Name;
        }

        private CmrDetailRegion DetailRegion(int region)
        {
            int index = region - FirstDetailRegion;
            return index >= 0 && index < detailRegions.Count ? detailRegions[index] : null;
        }

        // ---- Trees ----

        protected override string TreeRegionLabel => "";

        protected override TreePanel PanelFor(int region)
        {
            if (region == JobsRegion)
            {
                return jobsGrouped ? jobsPanel : null;
            }
            return DetailRegion(region)?.Tree != null ? detailPanel : null;
        }

        /// <summary>A detail region's own rows sit above its tree.</summary>
        protected override int PrefixRowCountFor(int region)
        {
            CmrDetailRegion detail = DetailRegion(region);
            return detail?.Tree == null ? 0 : detail.Rows.Count;
        }

        protected override ElementDescription DescribePrefixRow(int region, int index)
        {
            return DescribeDetailRow(region, index);
        }

        protected override void ActivatePrefixRow(int region, int index)
        {
            ActivateDetailRow(region, index);
        }

        protected override bool CanAdjustPrefixRow(int region, int index)
        {
            return CanAdjustDetailRow(region, index);
        }

        protected override void AdjustPrefixRow(int region, int index, int direction)
        {
            AdjustDetailRow(region, index, direction);
        }

        protected override bool ShouldAutoExpandForSearch(InspectionTreeItem item)
        {
            return item.AutoExpandForSearch;
        }

        protected override ElementDescription DescribeTreeNode(InspectionTreeItem item)
        {
            object payload = MirrorNodeOf(item).Payload;
            ElementDescription d;
            if (payload is CmrDetailRow row)
            {
                d = row.Describe();
            }
            else if (payload is CmrOverviewGroup group)
            {
                d = new ElementDescription { Label = group.Header + " (" + group.Jobs.Count + ")" };
            }
            else
            {
                d = DescribeJob(payload);
            }
            if (item.IsExpandable)
            {
                d.Role = ElementRole.TreeItem;
                d.Expanded = item.IsExpanded;
            }
            return d;
        }

        protected override void ActivateTreeNode(InspectionTreeItem item)
        {
            if (item.IsExpandable)
            {
                PerformActivateExpandToggle(item);
            }
            else if (Model.RegionIndex == JobsRegion)
            {
                ToggleJobSuspended(MirrorNodeOf(item).Payload);
            }
            else
            {
                ActivateDetailRow(Model.RegionIndex, Model.CurrentRegion.Index);
            }
        }

        /// <summary>The job under the cursor in the jobs list, or null on a group, the search box, or elsewhere.</summary>
        private object CurrentJobRow()
        {
            ListModel region = Model.CurrentRegion;
            return Model.RegionIndex == JobsRegion && region != null ? JobAt(region.Index) : null;
        }

        private object JobAt(int index)
        {
            if (jobsGrouped)
            {
                object payload = index >= 0 && index < jobsPanel.Tree.Count
                    ? MirrorNodeOf(jobsPanel.Tree.Visible[index]).Payload : null;
                return payload is CmrOverviewGroup ? null : payload;
            }
            object job = index >= 0 && index < jobs.Count ? jobs[index] : null;
            return job == JobSearchSentinel ? null : job;
        }

        private CmrOverviewGroup CurrentGroup()
        {
            return jobsGrouped && Model.RegionIndex == JobsRegion
                ? MirrorNodeOf(CurrentTreeItem())?.Payload as CmrOverviewGroup : null;
        }

        private CmrDetailRow DetailRow(int region, int index)
        {
            if (region == JobsRegion)
            {
                return index >= 0 && index < jobs.Count && jobs[index] == JobSearchSentinel ? jobSearchRow : null;
            }
            CmrDetailRegion detail = DetailRegion(region);
            if (detail == null || index < 0)
            {
                return null;
            }
            if (index < detail.Rows.Count)
            {
                return detail.Rows[index];
            }
            int treeIndex = index - detail.Rows.Count;
            return detail.Tree != null && treeIndex < detailPanel.Tree.Count
                ? MirrorNodeOf(detailPanel.Tree.Visible[treeIndex]).Payload as CmrDetailRow
                : null;
        }

        /// <summary>The embedded pawn table a detail region carries, or null for a flat row region.</summary>
        private CmrDetailPawnTable DetailTable(int region)
        {
            CmrDetailRegion detail = DetailRegion(region);
            return detail == null ? null : detail.Table;
        }

        /// <summary>
        /// Re-reads the whole screen from live mod state every pass, so a tab switch made anywhere else
        /// lands here silently with no cached-tab comparison to keep in step. A map without a manager
        /// component, or a mod surface that declined, reports zero rows rather than throwing.
        /// </summary>
        protected override void RefreshContent()
        {
            tabs.Clear();
            jobs.Clear();
            jobsGrouped = false;
            detailRegions.Clear();
            currentTab = null;
            jobTracker = null;
            jobSearchRow = null;

            object manager = CmrCompat.ManagerFor(Find.CurrentMap);
            if (manager == null)
            {
                return;
            }
            jobTracker = CmrCompat.JobTracker(manager);
            foreach (object tab in CmrCompat.Tabs(manager))
            {
                if (CmrCompat.TabShow(tab))
                {
                    tabs.Add(tab);
                }
            }

            currentTab = CmrCompat.CurrentTab;
            if (currentTab == null)
            {
                return;
            }
            if (!tabs.Exists(CmrCompat.TabEnabled)) // MainTabWindow_Manager draws only this line then
            {
                var none = new CmrDetailRegion("RimWorldAccess.Cmr.JobsRegion".Translate());
                none.Rows.Add(new CmrDetailRow { Label = CompatText.ModText("ColonyManagerRedux.Common.NoTabsAvailable") });
                detailRegions.Add(none);
                return;
            }
            // Import/Export and Power replace the tab layout wholesale and draw no job list; their
            // providers model everything those tabs do draw.
            if (CmrCompat.OverviewList.HandlesTab(currentTab))
            {
                AddOverviewEntries();
            }
            else if (DrawsJobList(currentTab))
            {
                AddJobSearchRow();
                jobs.AddRange(CmrCompat.TabVisibleJobs(currentTab));
            }

            // The detail pane belongs to the job the tab has selected. The selected job may be null:
            // providers with job-independent regions still answer, the rest return nothing.
            object selectedJob = CmrCompat.TabSelectedJob(currentTab);
            AddJobError(selectedJob);
            detailRegions.AddRange(CmrJobDetails.Build(currentTab, selectedJob));
            WatchManageCommit(selectedJob);
            ApplyDrill();
            MirrorDetailTree();
            base.RefreshContent();

            capturedTwins.Clear();
            for (int r = 0; r < detailRegions.Count; r++)
            {
                List<CmrDetailRow> rows = detailRegions[r].Rows;
                for (int i = 0; i < rows.Count; i++)
                {
                    if (!string.IsNullOrEmpty(rows[i].CapturedTwin))
                    {
                        capturedTwins.Add(rows[i].CapturedTwin);
                    }
                }
            }
        }

        private sealed class DrillPage
        {
            public object Identity;
            public int ReturnRegion;
            public int ReturnIndex;
            public object ReturnIdentity;
        }

        private DrillPage drill; // a row's Drill rows, shown as the screen's only region

        private DrillPage lostDrill; // a page whose row vanished, waiting for its activation to land back

        private void ApplyDrill()
        {
            if (drill == null)
            {
                return;
            }
            CmrDetailRow owner = null;
            foreach (CmrDetailRegion region in detailRegions)
            {
                owner = region.Rows.Find(r => r.Drill != null && ReferenceEquals(r.Identity, drill.Identity));
                if (owner != null)
                {
                    break;
                }
            }
            if (owner == null)
            {
                lostDrill = drill;
                drill = null;
                return;
            }
            tabs.Clear();
            jobs.Clear();
            jobsGrouped = false;
            var page = new CmrDetailRegion(owner.Label);
            page.Rows.AddRange(owner.Drill());
            detailRegions.Clear();
            detailRegions.Add(page);
        }

        private void EnterDrill(object identity, int returnRegion, int returnIndex, object returnIdentity)
        {
            drill = new DrillPage
            {
                Identity = identity,
                ReturnRegion = returnRegion,
                ReturnIndex = returnIndex,
                ReturnIdentity = returnIdentity,
            };
            RefreshModel();
            if (drill == null)
            {
                lostDrill = null;
                AnnounceCurrentItem();
                return;
            }
            LandCursorAt(FirstDetailRegion, 0, announce: false);
            AnnounceRegion();
        }

        private void ExitDrill()
        {
            DrillPage page = drill;
            drill = null;
            RefreshModel();
            ReturnFrom(page);
        }

        private void ReturnFrom(DrillPage page)
        {
            int index = page.ReturnIdentity == null ? -1 : IndexOfIdentity(page.ReturnRegion, page.ReturnIdentity);
            if (index < 0)
            {
                index = Math.Max(0, Math.Min(page.ReturnIndex, ContentItemCount(page.ReturnRegion) - 1));
            }
            LandCursorAt(page.ReturnRegion, index, announce: false);
            AnnounceRegion();
        }

        public override bool OwnsCancel
        {
            get { return base.OwnsCancel || drill != null; }
        }

        private static bool DrawsJobList(object tab)
        {
            return !CmrCompat.ImportExport.HandlesTab(tab) && !CmrCompat.Power.HandlesTab(tab) && !CmrCompat.Trading.HandlesTab(tab);
        }

        protected override bool ContentRegionAlwaysNavigable(int region)
        {
            if (drill != null)
            {
                return region >= FirstDetailRegion;
            }
            return region != JobsRegion || currentTab == null || CmrCompat.OverviewList.HandlesTab(currentTab) || DrawsJobList(currentTab);
        }

        private void AddJobSearchRow()
        {
            object tab = currentTab;
            if (CmrCompat.TabJobSearch(tab) == null)
            {
                return;
            }
            jobSearchRow = CmrTabRows.SearchRow("RimWorldAccess.Cmr.SearchJobs", () => CmrCompat.TabJobSearch(tab));
            if (CmrCompat.Livestock.HandlesTab(tab))
            {
                jobSearchRow.OnSettle = () => CmrCompat.Livestock.ShowSubTab(tab, 1);
            }
            else if (CmrCompat.Production.HandlesTab(tab))
            {
                jobSearchRow.OnSettle = () => CmrCompat.Production.ShowSubTab(tab, 1);
            }
            jobs.Add(JobSearchSentinel);
        }

        /// <summary>The Overview's list: flat while ungrouped, else a tree whose folding is the mod's own persisted state.</summary>
        private void AddOverviewEntries()
        {
            object tab = currentTab;
            List<CmrOverviewGroup> groups = CmrCompat.OverviewList.Groups(tab);
            jobsGrouped = groups.Exists(group => group.Header != null);
            if (!jobsGrouped)
            {
                foreach (CmrOverviewGroup group in groups)
                {
                    jobs.AddRange(group.Jobs);
                }
                return;
            }
            MirrorTree(jobsPanel, JobsRegion, groups.ConvertAll(group => new TreeMirrorNode
            {
                Key = group.Key,
                Label = group.Header ?? "",
                Payload = group,
                BuildChildren = () => group.Jobs.ConvertAll(job => new TreeMirrorNode
                {
                    Key = job,
                    Label = CmrCompat.JobLabel(job),
                    Payload = job,
                }),
                IsOpen = () => !CmrCompat.OverviewList.IsCollapsed(tab, group.Key),
                SetOpen = open => CmrCompat.OverviewList.SetCollapsed(tab, group.Key, !open),
            }));
        }

        private void MirrorDetailTree()
        {
            int index = detailRegions.FindIndex(region => region.Tree != null);
            if (index >= 0)
            {
                MirrorTree(detailPanel, FirstDetailRegion + index, detailRegions[index].Tree);
            }
        }

        private void OpenGroupActions(CmrOverviewGroup group)
        {
            bool opened = CmrRowEditor.OpenPicker(CmrOverviewDetails.GroupActionChoices(currentTab, group), null,
                group.Header, RefreshModel);
            if (!opened)
            {
                AnnounceCurrentItem();
            }
        }

        /// <summary>
        /// Watches IsManaged turn on for the same job across a refresh rather than reading the
        /// button's translated label. Identity-keyed: Delete re-selects a fresh unmanaged job whose
        /// off state must not read as a flip, and landing on an already-managed job stays silent.
        /// </summary>
        private void WatchManageCommit(object selectedJob)
        {
            bool managed = selectedJob != null && CmrCompat.JobIsManaged(selectedJob);
            if (selectedJob != null
                && ReferenceEquals(selectedJob, manageWatchJob)
                && !manageWatchWasManaged
                && managed)
            {
                TolkHelper.SpeakData("RimWorldAccess.Cmr.NowManaged".Translate().ToString());
            }
            manageWatchJob = selectedJob;
            manageWatchWasManaged = managed;
        }

        /// <summary>Speaks the Manage! commit on the pass the click lands, not on the next key.</summary>
        protected override void OnCapturedButtonPass()
        {
            object tab = CmrCompat.CurrentTab;
            if (tab != null)
            {
                WatchManageCommit(CmrCompat.TabSelectedJob(tab));
            }
        }

        /// <summary>
        /// Drops a captured window button a detail row fully models
        /// (<see cref="CmrDetailRow.CapturedTwin"/>): the row carries the control's target, picker and
        /// echo, while the bare captured label would present it again with its context stripped.
        /// </summary>
        protected override bool KeepCapturedButton(string rawLabel)
        {
            return !capturedTwins.Contains(rawLabel);
        }

        protected override int ContentItemCount(int region)
        {
            if (region == TabsRegion)
            {
                return tabs.Count;
            }
            if (PanelFor(region) != null)
            {
                return base.ContentItemCount(region);
            }
            if (region == JobsRegion)
            {
                return jobs.Count;
            }
            CmrDetailRegion detail = DetailRegion(region);
            if (detail == null)
            {
                return 0;
            }
            return detail.Table != null ? detail.Table.Rows.Count : detail.Rows.Count;
        }

        protected override ElementDescription DescribeContentItem(int region, int index)
        {
            if (region == TabsRegion)
            {
                return DescribeTabRow(index);
            }
            if (PanelFor(region) != null)
            {
                return base.DescribeContentItem(region, index);
            }
            if (region == JobsRegion)
            {
                return DescribeJobRow(index);
            }
            CmrDetailPawnTable table = DetailTable(region);
            if (table != null)
            {
                return new ElementDescription { Label = table.RowLabel(index) };
            }
            return DescribeDetailRow(region, index);
        }

        protected override void ActivateContentItem(int region, int index)
        {
            if (region == TabsRegion)
            {
                ActivateTabRow(index);
                return;
            }
            if (PanelFor(region) != null)
            {
                base.ActivateContentItem(region, index);
                return;
            }
            if (region == JobsRegion)
            {
                if (DetailRow(region, index) != null)
                {
                    ActivateDetailRow(region, index);
                }
                else if (CmrCompat.Logs.HandlesTab(currentTab))
                {
                    // A job row there IS the log filter.
                    ToggleLogFilter(index);
                }
                else
                {
                    ToggleJobSuspended(JobAt(index));
                }
                return;
            }
            if (DetailTable(region) != null)
            {
                // A table row with no cell action of its own: settle audibly.
                SoundDefOf.Click.PlayOneShotOnCamera();
                AnnounceCurrentItem();
                return;
            }
            ActivateDetailRow(region, index);
        }

        /// <summary>Mirrors the job row's own click (<c>Selected = job</c>), so the selection the mod's detail pane reads follows the keyboard cursor. Silent and idempotent.</summary>
        protected override void OnCursorSettled(int region, int index)
        {
            CmrDetailRow detail = DetailRow(region, index);
            if (detail != null)
            {
                if (detail.OnSettle != null)
                {
                    detail.OnSettle();
                }
                return;
            }
            object job = region == JobsRegion && currentTab != null ? JobAt(index) : null;
            if (job != null && !ReferenceEquals(CmrCompat.TabSelectedJob(currentTab), job))
            {
                CmrCompat.SelectJob(currentTab, job);
            }
        }

        // Manager tabs.

        private ElementDescription DescribeTabRow(int index)
        {
            var d = new ElementDescription();
            if (index < 0 || index >= tabs.Count)
            {
                return d;
            }
            object tab = tabs[index];
            d.Label = CmrCompat.TabLabel(tab);
            d.Role = ElementRole.Tab;
            d.Selected = ReferenceEquals(tab, currentTab);
            if (!CmrCompat.TabEnabled(tab))
            {
                d.Disabled = true;
                d.Extras = FlattenTooltip(CmrCompat.TabDisabledReason(tab));
            }
            return d;
        }

        private void ActivateTabRow(int index)
        {
            if (index < 0 || index >= tabs.Count)
            {
                return;
            }
            object tab = tabs[index];
            if (!CmrCompat.TabEnabled(tab))
            {
                SpeakTabRefusal(tab);
                return;
            }
            CmrCompat.GoTo(tab);
            RefreshModel();
            ResetTabCursors();
            TolkHelper.SpeakData("RimWorldAccess.Cmr.TabSwitched".Translate(CmrCompat.TabLabel(tab)).ToString());
        }

        /// <summary>A new tab's regions are new rows under old indexes, so no cursor carries over.</summary>
        private void ResetTabCursors()
        {
            for (int region = JobsRegion; region < Model.RegionCount; region++)
            {
                Model.Region(region).MoveFirst();
            }
        }

        /// <summary>After a jump that switched tabs: names the tab, then reads the first of the job's settings.</summary>
        private void LandOnJob()
        {
            // The one region every tab has: a cursor left in a region the new tab lacks would be relocated aloud.
            Model.MoveToRegion(TabsRegion);
            RefreshModel();
            ResetTabCursors();
            TolkHelper.SpeakData("RimWorldAccess.Cmr.TabSwitched".Translate(CmrCompat.TabLabel(currentTab)).ToString());
            LandOnSettings();
        }

        private void LandOnSettings()
        {
            int settings = Math.Max(0, detailRegions.FindIndex(region => region.IsSettings));
            LandCursorAt(detailRegions.Count > 0 ? FirstDetailRegion + settings : JobsRegion, 0, announce: false);
            AnnounceRegion();
        }

        private static void SpeakTabRefusal(object tab)
        {
            string refusal = "RimWorldAccess.Shell.GenericWindow.Disabled"
                .Loc(CmrCompat.TabLabel(tab)).ToString();
            string reason = FlattenTooltip(CmrCompat.TabDisabledReason(tab));
            TolkHelper.SpeakData(string.IsNullOrEmpty(reason) ? refusal : refusal + " " + reason);
        }

        // Jobs.

        private ElementDescription DescribeJobRow(int index)
        {
            object job = JobAt(index);
            if (job != null)
            {
                return DescribeJob(job);
            }
            CmrDetailRow search = DetailRow(JobsRegion, index);
            return search != null ? DescribeDetailRow(search) : new ElementDescription();
        }

        /// <summary>
        /// The job's name, its sub-label in the OWNING tab's words, then its state. Livestock's name and
        /// sub-label both spell out the herd counts its status line gives, so only that line is kept.
        /// </summary>
        private ElementDescription DescribeJob(object job)
        {
            object jobTab = CmrCompat.JobTab(job) ?? currentTab;
            var d = new ElementDescription { Label = CmrCompat.JobLabel(job), Role = ElementRole.MenuItem };
            if (!CmrCompat.Livestock.HandlesTab(jobTab))
            {
                string mainLabel = FlattenTooltip(CmrCompat.TabGetMainLabel(jobTab, job));
                if (!string.IsNullOrEmpty(mainLabel))
                {
                    d.Label = mainLabel;
                }
                string subLabel = CmrCompat.TabGetSubLabel(jobTab, job);
                d.Value = (string.IsNullOrEmpty(subLabel) ? CmrCompat.JobTargetsLabel(job) : subLabel).Replace(" | ", ", ");
            }
            d.Extras = ComposeJobStatus(job, d.Label);
            return d;
        }

        /// <summary>
        /// Any state but the ordinary one, the progress bar's status text, then the clock's last update
        /// and check interval. A scaled target is given as its count; the sum behind it is in the settings.
        /// </summary>
        private static string ComposeJobStatus(object job, string label)
        {
            var parts = new List<string>();
            if (CmrCompat.JobIsSuspended(job))
            {
                parts.Add(CmrCompat.JobCausedException(job) && !CmrCompat.JobHasProblem(job)
                    ? FlattenTooltip(CmrCompat.JobSuspendedByErrorTooltip(job))
                    : "RimWorldAccess.Cmr.Suspended".Translate().ToString());
            }
            else if (CmrCompat.JobIsCompleted(job))
            {
                parts.Add("RimWorldAccess.Cmr.Completed".Translate());
            }
            else if (!CmrCompat.JobIsManaged(job))
            {
                parts.Add("RimWorldAccess.Cmr.NotManaged".Translate());
            }

            if (CmrCompat.JobHasProblem(job))
            {
                parts.Add(FlattenTooltip(CmrCompat.JobErrorText(job)));
            }

            string status = CmrCompat.JobProgressTooltip(job) ?? "";
            if (status.StartsWith(label + ":", StringComparison.Ordinal))
            {
                status = status.Substring(label.Length + 1).TrimStart();
            }
            object trigger = CmrCompat.JobTrigger(job);
            if (CmrCompat.Threshold.IsTrigger(trigger) && CmrCompat.Threshold.IsScaled(trigger))
            {
                status = status.Replace(CmrCompat.Threshold.TargetLabel(trigger), CmrCompat.Threshold.ShortTargetLabel(trigger));
            }
            parts.Add(FlattenTooltip(status));
            parts.Add(CmrCompat.JobForceUpdatePending(job)
                ? FlattenTooltip(CompatText.ModText("ColonyManagerRedux.Job.ForceUpdatePendingTooltip"))
                : CmrCompat.JobHasBeenUpdated(job)
                ? "RimWorldAccess.Cmr.UpdatedAgo".Translate(
                    CmrCompat.JobTicksSinceLastUpdate(job).ToStringTicksToPeriod()).ToString()
                : "RimWorldAccess.Cmr.NeverUpdated".Translate().ToString());
            parts.Add(IntervalText(CmrCompat.JobUpdateIntervalLabel(job)));
            return JoinSentences(parts);
        }

        /// <summary>The red panel a tab draws above everything else for a job that failed.</summary>
        private void AddJobError(object job)
        {
            if (job == null || !CmrCompat.JobCausedException(job))
            {
                return;
            }
            var error = new CmrDetailRegion("RimWorldAccess.Cmr.ErrorRegion".Translate());
            error.Rows.Add(new CmrDetailRow { Label = FlattenTooltip(CmrCompat.JobErrorText(job)) });
            detailRegions.Add(error);
        }

        private static string IntervalText(string interval)
        {
            return "RimWorldAccess.Cmr.ChecksInterval".Translate(interval.UncapitalizeFirst()).ToString();
        }

        /// <summary>The job row's icon, stamp and clock: go to its tab, suspend or resume, update now, and how often managers check it.</summary>
        private void OpenJobMenu(object job)
        {
            var only = new CmrOverviewGroup(null, null, new List<object> { job }, null);
            var choices = new List<CmrPickerChoice>();
            object tab = CmrCompat.JobTab(job);
            if (!ReferenceEquals(tab, currentTab) && CmrCompat.TabEnabled(tab))
            {
                choices.Add(new CmrPickerChoice(CompatText.ModArgs("ColonyManagerRedux.Common.GoToJob",
                    CmrCompat.JobLabel(job).UncapitalizeFirst()), delegate
                {
                    CmrCompat.GoTo(tab, job);
                    LandOnJob();
                    SuppressNextEntryAnnouncement(); // the menu's pop would read the landing again
                }));
            }
            choices.Add(new CmrPickerChoice((CmrCompat.JobIsSuspended(job)
                ? "RimWorldAccess.Cmr.ResumeJob" : "RimWorldAccess.Cmr.SuspendJob").Translate(),
                delegate
                {
                    ToggleJobSuspended(job);
                    SuppressNextEntryAnnouncement();
                }));
            string forceUpdate = CompatText.ModText("ColonyManagerRedux.Job.ForceUpdate");
            choices.Add(CmrCompat.OverviewList.CanForceUpdate(job)
                ? new CmrPickerChoice(forceUpdate, () => CmrCompat.OverviewList.ForceUpdate(job))
                : new CmrPickerChoice(forceUpdate + " (" + CompatText.ModText("ColonyManagerRedux.Job.AlreadyUpdatingOrSuspended") + ")", null)
                {
                    Disabled = true,
                });
            foreach (object interval in CmrCompat.OverviewList.UpdateIntervalOptions())
            {
                object chosen = interval;
                choices.Add(new CmrPickerChoice(IntervalText(CmrCompat.OverviewList.UpdateIntervalLabel(chosen)),
                    () => CmrCompat.OverviewList.SetUpdateIntervalAll(only, chosen))
                {
                    Checked = () => CmrCompat.JobHasUpdateInterval(job, chosen),
                });
            }
            CmrRowEditor.OpenPicker(choices, null, CmrCompat.JobLabel(job), null);
        }

        /// <summary>
        /// The Logs tab's job-row click body: selecting filters the log list to that job, re-clicking
        /// deselects to show all. Landing already selected the row, so Enter reads as "show all logs
        /// again" until the cursor moves back onto a job row.
        /// </summary>
        private void ToggleLogFilter(int index)
        {
            if (index < 0 || index >= jobs.Count || currentTab == null)
            {
                return;
            }
            object job = jobs[index];
            bool clearing = ReferenceEquals(CmrCompat.TabSelectedJob(currentTab), job);
            CmrCompat.SelectJob(currentTab, clearing ? null : job);
            RefreshModel();
            TolkHelper.SpeakData(clearing
                ? "RimWorldAccess.Cmr.Logs.FilterCleared".Translate().ToString()
                : "RimWorldAccess.Cmr.Logs.FilterApplied".Translate(CmrCompat.JobLabel(job)).ToString());
        }

        private void ToggleJobSuspended(object job)
        {
            bool onRow = ReferenceEquals(CurrentJobRow(), job);
            bool suspended = !CmrCompat.JobIsSuspended(job);
            CmrCompat.SetJobSuspended(job, suspended);
            RefreshModel();
            TolkHelper.SpeakData((suspended
                ? "RimWorldAccess.Cmr.JobSuspended"
                : "RimWorldAccess.Cmr.JobUnsuspended").Translate(CmrCompat.JobLabel(job)).ToString());
            if (onRow && !ReferenceEquals(CurrentJobRow(), job))
            {
                // Grouped by status, the job left for a folded group.
                LandCursorAt(JobsRegion, Model.CurrentRegion.Index);
            }
        }

        // The selected job's detail rows (provider-supplied; see CmrDetailRow).

        private ElementDescription DescribeDetailRow(int region, int index)
        {
            return DescribeDetailRow(DetailRow(region, index));
        }

        private static ElementDescription DescribeDetailRow(CmrDetailRow row)
        {
            return row == null ? new ElementDescription() : row.Describe();
        }

        /// <summary>
        /// Enter on a detail row: type an exact count, open a picker, or perform the control's own
        /// action and echo what changed. Every branch re-reads the row after a fresh refresh, since a
        /// control can add or remove the rows below it exactly as it does for a sighted player.
        /// </summary>
        private void ActivateDetailRow(int region, int index)
        {
            CmrDetailRow row = DetailRow(region, index);
            if (row == null)
            {
                return;
            }
            if (row.Drill != null)
            {
                EnterDrill(row.Identity, region, index, row.Identity);
                return;
            }
            if (editor.TryBeginEdit(row, () => DetailRow(region, index), RefreshModel, delegate
                {
                    RefreshModel();
                    AnnounceDetailChange(DetailRow(region, index));
                }))
            {
                return;
            }
            if (row.Choices != null)
            {
                OpenRowPicker(region, index, row);
                return;
            }
            if (row.Activate == null)
            {
                AnnounceCurrentItem();
                return;
            }
            bool opensWindow = row.OpensWindow;
            row.Activate();
            if (row.GoesToJob)
            {
                LandOnJob();
                return;
            }
            RefreshModel();
            if (lostDrill != null)
            {
                DrillPage page = lostDrill;
                lostDrill = null;
                if (!string.IsNullOrEmpty(row.Confirmation))
                {
                    TolkHelper.SpeakData(row.Confirmation);
                }
                ReturnFrom(page);
                return;
            }
            if (!opensWindow)
            {
                AnnounceDetailChange(row);
            }
        }

        /// <summary>
        /// The state-change echo: the row's identity was spoken on focus, so only its new state
        /// re-announces; a row carrying an explicit confirmation speaks that instead. Composed from
        /// the activated row OBJECT, not its index — the action can remove rows above itself, leaving
        /// the old index on a different row after the refresh.
        /// </summary>
        private void AnnounceDetailChange(CmrDetailRow row)
        {
            if (row != null && !string.IsNullOrEmpty(row.Confirmation))
            {
                TolkHelper.SpeakData(row.Confirmation);
                return;
            }
            if (row != null && (row.Check != null || row.Selected != null || row.Value != null))
            {
                TolkHelper.SpeakData(AnnouncementComposer.ComposeStateChange(
                    DescribeDetailRow(row), TranslatedShellVocabulary.Instance));
                return;
            }
            AnnounceCurrentItem();
        }

        private bool CurrentRowIsShortcut()
        {
            RefreshModel();
            CmrDetailRow row = CurrentDetailRow();
            return row != null && row.ShortcutClick != null;
        }

        private void ShortcutClick(CmrShortcutClick mode)
        {
            CmrDetailRow row = CurrentDetailRow();
            if (row == null || row.ShortcutClick == null)
            {
                return;
            }
            row.ShortcutClick(mode);
            RefreshModel();
            AnnounceDetailChange(row);
        }

        // -------------------------------------------------------------------
        // Paint (Shift+Down/Up): the keyboard mirror of CheckboxMulti(paintable: true)'s drag-paint.
        // -------------------------------------------------------------------

        private bool CurrentRowPaintable()
        {
            RefreshModel();
            ListModel region = Model.CurrentRegion;
            if (region == null)
            {
                return false;
            }
            CmrDetailRow row = DetailRow(Model.RegionIndex, region.Index);
            return row != null && row.SetChecked != null && row.Check != null;
        }

        /// <summary>
        /// Shift+Down/Up: carry the focused checkbox's state onto the adjacent row. Stops (re-announces
        /// in place) when the neighbour is not paintable, so the strip's bounds are audible; never
        /// wraps, like the drag. The cursor moved, so the echo is the FULL row, not a state-only echo.
        /// </summary>
        private void PaintDetailRow(int direction)
        {
            RefreshModel();
            ListModel region = Model.CurrentRegion;
            if (region == null)
            {
                return;
            }
            int index = region.Index;
            CmrDetailRow source = DetailRow(Model.RegionIndex, index);
            if (source == null || source.SetChecked == null || source.Check == null)
            {
                return;
            }
            int targetIndex = index + direction;
            CmrDetailRow target = DetailRow(Model.RegionIndex, targetIndex);
            if (target == null || target.SetChecked == null)
            {
                AnnounceCurrentItem();
                return;
            }
            bool brush = source.Check() == CheckState.Checked;
            region.MoveTo(targetIndex);
            NotifyCursorSettled();
            target.SetChecked(brush);
            RefreshModel();
            AnnounceCurrentItem();
        }

        // -------------------------------------------------------------------
        // Embedded pawn tables: a detail region carrying a CmrDetailPawnTable answers the base's table
        // contract, so the mod's animal and worker tables read as real tables — header row, column
        // cursor, per-cell values and tips, and the table's own SortBy.
        // -------------------------------------------------------------------

        protected override int ContentColumnCount(int region)
        {
            CmrDetailPawnTable table = DetailTable(region);
            return table == null ? 0 : table.Columns.Count;
        }

        protected override TableColumnInfo ContentColumnInfo(int region, int column)
        {
            CmrDetailPawnTable table = DetailTable(region);
            if (table == null || column < 0 || column >= table.Columns.Count)
            {
                return new TableColumnInfo("", null, sortable: false);
            }
            PawnColumnDef def = table.Columns[column];
            string label = CmrPawnTableFusion.ColumnHeader(def);
            // Suppress a tip the label already IS (an icon-headed column's headerTip promoted to it).
            string tip = OverriddenHeaderTip(def, table.Table)
                ?? (def.headerTip.NullOrEmpty() || def.headerTip == label ? null : def.headerTip);
            return new TableColumnInfo(label, tip, def.sortable);
        }

        private static readonly Dictionary<Type, MethodInfo> headerTipOverrides = new Dictionary<Type, MethodInfo>();

        /// <summary>A mod worker's own GetHeaderTip; vanilla's base only adds a click-to-sort instruction.</summary>
        private static string OverriddenHeaderTip(PawnColumnDef def, PawnTable pawnTable)
        {
            PawnColumnWorker worker = def.Worker;
            if (worker == null)
            {
                return null;
            }
            MethodInfo method;
            Type workerType = worker.GetType();
            if (!headerTipOverrides.TryGetValue(workerType, out method))
            {
                method = AccessTools.Method(workerType, "GetHeaderTip", new[] { typeof(PawnTable) });
                if (method != null && method.DeclaringType == typeof(PawnColumnWorker))
                {
                    method = null;
                }
                headerTipOverrides[workerType] = method;
            }
            if (method == null)
            {
                return null;
            }
            try
            {
                string tip = method.Invoke(worker, new object[] { pawnTable }) as string;
                return string.IsNullOrEmpty(tip) ? null : FlattenTooltip(tip);
            }
            catch (Exception ex)
            {
                ModLogger.LimitedError("CmrManagerScope.OverriddenHeaderTip", ex);
                return null;
            }
        }

        protected override string ContentCellText(int region, int row, int column)
        {
            CmrDetailPawnTable table = DetailTable(region);
            if (table == null || row < 0 || row >= table.Rows.Count
                || column < 0 || column >= table.Columns.Count)
            {
                return "";
            }
            return CmrPawnTableFusion.CellText(table.Columns[column], table.Rows[row]);
        }

        protected override string ContentCellTip(int region, int row, int column)
        {
            CmrDetailPawnTable table = DetailTable(region);
            if (table == null || row < 0 || row >= table.Rows.Count
                || column < 0 || column >= table.Columns.Count)
            {
                return null;
            }
            string tip = CmrPawnTableFusion.CellTip(table.Columns[column], table.Rows[row]);
            return string.IsNullOrEmpty(tip) ? null : tip;
        }

        protected override bool TryGetPawnCell(int region, int row, int column, out PawnColumnDef def, out Pawn pawn)
        {
            CmrDetailPawnTable table = DetailTable(region);
            bool inRange = table != null && row >= 0 && row < table.Rows.Count
                && column >= 0 && column < table.Columns.Count;
            def = inRange ? table.Columns[column] : null;
            pawn = inRange ? table.Rows[row] : null;
            return inRange;
        }

        protected override bool ActivateContentCell(int region, int row, int column)
        {
            CmrDetailPawnTable table = DetailTable(region);
            if (table == null || row < 0 || row >= table.Rows.Count
                || column < 0 || column >= table.Columns.Count)
            {
                return false;
            }
            switch (CmrPawnTableFusion.ActivateCell(table.Columns[column], table.Rows[row], table.Table))
            {
                case PawnColumnActivation.StateChanged:
                    // Toggle doctrine: the cursor didn't move — speak only the new state.
                    AnnounceCurrentCellStateChange();
                    return true;
                case PawnColumnActivation.OpenedUI:
                    // The float menu / dialog announces itself.
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Sorting runs through the mod's own table (<c>PawnTable.SortBy</c>), so the comparer is the
        /// column worker's language-independent Compare. The tracked pawn's new position keeps the
        /// cursor on it after the next refresh.
        /// </summary>
        protected override int ApplyContentSort(int region, int column, SortCycleResult cycle, int currentRow)
        {
            CmrDetailPawnTable table = DetailTable(region);
            if (table == null || table.Table == null || column < 0 || column >= table.Columns.Count)
            {
                return -1;
            }
            Pawn tracked = currentRow >= 0 && currentRow < table.Rows.Count ? table.Rows[currentRow] : null;
            if (cycle == SortCycleResult.Cleared)
            {
                table.Table.SortBy(null, descending: false);
            }
            else
            {
                table.Table.SortBy(table.Columns[column], cycle == SortCycleResult.SortedDescending);
            }
            List<Pawn> sorted = CmrPawnTableFusion.Rows(table.Table);
            if (tracked == null)
            {
                return 0;
            }
            int index = sorted.IndexOf(tracked);
            return index >= 0 ? index : 0;
        }

        /// <summary>The bracket chords claim only on a data cell whose column handler has a value axis (the Overview priority column); everywhere else they fall through.</summary>
        private bool CurrentCellAdjustable()
        {
            RefreshModel();
            CmrDetailPawnTable table = DetailTable(Model.RegionIndex);
            TableModel model = Model.CurrentTable;
            if (table == null || model == null)
            {
                return false;
            }
            int row = model.Rows.Index - 1;
            int column = model.ColumnIndex;
            if (row < 0 || row >= table.Rows.Count || column < 0 || column >= table.Columns.Count)
            {
                return false;
            }
            return CmrPawnTableFusion.CanAdjustCell(table.Columns[column]);
        }

        private void AdjustCurrentCell(int direction)
        {
            RefreshModel();
            CmrDetailPawnTable table = DetailTable(Model.RegionIndex);
            TableModel model = Model.CurrentTable;
            if (table == null || model == null)
            {
                return;
            }
            int row = model.Rows.Index - 1;
            int column = model.ColumnIndex;
            if (row < 0 || row >= table.Rows.Count || column < 0 || column >= table.Columns.Count)
            {
                return;
            }
            if (CmrPawnTableFusion.AdjustCell(table.Columns[column], table.Rows[row], direction, table.Table)
                == PawnColumnActivation.StateChanged)
            {
                AnnounceCurrentCellStateChange();
            }
        }

        protected override bool CanAdjustContentItem(int region, int index)
        {
            return PanelFor(region) != null ? base.CanAdjustContentItem(region, index) : CanAdjustDetailRow(region, index);
        }

        private bool CanAdjustDetailRow(int region, int index)
        {
            CmrDetailRow row = DetailRow(region, index);
            return row != null && row.Adjust != null
                && (row.CanAdjust == null || row.CanAdjust(-1) || row.CanAdjust(1));
        }

        protected override void AdjustContentItem(int region, int index, int direction)
        {
            if (PanelFor(region) != null)
            {
                base.AdjustContentItem(region, index, direction);
                return;
            }
            AdjustDetailRow(region, index, direction);
        }

        private void AdjustDetailRow(int region, int index, int direction)
        {
            CmrDetailRow row = DetailRow(region, index);
            if (row == null || row.Adjust == null)
            {
                return;
            }
            if (row.CanAdjust != null && !row.CanAdjust(direction))
            {
                // Already at that bound: re-announce in place so the boundary word is heard.
                AnnounceCurrentItem();
                return;
            }
            row.Adjust(direction);
            SoundDefOf.DragSlider.PlayOneShotOnCamera();
            RefreshModel();
            AnnounceDetailChange(DetailRow(region, index));
        }

        private int IndexOfIdentity(int region, object identity)
        {
            CmrDetailRegion detail = DetailRegion(region);
            return detail == null ? -1 : detail.Rows.FindIndex(r => ReferenceEquals(r.Identity, identity));
        }

        private void OpenRowContextMenu()
        {
            object job = CurrentJobRow();
            CmrOverviewGroup group = CurrentGroup();
            if (job != null || group != null)
            {
                if (job != null)
                    OpenJobMenu(job);
                else
                    OpenGroupActions(group);
                return;
            }
            ListModel region = Model.CurrentRegion;
            CmrDetailRow row = CurrentDetailRow();
            if (region != null && row != null)
            {
                OpenRowPicker(Model.RegionIndex, region.Index, row, row.ContextMenu());
            }
        }

        private void DeleteCurrentRow()
        {
            CmrDetailRow row = CurrentDetailRow();
            row.Delete.Choose();
            RefreshModel();
            if (!string.IsNullOrEmpty(row.Delete.Confirmation))
            {
                TolkHelper.SpeakData(row.Delete.Confirmation);
            }
            AnnounceCurrentItem();
        }

        private void OpenRowPicker(int region, int index, CmrDetailRow row, List<CmrPickerChoice> options = null)
        {
            string confirmation = null;
            CmrPickerChoice chosen = null;
            var choices = new List<CmrPickerChoice>();
            foreach (CmrPickerChoice choice in options ?? row.Choices())
            {
                CmrPickerChoice source = choice;
                choices.Add(new CmrPickerChoice(source.Label, delegate
                {
                    source.Choose?.Invoke();
                    confirmation = source.Confirmation;
                    chosen = source;
                }, source.Tooltip));
            }
            bool opened = CmrRowEditor.OpenPicker(choices,
                row.Value == null ? null : row.Value(), row.Label, delegate
                {
                    RefreshModel();
                    object page = chosen?.DrillTo?.Invoke();
                    if (page != null)
                    {
                        if (confirmation != null)
                        {
                            TolkHelper.SpeakData(confirmation);
                        }
                        SuppressNextEntryAnnouncement(); // the picker's pop would re-announce the landing
                        EnterDrill(page, region, index, row.Identity);
                    }
                    else if (confirmation != null)
                    {
                        TolkHelper.SpeakData(confirmation);
                    }
                    else
                    {
                        AnnounceDetailChange(DetailRow(region, index));
                    }
                });
            if (!opened)
            {
                AnnounceCurrentItem();
            }
        }

        // Alt+I: the unified drill-in, for rows that name a carded def.

        private bool CurrentRowHasInfoCard()
        {
            CmrDetailRow row = CurrentDetailRow();
            return row != null && row.InfoCardDef != null;
        }

        private void OpenRowInfoCard()
        {
            CmrDetailRow row = CurrentDetailRow();
            InfoCardState.TryOpenInfoCardForDef(row == null ? null : row.InfoCardDef);
        }

        private CmrDetailRow CurrentDetailRow()
        {
            ListModel region = Model.CurrentRegion;
            if (region == null || region.IsEmpty)
            {
                return null;
            }
            return DetailRow(Model.RegionIndex, region.Index);
        }

        // Section headings and typeahead.

        protected override string ContentRegionEntryDetail(int region)
        {
            CmrDetailRegion detail = DetailRegion(region);
            return detail != null && detail.Rows.Exists(row => row.ShortcutClick != null) ? CmrTabRows.ModifiersTip : null;
        }

        /// <summary>
        /// Folds the mod's own heading for a group of controls into the landing announcement of the
        /// first row reached inside that group, so flattening each column into a row list loses none.
        /// </summary>
        protected override string AnnouncePrefix(int region, int index)
        {
            string boundary = base.AnnouncePrefix(region, index);
            CmrDetailRow row = DetailRow(region, index);
            string section = sectionPrefix.Cross(row == null ? null : row.SectionTitle);
            if (section == null)
            {
                return boundary;
            }
            return string.IsNullOrEmpty(boundary) ? section : boundary + ". " + section;
        }

        /// <summary>
        /// Typing matches a row's name only: the default composes the whole description, which for a
        /// detail row would build the mod's tooltip for every row on every keystroke.
        /// </summary>
        protected override string ContentRowSearchText(int region, int row)
        {
            CmrDetailRow detail = DetailRow(region, row);
            return detail != null ? detail.Label : base.ContentRowSearchText(region, row);
        }

        // Reorder (Ctrl+Up/Down): the row's own priority arrows.

        /// <summary>
        /// The same boundary answer the arrow buttons gate on: the mod passes <c>top</c> as the up
        /// arrow's <c>atBoundary</c> and <c>bottom</c> as the down arrow's, and
        /// <c>Utilities.DrawReorderButton</c> draws nothing when set, so a move is available exactly
        /// when the corresponding bound is not reached.
        /// </summary>
        protected override bool CanReorderContentItem(int region, int index, int direction)
        {
            CmrDetailRow detail = DetailRow(region, index);
            if (detail != null)
            {
                return detail.Reorder != null
                    && (detail.CanReorder == null || detail.CanReorder(direction));
            }
            if (region != JobsRegion || index < 0 || index >= jobs.Count || currentTab == null)
            {
                return false;
            }
            // Livestock's, Logs' and Overview's job rows draw no order arrows at all, so the reorder chord refuses
            // on those tabs.
            if (CmrCompat.Livestock.HandlesTab(currentTab) || CmrCompat.Logs.HandlesTab(currentTab)
                || CmrCompat.Overview.HandlesTab(currentTab))
            {
                return false;
            }
            bool atTop, atBottom;
            if (!CmrCompat.TryGetJobOrderBounds(currentTab, jobs[index], jobTracker, out atTop, out atBottom))
            {
                return false;
            }
            return direction < 0 ? !atTop : !atBottom;
        }

        protected override bool IsReorderPeer(int region, int index)
        {
            CmrDetailRow detail = DetailRow(region, index);
            return detail == null || detail.Reorder != null;
        }

        protected override int ReorderContentItem(int region, int index, int direction)
        {
            CmrDetailRow detail = DetailRow(region, index);
            if (detail != null)
            {
                if (detail.Reorder == null
                    || (detail.CanReorder != null && !detail.CanReorder(direction)))
                {
                    return -1;
                }
                detail.Reorder(direction);
                RefreshContent();
                return detail.Identity == null ? index + direction : IndexOfIdentity(region, detail.Identity);
            }
            if (region != JobsRegion || index < 0 || index >= jobs.Count || currentTab == null
                || CmrCompat.Livestock.HandlesTab(currentTab)
                || CmrCompat.Logs.HandlesTab(currentTab)
                || CmrCompat.Overview.HandlesTab(currentTab))
            {
                return -1;
            }
            object job = jobs[index];
            if (direction < 0)
            {
                CmrCompat.IncreasePriority(currentTab, jobTracker, job);
            }
            else
            {
                CmrCompat.DecreasePriority(currentTab, jobTracker, job);
            }
            RefreshContent();
            return jobs.IndexOf(job);
        }

        // Lifecycle and text shaping.

        public override void OnPush()
        {
            base.OnPush();
            sectionPrefix.Reset();
        }

        private static string JoinSentences(List<string> parts)
        {
            return CompatText.JoinSentences(parts);
        }

        /// <summary>The mod's tooltips are multi-line; announcements separate with periods, never newlines.</summary>
        private static string FlattenTooltip(string text)
        {
            return CompatText.Flatten(text);
        }
    }
}
