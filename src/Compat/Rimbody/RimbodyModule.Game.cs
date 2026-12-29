using HarmonyLib;
using RimWorldAccess.Shell;

namespace RimWorldAccess
{
    /// <summary>
    /// Rimbody. Its body info window, opened by an icon on the character card, holds each pawn's
    /// muscle and fat goals; the icon gets a row wherever the card is read,
    /// and the window a scope.
    /// </summary>
    internal sealed class RimbodyModule : CompatModule
    {
        public override string TargetPackageId => "Maux36.Rimbody";

        public override void Activate(Harmony harmony)
        {
            if (!RimbodyCompat.Ready)
                return;

            ScopeForWindow.Register(RimbodyCompat.WindowType, w => new RimbodyInfoScope(w));
            InspectNodeRegistry.RegisterCategoryExtender("Character", RimbodyCharacterRow.AddRow);
            StartingPawnHelper.RegisterCategoryExtender(RimbodyCharacterRow.AddStartingPawnRow);
        }
    }
}
