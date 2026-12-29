using System.Collections.Generic;
using Verse;
using static RimWorldAccess.Shell.CompatText;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// The Logs tab's detail rows: one region, a tree of the kept log entries over their go-to rows and
    /// detail lines. Mirrors <c>ManagerTab_Logs.DoMainContent</c>'s filter and
    /// order exactly: newest first, filtered by the settings' show-no-work-done flag and, when a job
    /// is selected, to that job's own logs (the scope's Enter-toggles-filter on a Jobs row, not this
    /// provider, drives that selection).
    ///
    /// Each log is a tree branch. The mod keeps one entry open at a time, so opening a second here
    /// moves its open entry and leaves both open in the tree. The row's icon, a jump to the job, is the
    /// branch's first child.
    /// </summary>
    internal sealed class CmrLogsDetails : ICmrJobDetailsProvider
    {
        public bool Handles(object tab)
        {
            return CmrCompat.Logs.HandlesTab(tab);
        }

        public List<CmrDetailRegion> Build(object tab, object job)
        {
            var regions = new List<CmrDetailRegion>();
            if (tab == null || !CmrCompat.Logs.Ready)
            {
                return regions;
            }
            var region = new CmrDetailRegion("RimWorldAccess.Cmr.Logs.LogsRegion".Translate());
            regions.Add(region);

            List<object> kept = KeptLogs(tab, job);
            if (kept.Count == 0)
            {
                region.Rows.Add(new CmrDetailRow
                {
                    Label = ModText("ColonyManagerRedux.Logs.NoLogs"),
                    Role = ElementRole.None,
                });
                return regions;
            }
            region.Tree = kept.ConvertAll(log => LogNode(tab, log));
            return regions;
        }

        /// <summary>Newest first (the facade yields oldest-first, so this reverses), keeping a log per the settings' no-work-done flag and, when a job is selected, to that job alone (ManagerTab_Logs.cs:49-58).</summary>
        private static List<object> KeptLogs(object tab, object job)
        {
            var kept = new List<object>();
            object manager = CmrCompat.ManagerFor(Find.CurrentMap);
            List<object> logs = CmrCompat.Logs.LogsFor(manager);
            bool showNoWorkDone = CmrCompat.Logs.ShowLogsWithNoWorkDone(tab);
            for (int i = logs.Count - 1; i >= 0; i--)
            {
                object log = logs[i];
                if (!showNoWorkDone && !CmrCompat.Logs.LogWorkDone(log))
                {
                    continue;
                }
                if (job != null && !CmrCompat.Logs.LogIsForJob(log, job))
                {
                    continue;
                }
                kept.Add(log);
            }
            return kept;
        }

        private static TreeMirrorNode LogNode(object tab, object log)
        {
            List<object> details = CmrCompat.Logs.LogDetails(log);
            bool hasJob = CmrCompat.Logs.LogHasJob(log);
            string label = Flatten(CmrCompat.Logs.LogLabelCap(log));
            return new TreeMirrorNode
            {
                Key = log,
                Label = label,
                Payload = new CmrDetailRow
                {
                    Label = label,
                    Value = () => CmrCompat.Logs.LogDate(log),
                    Tooltip = () => hasJob ? null : ModText("ColonyManagerRedux.Logs.JobDoesNotExist"),
                },
                Source = log,
                SourceStamp = details.Count * 2 + (hasJob ? 1 : 0),
                BuildChildren = () => LogChildren(log, details),
                IsOpen = () => ReferenceEquals(CmrCompat.Logs.SelectedLog(tab), log),
                SetOpen = delegate(bool open)
                {
                    if (open || ReferenceEquals(CmrCompat.Logs.SelectedLog(tab), log))
                    {
                        CmrCompat.Logs.SetSelectedLog(tab, open ? log : null);
                    }
                },
                FollowsForeignClose = false,
                SearchInside = false,
            };
        }

        private static List<TreeMirrorNode> LogChildren(object log, List<object> details)
        {
            var children = new List<TreeMirrorNode>();
            AddGoToRow(children, log);
            foreach (object detail in details)
            {
                children.Add(Leaf(detail, DetailRow(detail)));
            }
            return children;
        }

        private static TreeMirrorNode Leaf(object key, CmrDetailRow row)
        {
            return new TreeMirrorNode { Key = key, Label = row.Label, Payload = row };
        }

        /// <summary>The icon's own jump, present only for a log whose job still exists (ManagerTab_Logs.cs:215-241).</summary>
        private static void AddGoToRow(List<TreeMirrorNode> children, object log)
        {
            if (!CmrCompat.Logs.LogHasJob(log))
            {
                return;
            }
            object jobTab = CmrCompat.Logs.LogTab(log);
            if (jobTab == null)
            {
                return;
            }
            string label = ModArgs("ColonyManagerRedux.Common.GoToJob", CmrCompat.Logs.LogJobLabel(log));
            if (CmrCompat.TabEnabled(jobTab))
            {
                children.Add(Leaf(jobTab, new CmrDetailRow
                {
                    Label = label,
                    Role = ElementRole.Button,
                    Activate = () => CmrCompat.Logs.GoToJobTab(log),
                    GoesToJob = true,
                }));
                return;
            }
            children.Add(Leaf(jobTab, new CmrDetailRow
            {
                Label = label,
                Tooltip = () => CmrCompat.TabLabel(jobTab) + " "
                    + Flatten(ModArgs("ColonyManagerRedux.Common.TabDisabledBecause",
                        CmrCompat.TabDisabledReason(jobTab))),
                Role = ElementRole.None,
            }));
        }

        private static CmrDetailRow DetailRow(object details)
        {
            string label = Flatten(CmrCompat.Logs.DetailText(details));
            if (CmrCompat.Logs.DetailTargetCount(details) <= 0)
            {
                return new CmrDetailRow
                {
                    Label = label,
                    Role = ElementRole.None,
                };
            }
            return new CmrDetailRow
            {
                Label = label,
                Role = ElementRole.Button,
                OpensWindow = true,
                Activate = () => ActivateDetail(details),
            };
        }

        private static void ActivateDetail(object details)
        {
            LocalTargetInfo target;
            if (CmrCompat.Logs.TryGetNextTarget(details, out target))
            {
                // MUTATION-C: mirrors ManagerTab_Logs.cs:150-159 (detail row click: jump-and-select
                // the cycling next target, then close the main tab); inline click body with no
                // callable vanilla method.
                CameraJumper.TryJumpAndSelect(target.ToGlobalTargetInfo(Find.CurrentMap));
                Find.MainTabsRoot.EscapeCurrentTab(playSound: false);
            }
        }

    }
}
