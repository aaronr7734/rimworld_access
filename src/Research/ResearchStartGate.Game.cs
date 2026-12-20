using System;
using RimWorld;
using Verse;

namespace RimWorldAccess
{
    /// <summary>
    /// The two checks behind the Research window's Start button, which a mod may replace inside
    /// <c>MainTabWindow_Research.DrawStartButton</c>: whether the project shows as the current one
    /// (offering Stop) and whether it may be started. The windowless detail view mirrors that
    /// button, so it asks here instead of calling vanilla's checks directly.
    /// </summary>
    internal static class ResearchStartGate
    {
        private static Func<ResearchProjectDef, bool> isCurrentOverride;
        private static Func<ResearchProjectDef, bool> canStartOverride;

        internal static void Override(Func<ResearchProjectDef, bool> isCurrent, Func<ResearchProjectDef, bool> canStart)
        {
            isCurrentOverride = isCurrent;
            canStartOverride = canStart;
        }

        internal static bool ShowsAsCurrent(ResearchProjectDef project)
        {
            if (isCurrentOverride != null)
            {
                try
                {
                    return isCurrentOverride(project);
                }
                catch (Exception ex)
                {
                    ModLogger.LimitedError("ResearchStartGate current override", ex);
                }
            }
            return Find.ResearchManager.IsCurrentProject(project);
        }

        internal static bool CanStart(ResearchProjectDef project)
        {
            if (canStartOverride != null)
            {
                try
                {
                    return canStartOverride(project);
                }
                catch (Exception ex)
                {
                    ModLogger.LimitedError("ResearchStartGate start override", ex);
                }
            }
            return project.CanStartNow;
        }
    }
}
