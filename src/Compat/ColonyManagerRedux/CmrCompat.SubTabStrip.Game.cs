using System;
using System.Collections.Generic;
using System.Reflection;

namespace RimWorldAccess
{
    internal static partial class CmrCompat
    {
        /// <summary>
        /// The Available/Current strip (<c>AvailableAndJobListTabs</c>) the Livestock and Production
        /// tabs draw above their lists, reached through each tab's private <c>Tabs</c> property.
        /// Switching rides the strip's own <c>ShowAvailable</c>/<c>ShowJobList</c>, the methods the
        /// tabs themselves call.
        /// </summary>
        internal static class SubTabStrip
        {
            private static readonly MethodInfo showAvailableMethod;
            private static readonly MethodInfo showJobListMethod;
            private static readonly bool ready;

            static SubTabStrip()
            {
                var surface = new ReflectionSurface("CmrCompat.SubTabStrip");
                Type stripType = surface.Type("ColonyManagerRedux.Managers.AvailableAndJobListTabs");
                showAvailableMethod = surface.Method(stripType, "ShowAvailable", Type.EmptyTypes);
                showJobListMethod = surface.Method(stripType, "ShowJobList", Type.EmptyTypes);
                ready = surface.Ready;
            }

            public static bool Ready
            {
                get { return ready; }
            }

            /// <summary>The tab's own strip property; null when the tab type declares none.</summary>
            public static MethodInfo BindStripGetter(ReflectionSurface surface, Type tabType)
            {
                PropertyInfo property = surface.Property(tabType, "Tabs");
                return property == null ? null : property.GetGetMethod(true);
            }

            /// <summary>Shows sub-tab 0 (Available) or 1 (Current) of the strip <paramref name="stripGetter"/> reads off <paramref name="tab"/>.</summary>
            public static void Show(MethodInfo stripGetter, object tab, int index)
            {
                MethodInfo show = index == 0 ? showAvailableMethod : index == 1 ? showJobListMethod : null;
                if (!ready || show == null || stripGetter == null || tab == null)
                {
                    return;
                }
                try
                {
                    object strip = stripGetter.Invoke(tab, null);
                    if (strip != null)
                    {
                        show.Invoke(strip, null);
                    }
                }
                catch (Exception ex)
                {
                    if (loggedFailures.Add(tab.GetType().Name))
                    {
                        ModLogger.Error("CmrCompat.SubTabStrip.Show failed: " + ex.Message);
                    }
                }
            }

            private static readonly HashSet<string> loggedFailures = new HashSet<string>();
        }
    }
}
