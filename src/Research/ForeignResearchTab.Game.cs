using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace RimWorldAccess
{
    /// <summary>
    /// A mod can swap the Research main button's window class for a screen of its own. When that
    /// window has a bespoke scope, every opener hands the player the real tab, where the scope
    /// takes over; any other replacement keeps the windowless research menu, which reads the
    /// research defs whatever window draws them. Checked on every open: mods swap the class back
    /// and forth at runtime.
    /// </summary>
    internal static class ForeignResearchTab
    {
        private static readonly List<Action<ResearchProjectDef>> projectSelectors = new List<Action<ResearchProjectDef>>();

        internal static bool Active
        {
            get
            {
                Type windowClass = MainButtonDefOf.Research?.tabWindowClass;
                return windowClass != null && !typeof(MainTabWindow_Research).IsAssignableFrom(windowClass)
                    && Shell.ScopeForWindow.HasFactoryFor(windowClass);
            }
        }

        /// <summary>Selects a project in the foreign window once the tab is open.</summary>
        internal static void RegisterProjectSelector(Action<ResearchProjectDef> selector)
        {
            projectSelectors.Add(selector);
        }

        /// <summary>The project being opened for while the tab opens, so a scope pushed on open defers its landing to the selector.</summary>
        internal static ResearchProjectDef OpeningFor { get; private set; }

        internal static void Open(ResearchProjectDef project)
        {
            OpeningFor = project;
            try
            {
                Shell.MainTabWindowLink.EnsureTabOpen(Shell.MainTabWindowLink.Research);
            }
            finally
            {
                OpeningFor = null;
            }
            if (project == null)
            {
                return;
            }
            foreach (Action<ResearchProjectDef> selector in projectSelectors)
            {
                try
                {
                    selector(project);
                }
                catch (Exception ex)
                {
                    ModLogger.LimitedError("ForeignResearchTab selector", ex);
                }
            }
        }
    }
}
