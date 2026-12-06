using System;
using Verse;

namespace RimWorldAccess
{
    /// <summary>
    /// A row a mod draws beneath a ThingDef row of a vanilla thing-filter panel, outside
    /// <see cref="Listing_TreeThingFilter"/>'s own painters.
    /// </summary>
    internal sealed class ThingFilterExtraRow
    {
        /// <summary>The object the mod draws the row for; panel geometry and the focus ring match on it.</summary>
        public object Reference;

        public string Label;

        public Func<bool> IsChecked;

        /// <summary>Flips the row; false when it refuses.</summary>
        public Func<bool> Toggle;

        /// <summary>The thing the row's own info button opens, or null.</summary>
        public Thing InfoCardThing;
    }
}
