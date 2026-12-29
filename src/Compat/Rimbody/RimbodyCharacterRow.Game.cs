using System;
using RimWorldAccess.Shell;
using Verse;

namespace RimWorldAccess
{
    /// <summary>
    /// Rows for the icon Rimbody draws on the character card, shown under the icon's own gate: on
    /// the Character tab right after the name, and under each pawn of the starting pawns page.
    /// </summary>
    internal static class RimbodyCharacterRow
    {
        public static void AddRow(InspectionTreeItem categoryItem, object obj)
        {
            Pawn pawn = InspectionTreeBuilder.GetPawnFromThing(obj);
            if (!RimbodyCompat.HasPhysique(pawn))
                return;

            InspectionTreeItem row = InspectNodeFactory.ActionRow(categoryItem,
                CompatText.ModText("RimbodyTooltip"), pawn, () => OpenWindow(pawn));
            if (categoryItem.Children.Count > 1)
            {
                categoryItem.Children.Remove(row);
                categoryItem.Children.Insert(1, row);
            }
        }

        public static void AddStartingPawnRow(Pawn pawn, int pawnIndex, InspectionTreeItem pawnNode)
        {
            if (RimbodyCompat.HasPhysique(pawn))
                StartingPawnHelper.AddExtensionLeaf(pawnNode, CompatText.ModText("RimbodyTooltip"), pawnIndex, () => OpenWindow(pawn));
        }

        private static void OpenWindow(Pawn pawn)
        {
            try
            {
                RimbodyCompat.OpenWindow(pawn);
            }
            catch (Exception ex)
            {
                ModLogger.LimitedError("Rimbody body info window", ex);
            }
        }
    }
}
