using System;
using System.Collections.Generic;
using System.Reflection;

namespace RimWorldAccess
{
    internal static partial class CmrCompat
    {
        /// <summary>
        /// Colony Manager Redux's Power tab and its job's two <c>History</c> instances, overall and
        /// trading (<see cref="Shell.CmrPowerDetails"/>). Every history read and write goes through
        /// <see cref="History"/>; this block only finds the tab and the two histories.
        /// </summary>
        internal static class Power
        {
            private static readonly Type tabType;
            private static readonly FieldInfo tradingHistoryField;
            private static readonly bool ready;

            static Power()
            {
                var surface = new ReflectionSurface("CmrCompat.Power");
                tabType = surface.Type("ColonyManagerRedux.Managers.ManagerTab_Power");
                Type jobType = surface.Type("ColonyManagerRedux.Managers.ManagerJob_Power");
                tradingHistoryField = surface.Field(jobType, "tradingHistory");
                ready = surface.Ready && History.Ready;
            }

            /// <summary>True when the Power tab's own members and the shared history surface resolved.</summary>
            public static bool Ready
            {
                get { return ready; }
            }

            /// <summary>Whether this tab is the mod's Power tab, by the type resolved above.</summary>
            public static bool HandlesTab(object tab)
            {
                return ready && tab != null && tabType.IsInstanceOfType(tab);
            }

            /// <summary>The job's trading (consumption/production) history.</summary>
            public static object TradingHistory(object job)
            {
                if (!ready || job == null)
                {
                    return null;
                }
                try
                {
                    return tradingHistoryField.GetValue(job);
                }
                catch (Exception ex)
                {
                    if (loggedFailures.Add("TradingHistory"))
                    {
                        ModLogger.Error("CmrCompat.Power.TradingHistory failed: " + ex.Message);
                    }
                    return null;
                }
            }

            /// <summary>The job's overall history, from its own history comp.</summary>
            public static object OverallHistory(object job)
            {
                return ready ? History.JobHistory(job) : null;
            }

            private static readonly HashSet<string> loggedFailures = new HashSet<string>();
        }
    }
}
