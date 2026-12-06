using Verse;

namespace RimWorldAccess
{
    /// <summary>
    /// The animal trough's nutrition slider. Its bar already reads in nutrition on a 0 to 100
    /// scale, so the generic readout's percent would only repeat the same number.
    /// </summary>
    internal sealed class RanchingTroughSliderHandler : GizmoHandlerBase
    {
        public override bool TryGetSliderAdapter(Gizmo gizmo, out GizmoSliderAdapter adapter)
        {
            adapter = SliderGizmoHandler.BuildBaseAdapter(gizmo);
            if (adapter == null)
            {
                return false;
            }
            adapter.DescribeValue = _ => GizmoHandlerRegistry.TryResolveStatus(gizmo, out string barLabel)
                ? "RimWorldAccess.Compat.Ranching.TroughTarget".Translate(barLabel).ToString()
                : null;
            return true;
        }
    }
}
