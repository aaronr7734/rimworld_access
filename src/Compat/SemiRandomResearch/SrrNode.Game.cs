using Verse;

namespace RimWorldAccess.Shell
{
    /// <summary>One row of <see cref="SrrResearchScope"/>'s trees: a card, a stat under the current project, a heading, or an action.</summary>
    internal sealed class SrrNode
    {
        internal readonly SrrNodeKind Kind;
        internal readonly ResearchProjectDef Project;
        internal readonly int Tick;
        internal readonly int Index;
        internal readonly object RectKey;

        internal SrrNode(SrrNodeKind kind, ResearchProjectDef project = null, int tick = 0, int index = 0, object rectKey = null)
        {
            Kind = kind;
            Project = project;
            Tick = tick;
            Index = index;
            RectKey = rectKey ?? project;
        }

        internal bool IsCard
        {
            get
            {
                return Kind == SrrNodeKind.ActiveCard || Kind == SrrNodeKind.OfferCard || Kind == SrrNodeKind.HistoryCard
                    || Kind == SrrNodeKind.SnoozedCard || Kind == SrrNodeKind.BlockedCard;
            }
        }
    }
}
