using System;
using System.Collections.Generic;
using Verse;

namespace RimWorldAccess
{
    /// <summary>Mods' <see cref="ThingFilterRowSource"/>s, asked in registration order.</summary>
    internal static class ThingFilterRowSources
    {
        private static readonly List<ThingFilterRowSource> sources = new List<ThingFilterRowSource>();

        public static void Register(ThingFilterRowSource source)
        {
            if (source != null && !sources.Contains(source))
            {
                sources.Add(source);
            }
        }

        /// <summary>The first source with rows under <paramref name="def"/> for this filter, or null.</summary>
        public static ThingFilterRowSource SourceFor(ThingFilter filter, ThingDef def,
            out IReadOnlyList<ThingFilterExtraRow> rows)
        {
            rows = null;
            for (int i = 0; i < sources.Count; i++)
            {
                try
                {
                    IReadOnlyList<ThingFilterExtraRow> found = sources[i].RowsUnder(filter, def);
                    if (found != null && found.Count > 0)
                    {
                        rows = found;
                        return sources[i];
                    }
                }
                catch (Exception ex)
                {
                    ModLogger.LimitedError("ThingFilterRowSources.SourceFor", ex);
                }
            }
            return null;
        }
    }
}
