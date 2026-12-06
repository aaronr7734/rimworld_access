using System.Collections.Generic;
using Verse;

namespace RimWorldAccess
{
    /// <summary>
    /// A mod's extra rows under ThingDef rows, plus the expansion record its panel draws them from.
    /// </summary>
    internal abstract class ThingFilterRowSource
    {
        /// <summary>The rows drawn under <paramref name="def"/> in the panel editing <paramref name="filter"/>; empty when none.</summary>
        public abstract IReadOnlyList<ThingFilterExtraRow> RowsUnder(ThingFilter filter, ThingDef def);

        public abstract bool IsOpen(ThingDef def);

        public abstract void SetOpen(ThingDef def, bool open);
    }
}
