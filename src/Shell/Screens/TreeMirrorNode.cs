using System;
using System.Collections.Generic;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// One row of a tree whose contents a foreign window owns, handed to
    /// <see cref="TreeRegionScope.MirrorTree"/> on every refresh. It is the tree item's Data, and two
    /// nodes with equal keys are the same row, so the cursor and the open branches survive a rebuild.
    /// </summary>
    public sealed class TreeMirrorNode
    {
        /// <summary>What the row stands for: a def, a job, a log. Unique among its siblings.</summary>
        public object Key;

        public string Label = "";

        /// <summary>The scope's own row object for describing and activating it.</summary>
        public object Payload;

        /// <summary>
        /// The foreign list the children come from and its state stamp. While both hold still the
        /// children are kept without calling <see cref="BuildChildren"/>; leave null to compare every time.
        /// </summary>
        public object Source;
        public int SourceStamp;

        /// <summary>Null for a leaf.</summary>
        public Func<List<TreeMirrorNode>> BuildChildren;

        /// <summary>The window's own fold state for this branch, and its write.</summary>
        public Func<bool> IsOpen;
        public Action<bool> SetOpen;

        /// <summary>False for a window that shows one branch open at a time: opening another there leaves this one open here.</summary>
        public bool FollowsForeignClose = true;

        /// <summary>Whether a search looks inside this branch.</summary>
        public bool SearchInside = true;

        public override bool Equals(object other)
        {
            return other is TreeMirrorNode node && Equals(Key, node.Key);
        }

        public override int GetHashCode()
        {
            return Key == null ? 0 : Key.GetHashCode();
        }
    }
}
