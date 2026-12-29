using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using RimWorld;
using RimWorldAccess.Shell;
using Verse;

namespace RimWorldAccess
{
    /// <summary>
    /// Reflection surface for Quartermaster. Its recommendations, presets and candidates stay boxed;
    /// the scopes read them by member name through these tables and act through the mod's own methods.
    /// </summary>
    internal static class QmCompat
    {
        public static readonly bool Ready;

        /// <summary>The gear tab, <c>MainTabWindow_BestArmor</c>.</summary>
        public static readonly QmMembers Main;
        public static readonly QmMembers Editor;
        public static readonly QmMembers Picker;
        public static readonly QmMembers Exclusions;

        public static readonly QmMembers Armor;
        public static readonly QmMembers Weapon;
        public static readonly QmMembers Buff;
        public static readonly QmMembers Evaluator;
        public static readonly QmMembers StatGroup;
        public static readonly QmMembers Group;
        public static readonly QmMembers Preset;
        public static readonly QmMembers Presets;
        public static readonly QmMembers Wearer;
        public static readonly QmMembers Profile;
        public static readonly QmMembers Pins;
        public static readonly QmMembers HiddenGear;
        public static readonly QmMembers HiddenMaterials;
        public static readonly QmMembers Mod;
        public static readonly QmMembers Settings;
        public static readonly QmMembers Texts;
        public static readonly QmMembers Slots;
        public static readonly QmMembers Candidate;
        public static readonly QmMembers Material;

        public static Type MainWindowType => Main.Type;
        public static Type PresetEditorType => Editor.Type;
        public static Type SetItemPickerType => Picker.Type;
        public static Type ExclusionManagerType => Exclusions.Type;

        static QmCompat()
        {
            var surface = new ReflectionSurface("Quartermaster");
            const string ns = "Quartermaster.";

            Armor = new QmMembers(surface, ns + "ArmorRecommendation", new[]
            {
                "ArmorDef", "Recipe", "ExistingThing", "IsForbidden", "IsTainted", "MaterialPicked", "VariantOf",
                "StuffDef", "SharpRating", "BluntRating", "HeatRating", "UserExcluded", "IsFullyAvailable", "BlockReason",
            });
            Weapon = new QmMembers(surface, ns + "WeaponRecommendation", new[]
            {
                "WeaponDef", "Recipe", "ExistingThing", "IsForbidden", "IsPersona", "InstanceCount", "IsRanged", "StuffDef",
            });
            Buff = new QmMembers(surface, ns + "BuffItem", new[] { "Apparel", "Weapon", "Value" });
            Evaluator = new QmMembers(surface, ns + "ArmorEvaluator",
                new[] { "ArmorCap", "MinCraftCount", "MaxPieces", "Groups" },
                new[] { "MaxCraftableCount", "TryCraftBill", "BandReachable" });
            Group = new QmMembers(surface, ns + "StatGroup", new[] { "Label", "Enabled", "IsArmorGroup", "IsWeaponGroup" });
            StatGroup = new QmMembers(surface, ns + "MainTabWindow_BestArmor+StatDisplayGroup", new[] { "Name", "ColumnHint", "Stats" });
            Preset = new QmMembers(surface, ns + "PresetCategory", new[] { "Label", "Slider", "NudistSafe", "NudistStrict" });
            Presets = new QmMembers(surface, ns + "CustomPresetManager", new[] { "Presets" });
            Wearer = new QmMembers(surface, ns + "WearerFilter", new[] { "Current", "HasChoices", "CurrentLabel" }, new[] { "BuildProfiles", "Fits" });
            Profile = new QmMembers(surface, ns + "WearerProfile", new[] { "MenuLabel" });
            Pins = new QmMembers(surface, ns + "EnforcementManager", new[] { "Count" }, new[] { "Unenforce", "SetEnforced" });
            Pins.Overload(surface, "IsEnforced", "IsEnforced", typeof(ThingDef));
            HiddenGear = new QmMembers(surface, ns + "ExclusionManager", new[] { "Count" }, new[] { "Exclude", "Include" });
            HiddenMaterials = new QmMembers(surface, ns + "MaterialExclusionManager", new[] { "Count" }, new[] { "SetExcluded" });
            Mod = new QmMembers(surface, ns + "QuartermasterMod", new[] { "Settings" }, new[] { "Save" });
            Settings = new QmMembers(surface, ns + "QuartermasterSettings",
                new[] { "scoreBandTouch", "scoreBandShort", "scoreBandMedium", "scoreBandLong" });
            Texts = new QmMembers(surface, ns + "QMText", new string[0], new[] { "BodySection" });
            Slots = new QmMembers(surface, ns + "SlotSearch", new string[0], new[] { "Matches" });
            Candidate = new QmMembers(surface, ns + "ExclusionCandidate", new[] { "Def", "DisplayLabel", "SlotSummary", "KeyStatLabel", "ReasonSummary" });
            Material = new QmMembers(surface, ns + "MaterialCandidate", new[] { "Def", "DisplayLabel", "ValueLabel" });

            Main = new QmMembers(surface, ns + "MainTabWindow_BestArmor", new[]
            {
                "allRecommendations", "activePreset", "presetSet", "ownedArmorSet", "CurrentArmorSet",
                "showTainted", "showCrafted", "includeSelectedPawnGear", "showUnavailable", "showBestPossible",
                "groupedUtility", "scrollPos", "_summaryScroll", "_presetRowScroll", "_armorCapInput", "_scannedMap",
                "_rowSectionMap", "_rowSectionsCache", "_wSections", "_wSortCol", "_wSortDesc", "_wTypeOff",
                "_buffSearch", "_buffCollapsed", "WeaponColumns",
            }, new[]
            {
                "SelectView", "SetWearer", "OnShowUnavailableChanged", "OnBestPossibleChanged", "RebuildGroupedUtility",
                "CaptureOwnedPool", "ApplyArmorCapInput", "ApplyPresetFromCache", "RecomputeOwnedViews", "OnMaterialsChanged",
                "SoftRefresh", "HardRefresh", "ReapplyWeaponScoreBands", "FilteredBuffGroups", "EnsureArmorRowLayout",
                "EnsureWeaponRowLayout", "FormatWeaponCell", "OpenMaterialMenu", "OpenInfoCard", "SetCraftableFor",
                "WeaponBuffStats", "BuildTooltip", "BuildWeaponTableTooltip", "GetBodyPartArmorTotals", "BuildStatDisplayGroups",
                "GetCombinedStats", "SetShortfalls", "BandDistance",
                "DrawRows", "DrawBodyDiagram", "DrawStatBonuses", "DrawPresetSubTabs",
            });
            foreach (QmMembers rec in new[] { Armor, Weapon })
            {
                string suffix = rec == Armor ? ".Armor" : ".Weapon";
                foreach (string name in new[] { "IsAvailableForDisplay", "BlockReasonForDisplay", "StuffForDisplay" })
                    Main.Overload(surface, name + suffix, name, rec.Type);
            }

            Editor = new QmMembers(surface, ns + "Dialog_BuffPresetEditor",
                new[] { "_original", "_name", "_nudist", "_nudistStrict", "_catalog", "_selected", "_scroll" }, new[] { "StatLabel" });
            Picker = new QmMembers(surface, ns + "Dialog_SetItemPicker",
                new[] { "SectionKeys", "Pool", "_section", "_search", "_pinnedOnly", "_scroll" }, new[] { "PinnedIn", "DrawList" });
            Exclusions = new QmMembers(surface, ns + "Dialog_ExclusionManager", new[]
            {
                "_view", "_search", "_filter", "_grouping", "_leftScroll", "_rightScroll", "_leftCollapsed", "_rightCollapsed",
                "_leftSections", "_rightSections", "_matLeftSections", "_matRightSections", "_leftShown", "_matLeftShown",
            }, new[] { "EnsureView", "ClearCollapse", "CollapseAll", "ApplyToCategory", "ApplyToMaterialCategory", "DrawCandidateList", "DrawMaterialList" });

            Ready = surface.Ready;
        }

        /// <summary>One element of a tuple the mod builds over its own types.</summary>
        public static T Item<T>(object tuple, int index)
        {
            return ((ITuple)tuple)[index] is T value ? value : default(T);
        }

        public static List<object> ListOf(object list)
        {
            return list is IEnumerable items ? items.Cast<object>().ToList() : new List<object>();
        }

        public static string Text(string key)
        {
            return CompatText.Flatten(CompatText.ModText("QM_" + key));
        }

        public static string Text(string key, params NamedArgument[] args)
        {
            return CompatText.Flatten(CompatText.ModArgs("QM_" + key, args));
        }

        /// <summary>A caption the mod draws in capitals ("SHARP") or with a colon ("Search:"), as an ordinary label.</summary>
        public static string Caption(string key)
        {
            return CompatText.ModText("QM_" + key).TrimEnd(':', '：', ' ').ToLower().CapitalizeFirst();
        }

        public static bool IsPinned(ThingDef def)
        {
            return Pins.Call<bool>(null, "IsEnforced", def);
        }

        public static void OpenInfoCard(ThingDef def, ThingDef stuff, Thing existing)
        {
            Main.Call(null, "OpenInfoCard", def, stuff, existing);
        }
    }
}
