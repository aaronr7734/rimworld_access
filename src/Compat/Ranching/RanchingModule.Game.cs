using HarmonyLib;

namespace RimWorldAccess
{
    internal sealed class RanchingModule : CompatModule
    {
        public override string TargetPackageId => "vanillaexpanded.ranching";

        public override void Activate(Harmony harmony)
        {
            RanchingPenAnimalRows.Register(harmony);
            CompatRegistration.GizmoHandler("VanillaRanchingExpanded.Gizmo_AnimalTroughNutrition",
                t => new RanchingTroughSliderHandler());
        }
    }
}
