using HarmonyLib;
using RimWorldAccess.Shell;
using UnityEngine;

namespace RimWorldAccess
{
    /// <summary>
    /// Records where Quartermaster's windows draw their lists and set totals, so the focus ring
    /// follows the cursor and its row scrolls into view. Read-only: nothing here touches input.
    /// </summary>
    internal static class QmDrawPatch
    {
        public static void Install(Harmony harmony)
        {
            Prefix(harmony, QmCompat.Main, "DrawRows", nameof(Rows));
            Prefix(harmony, QmCompat.Main, "DrawBodyDiagram", nameof(Diagram));
            Prefix(harmony, QmCompat.Main, "DrawStatBonuses", nameof(Bonuses));
            Prefix(harmony, QmCompat.Main, "DrawPresetSubTabs", nameof(PresetStrip));
            Prefix(harmony, QmCompat.Picker, "DrawList", nameof(PickerList));
            Prefix(harmony, QmCompat.Exclusions, "DrawCandidateList", nameof(ExclusionPanel));
            Prefix(harmony, QmCompat.Exclusions, "DrawMaterialList", nameof(ExclusionPanel));
            harmony.Patch(AccessTools.Method(QmCompat.PresetEditorType, "DoWindowContents"),
                prefix: new HarmonyMethod(typeof(QmDrawPatch), nameof(EditorContents)));
        }

        private static void Prefix(Harmony harmony, QmMembers members, string method, string prefix)
        {
            harmony.Patch(members.Method(method), prefix: new HarmonyMethod(typeof(QmDrawPatch), prefix));
        }

        private static void Rows(Rect __0)
        {
            FocusStackLookup.TopmostOfType<QmMainScope>()?.RecordRows(__0);
        }

        private static void Diagram(Rect __0)
        {
            FocusStackLookup.TopmostOfType<QmMainScope>()?.RecordSummary(diagram: true, rect: __0);
        }

        private static void Bonuses(Rect __0)
        {
            FocusStackLookup.TopmostOfType<QmMainScope>()?.RecordSummary(diagram: false, rect: __0);
        }

        private static void PresetStrip(Rect __0)
        {
            FocusStackLookup.TopmostOfType<QmMainScope>()?.RecordPresetStrip(__0);
        }

        private static void PickerList(Rect __0)
        {
            FocusStackLookup.TopmostOfType<QmSetItemPickerScope>()?.RecordItems(__0);
        }

        private static void ExclusionPanel(Rect __0, bool excluding)
        {
            FocusStackLookup.TopmostOfType<QmExclusionScope>()?.RecordPanel(excluding, __0);
        }

        private static void EditorContents(Rect __0)
        {
            FocusStackLookup.TopmostOfType<QmPresetEditorScope>()?.RecordContents(__0);
        }
    }
}
