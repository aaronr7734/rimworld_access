using HarmonyLib;

namespace RimWorldAccess
{
    internal sealed class PersonalityPlusModule : CompatModule
    {
        public override string TargetPackageId => "Side1iner.PersonalityPlus";

        public override void Activate(Harmony harmony)
        {
            PersonalityPlusCharacterRow.Register();
        }
    }
}
