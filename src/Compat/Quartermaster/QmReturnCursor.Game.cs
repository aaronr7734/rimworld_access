using RimWorld;
using Verse;

namespace RimWorldAccess
{
    /// <summary>Where the gear tab's cursor was when Focus jumped to an item on the map.</summary>
    internal sealed class QmReturnCursor
    {
        public int Region;
        public int Column;
        public Thing Thing;
        public StatDef Stat;
    }
}
