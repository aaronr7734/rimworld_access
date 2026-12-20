using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorldAccess.Shell;
using Verse;
using Verse.Sound;

namespace RimWorldAccess
{
    /// <summary>
    /// Semi Random Research (the P-Fork Continued line): its research tab replaces vanilla's
    /// window, so it gets its own scope (<see cref="SrrResearchScope"/>). While the player has
    /// switched to the vanilla tree instead, the windowless research menu honors the mod's Start
    /// button rules and lists the button the mod adds to return to its own screen. The snooze
    /// confirmation and the settings page draw ordinary widgets the generic reader covers.
    /// </summary>
    internal sealed class SrrModule : CompatModule
    {
        public override string TargetPackageId => SrrCompat.PackageId;

        public override bool ShouldActivate =>
            ModsConfig.IsActive(TargetPackageId)
            || AccessTools.TypeByName("CM_Semi_Random_Research.MainTabWindow_NextResearch") != null;

        public override void Activate(Harmony harmony)
        {
            if (!SrrCompat.Ready)
            {
                return;
            }
            ScopeForWindow.Register(SrrCompat.WindowType, w => new SrrResearchScope(w));
            SrrDrawPatch.Install(harmony);
            ForeignResearchTab.RegisterProjectSelector(delegate (ResearchProjectDef project)
            {
                SrrCompat.SelectProjectExternal(project);
                FocusStackLookup.TopmostOfType<SrrResearchScope>()?.FollowExternalSelection();
            });
            ResearchStartGate.Override(SrrCompat.IsCurrentForButton, SrrCompat.CanSelectNormalResearchNow);
            ResearchLockedReasonProviders.Register(delegate (ResearchProjectDef project, List<string> reasons)
            {
                if (SrrCompat.AddsActiveReason(project))
                {
                    reasons.Insert(0, CompatText.ModText("CM_Semi_Random_Research_Active"));
                }
            });
            ResearchMenuExtraActions.Register(new ResearchMenuExtraAction(
                () => CompatText.ModText("CM_Semi_Random_Research_OpenSemiRandom"),
                null,
                delegate
                {
                    SoundDefOf.ResearchStart.PlayOneShotOnCamera();
                    SrrCompat.SwitchToSemiRandom(Find.WindowStack.WindowOfType<MainTabWindow_Research>());
                }));
        }
    }
}
