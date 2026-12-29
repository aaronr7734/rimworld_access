using HarmonyLib;
using RimWorldAccess.Shell;

namespace RimWorldAccess
{
    /// <summary>
    /// Quartermaster: the gear planner tab and its three dialogs. Its lists draw only the rows on
    /// screen and none of its windows absorb input, so each gets a scope reading the mod's own lists.
    /// </summary>
    internal sealed class QmModule : CompatModule
    {
        public override string TargetPackageId => "slim.quartermaster";

        public override void Activate(Harmony harmony)
        {
            if (!QmCompat.Ready)
                return;

            ScopeForWindow.Register(QmCompat.MainWindowType, w => new QmMainScope(w));
            ScopeForWindow.Register(QmCompat.PresetEditorType, w => new QmPresetEditorScope(w));
            ScopeForWindow.Register(QmCompat.SetItemPickerType, w => new QmSetItemPickerScope(w));
            ScopeForWindow.Register(QmCompat.ExclusionManagerType, w => new QmExclusionScope(w));
            QmDrawPatch.Install(harmony);
        }
    }
}
