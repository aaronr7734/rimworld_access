using System;
using System.Collections.Generic;

namespace RimWorldAccess
{
    /// <summary>
    /// A button a mod draws into the Research window outside the project tree. The windowless
    /// research menu lists each one as a row above the tree.
    /// </summary>
    internal sealed class ResearchMenuExtraAction
    {
        internal readonly Func<string> Label;
        internal readonly Func<string> Tooltip;
        internal readonly Action Run;

        internal ResearchMenuExtraAction(Func<string> label, Func<string> tooltip, Action run)
        {
            Label = label;
            Tooltip = tooltip;
            Run = run;
        }
    }

    internal static class ResearchMenuExtraActions
    {
        private static readonly List<ResearchMenuExtraAction> actions = new List<ResearchMenuExtraAction>();

        internal static IReadOnlyList<ResearchMenuExtraAction> All => actions;

        internal static void Register(ResearchMenuExtraAction action)
        {
            actions.Add(action);
        }
    }
}
