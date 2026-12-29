using System.Collections.Generic;

namespace RimWorldAccess.Shell
{
    // Trees over a foreign window's own grouped lists: the shared tree drives navigation, and the
    // window's fold state follows it, so what is on screen matches what is being read.
    public abstract partial class TreeRegionScope
    {
        /// <summary>A mirrored branch's expansion as last agreed with the window.</summary>
        internal struct MirrorState
        {
            public bool Own;
            public bool Foreign;
        }

        protected static TreeMirrorNode MirrorNodeOf(InspectionTreeItem item)
        {
            return item == null ? null : item.Data as TreeMirrorNode;
        }

        /// <summary>
        /// Brings <paramref name="panel"/> into step with the window's lists. Call on every
        /// <see cref="RefreshContent"/>: an expand or collapse made here is written to the window, one
        /// made there is taken over, and the tree is rebuilt only when the rows themselves changed.
        /// </summary>
        protected void MirrorTree(TreePanel panel, int region, List<TreeMirrorNode> nodes)
        {
            InspectionTreeItem root = panel.Tree.Root;
            if (root != null)
            {
                PushMirroredExpansion(panel, root);
                // Before any rebuild, which re-expands whatever the old tree had open.
                if (PullForeignExpansion(panel, root))
                {
                    InspectionTreeItem current = MirroredCursor(panel, region);
                    panel.Tree.Reflatten();
                    MoveMirroredCursor(panel, region, NearestVisibleIndex(panel, current));
                }
                if (SameRows(root, nodes))
                {
                    return;
                }
            }

            var newRoot = new InspectionTreeItem { IsExpandable = true, IsExpanded = true, IndentLevel = -1 };
            AddMirrored(newRoot, nodes);
            if (root == null || region >= Model.RegionCount)
            {
                SetTreeRoot(panel, newRoot);
            }
            else
            {
                int index = SetTreeRootPreservingState(panel, newRoot, Model.Region(region).Index,
                    TreeStatePreserve.CursorRule.FollowData);
                MoveMirroredCursor(panel, region, index < 0 ? -1 : index - PrefixRowCountFor(region));
            }
            panel.MirrorStates.Clear();
            RecordMirrorStates(panel, newRoot);
        }

        private InspectionTreeItem MirroredCursor(TreePanel panel, int region)
        {
            int index = region < Model.RegionCount ? Model.Region(region).Index - PrefixRowCountFor(region) : -1;
            return index >= 0 && index < panel.Tree.Count ? panel.Tree.Visible[index] : null;
        }

        /// <summary>The row's own index, else its first visible descendant's or nearest visible ancestor's; -1 for none.</summary>
        private static int NearestVisibleIndex(TreePanel panel, InspectionTreeItem item)
        {
            for (; item != null && item != panel.Tree.Root; item = item.Parent)
            {
                int index = TreeStatePreserve.VisibleIndexFor(panel.Tree, item);
                if (index >= 0)
                {
                    return index;
                }
            }
            return -1;
        }

        private void MoveMirroredCursor(TreePanel panel, int region, int treeIndex)
        {
            if (treeIndex < 0 || region >= Model.RegionCount)
            {
                return;
            }
            int prefix = PrefixRowCountFor(region);
            ListModel rows = Model.Region(region);
            rows.SetCount(prefix + panel.Tree.Count);
            rows.MoveTo(prefix + treeIndex);
            panel.Tree.SetSelectedIndex(treeIndex);
        }

        private static void AddMirrored(InspectionTreeItem parent, List<TreeMirrorNode> nodes)
        {
            foreach (TreeMirrorNode node in nodes)
            {
                var item = new InspectionTreeItem
                {
                    Label = node.Label,
                    Data = node,
                    Parent = parent,
                    IndentLevel = parent.IndentLevel + 1,
                };
                if (node.BuildChildren != null)
                {
                    AddMirrored(item, node.BuildChildren());
                    item.IsExpandable = item.Children.Count > 0;
                    item.IsExpanded = item.IsExpandable && node.IsOpen();
                    item.AutoExpandForSearch = node.SearchInside;
                }
                parent.Children.Add(item);
            }
        }

        /// <summary>Whether the tree already holds these rows; the matching items take over the fresh nodes as it goes.</summary>
        private static bool SameRows(InspectionTreeItem parent, List<TreeMirrorNode> nodes)
        {
            if (parent.Children.Count != nodes.Count)
            {
                return false;
            }
            for (int i = 0; i < nodes.Count; i++)
            {
                InspectionTreeItem item = parent.Children[i];
                TreeMirrorNode old = MirrorNodeOf(item);
                TreeMirrorNode node = nodes[i];
                if (!node.Equals(old))
                {
                    return false;
                }
                bool sameSource = node.Source != null && ReferenceEquals(node.Source, old.Source)
                    && node.SourceStamp == old.SourceStamp;
                if (!sameSource && node.BuildChildren != null && !SameRows(item, node.BuildChildren()))
                {
                    return false;
                }
                item.Data = node;
                item.Label = node.Label;
            }
            return true;
        }

        private static void RecordMirrorStates(TreePanel panel, InspectionTreeItem parent)
        {
            foreach (InspectionTreeItem item in parent.Children)
            {
                TreeMirrorNode node = MirrorNodeOf(item);
                if (node?.IsOpen == null)
                {
                    continue;
                }
                panel.MirrorStates[item] = new MirrorState { Own = item.IsExpanded, Foreign = node.IsOpen() };
                RecordMirrorStates(panel, item);
            }
        }

        private static void PushMirroredExpansion(TreePanel panel, InspectionTreeItem parent)
        {
            foreach (InspectionTreeItem item in parent.Children)
            {
                if (!item.IsExpandable || !panel.MirrorStates.TryGetValue(item, out MirrorState state))
                {
                    continue;
                }
                if (item.IsExpanded != state.Own)
                {
                    TreeMirrorNode node = MirrorNodeOf(item);
                    node.SetOpen(item.IsExpanded);
                    state.Own = item.IsExpanded;
                    state.Foreign = node.IsOpen();
                    panel.MirrorStates[item] = state;
                }
                PushMirroredExpansion(panel, item);
            }
        }

        private static bool PullForeignExpansion(TreePanel panel, InspectionTreeItem parent)
        {
            bool changed = false;
            foreach (InspectionTreeItem item in parent.Children)
            {
                if (!item.IsExpandable || !panel.MirrorStates.TryGetValue(item, out MirrorState state))
                {
                    continue;
                }
                TreeMirrorNode node = MirrorNodeOf(item);
                bool foreign = node.IsOpen();
                if (foreign != state.Foreign)
                {
                    state.Foreign = foreign;
                    if (item.IsExpanded != foreign && (foreign || node.FollowsForeignClose))
                    {
                        item.IsExpanded = foreign;
                        state.Own = foreign;
                        changed = true;
                    }
                    panel.MirrorStates[item] = state;
                }
                changed |= PullForeignExpansion(panel, item);
            }
            return changed;
        }
    }
}
