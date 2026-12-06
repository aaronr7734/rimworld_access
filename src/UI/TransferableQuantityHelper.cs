using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimWorldAccess
{
    /// <summary>
    /// Helper for inline quantity adjustment of TransferableOneWay items.
    /// Used by caravan formation, caravan splitting, and transport pod loading screens.
    /// </summary>
    public static class TransferableQuantityHelper
    {
        /// <summary>
        /// Gets the appropriate label for a transferable.
        /// For grouped pawns (animals with MaxCount > 1), uses PawnLabelHelper.
        /// For other items, uses the standard LabelCap.
        /// </summary>
        private static string GetTransferableLabel(TransferableOneWay transferable)
        {
            if (transferable == null)
                return "";

            // Check if this is a grouped pawn (multiple animals in one transferable)
            if (transferable.AnyThing is Pawn pawn && transferable.MaxCount > 1)
            {
                return PawnLabelHelper.BuildGroupedPawnLabel(pawn, transferable.MaxCount);
            }

            return transferable.LabelCap.StripTags();
        }

        /// <summary>
        /// Adjusts the quantity of a transferable by a delta amount.
        /// </summary>
        public static void AdjustQuantity(Func<TransferableOneWay> getTransferable, int delta, Action onChanged)
        {
            TransferableOneWay transferable = getTransferable?.Invoke();
            if (transferable == null)
                return;

            int currentQty = transferable.CountToTransfer;
            int newQty = Mathf.Clamp(currentQty + delta, 0, transferable.MaxCount);

            if (newQty == currentQty)
            {
                NumericStepperHelper.SpeakBoundary(delta);
                return;
            }

            transferable.AdjustTo(newQty);
            onChanged?.Invoke();

            // Announce the new quantity
            string itemName = GetTransferableLabel(transferable);
            TolkHelper.Speak("RimWorldAccess.UI.Transferable.QuantitySpoken".Loc(newQty, itemName));
        }

        /// <summary>
        /// Sets the quantity of a transferable to its maximum.
        /// </summary>
        public static void SetToMax(Func<TransferableOneWay> getTransferable, Action onChanged)
        {
            TransferableOneWay transferable = getTransferable?.Invoke();
            if (transferable == null)
                return;

            int maxQty = transferable.MaxCount;

            if (transferable.CountToTransfer == maxQty)
            {
                MenuHelper.SpeakAlreadyAtEdge(MenuHelper.EdgeDirection.Maximum);
                return;
            }

            transferable.AdjustTo(maxQty);
            onChanged?.Invoke();

            string itemName = GetTransferableLabel(transferable);
            float itemMass = transferable.AnyThing?.GetStatValue(RimWorld.StatDefOf.Mass)
                ?? transferable.ThingDef?.BaseMass ?? 0f;
            float totalMass = maxQty * itemMass;
            string massStr = totalMass > 0
                ? "RimWorldAccess.UI.Transferable.MassSuffix".Translate(totalMass.ToString("F1")).ToString()
                : "";
            TolkHelper.Speak("RimWorldAccess.UI.Transferable.MaxLine".Loc(maxQty, itemName, massStr));
        }

        /// <summary>
        /// Sets the quantity of a transferable to zero.
        /// </summary>
        public static void SetToZero(Func<TransferableOneWay> getTransferable, Action onChanged)
        {
            TransferableOneWay transferable = getTransferable?.Invoke();
            if (transferable == null)
                return;

            if (transferable.CountToTransfer == 0)
            {
                MenuHelper.SpeakAlreadyAtEdge(MenuHelper.EdgeDirection.Zero);
                return;
            }

            transferable.AdjustTo(0);
            onChanged?.Invoke();

            string itemName = GetTransferableLabel(transferable);
            TolkHelper.Speak("RimWorldAccess.UI.Transferable.QuantitySpoken".Loc(0, itemName));
        }
    }
}
