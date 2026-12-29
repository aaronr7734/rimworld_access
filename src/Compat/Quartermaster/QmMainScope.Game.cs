using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// Quartermaster's gear tab. Regions: the three views, the controls, the armor presets, the
    /// view's gear, the owned armor set, and the set's totals; what the current view does not draw
    /// is not reachable. Armor and weapons are tables, the buffs a tree of items under the stat they
    /// raise. Enter presses the button in the status cell and opens the
    /// material picker from the material cell. Anywhere else, like the bracket key, it opens a menu
    /// of all the row offers, so a stray press never queues work. The toolbar is the window's own
    /// text buttons.
    /// </summary>
    internal sealed partial class QmMainScope : QmScopeBase
    {
        private const int ViewsRegion = 0;
        private const int SettingsRegion = 1;
        private const int PresetsRegion = 2;
        private const int GearRegion = 3;
        private const int OnMapRegion = 4;
        private const int SummaryRegion = 5;

        private enum View { Armor, Weapons, Buffs }

        // The tab window outlives its scope, so the buff groups start folded once per window.
        private static Window foldedWindow;

        private readonly List<QmControl> views = new List<QmControl>();
        private readonly List<QmControl> settings = new List<QmControl>();
        private readonly List<QmControl> presets = new List<QmControl>();
        private readonly List<ScreenAction> actions = new List<ScreenAction>();
        private readonly SectionPrefixTracker sectionPrefix = new SectionPrefixTracker(trackSilentRows: true, speakFirstLanding: true);
        private readonly TreePanel buffs;
        private View view;
        private object lastRecommendations;
        private bool landed;

        public QmMainScope(Window window) : base(window)
        {
            buffs = CreatePanel();
            Claim(SharedMenuGrammar.Info, e => CursorGear()?.OpenInfoCard(), when: () => CursorGear() != null);
            Claim(ContextMenuActionId, e => OpenRowMenu(CursorGear()), when: () => CursorGear() != null);
            Claim(DeleteActionId, e => ConfirmHide(CursorGear()), when: () => CanHide(CursorGear()));
        }

        public override string Name => "quartermaster";

        private static QmMembers Main => QmCompat.Main;

        private bool Flag(string name)
        {
            return Main.Get<bool>(window, name);
        }

        protected override string ComposeOpenAnnouncement()
        {
            return QmCompat.Text("ModTitle");
        }

        /// <summary>The cursor opens on the view in use, or back on the item a Focus jump left from.</summary>
        public override void OnPush()
        {
            RefreshModel();
            if (!landed)
            {
                landed = true;
                if (!LandOnReturn())
                {
                    Model.MoveToRegion(ViewsRegion);
                    Model.CurrentRegion?.MoveTo((int)view);
                }
            }
            base.OnPush();
        }

        // ---- Model ----

        protected override int ContentRegionCount => 6;

        protected override string ContentRegionName(int region)
        {
            switch (region)
            {
                case ViewsRegion: return "RimWorldAccess.Compat.Quartermaster.Views".Translate();
                case SettingsRegion: return "RimWorldAccess.Compat.Quartermaster.Settings".Translate();
                case PresetsRegion: return "RimWorldAccess.Compat.Quartermaster.Presets".Translate();
                case GearRegion: return GearLabel();
                case OnMapRegion: return "RimWorldAccess.Compat.Quartermaster.OwnedSet".Translate();
                default: return "RimWorldAccess.Compat.Quartermaster.SetTotals".Translate();
            }
        }

        protected override bool ContentRegionAlwaysNavigable(int region)
        {
            switch (region)
            {
                case PresetsRegion: return view == View.Armor;
                case OnMapRegion: return onMap.Count > 0;
                case SummaryRegion: return summary.Count > 0;
                default: return true;
            }
        }

        protected override string ContentRegionEntryDetail(int region)
        {
            if (region == GearRegion && view == View.Buffs)
            {
                int all = QmCompat.ListOf(Main.Get<object>(window, "groupedUtility")).Count;
                int shown = buffs.Tree.Root.Children.Count;
                return shown == all ? QmCompat.Text("BuffTypes", all) : QmCompat.Text("BuffTypesFiltered", shown, all);
            }
            return region == SummaryRegion || region == GearRegion ? EnterSection(sectionPrefix, region) : null;
        }

        protected override List<QmControl> Controls(int region)
        {
            switch (region)
            {
                case ViewsRegion: return views;
                case SettingsRegion: return settings;
                case PresetsRegion: return presets;
                default: return null;
            }
        }

        protected override void RefreshContent()
        {
            view = View.Buffs;
            views.Clear();
            foreach (object group in QmCompat.ListOf(QmCompat.Evaluator.Get<object>(null, "Groups")))
            {
                object captured = group;
                if (QmCompat.Group.Get<bool>(group, "Enabled"))
                {
                    view = QmCompat.Group.Get<bool>(group, "IsArmorGroup") ? View.Armor
                        : QmCompat.Group.Get<bool>(group, "IsWeaponGroup") ? View.Weapons : View.Buffs;
                }
                string label = QmCompat.Group.Get<string>(group, "Label");
                views.Add(QmControl.Choice(label, null, ElementRole.Tab,
                    () => QmCompat.Group.Get<bool>(captured, "Enabled"), () => SelectView(captured), RingLabel(label)));
            }
            BuildGear();
            BuildSettings();
            BuildPresets();
            BuildSummary();
            base.RefreshContent();
        }

        /// <summary>What the list holds: an outfit for the chosen preset, or every item of the view.</summary>
        private string GearLabel()
        {
            if (view == View.Buffs)
                return "RimWorldAccess.Compat.Quartermaster.GearByBonus".Translate();
            if (view == View.Weapons || Flag("showUnavailable"))
                return ViewLabel();
            object preset = Main.Get<object>(window, "activePreset");
            return "RimWorldAccess.Compat.Quartermaster.SuggestedSet".Translate(
                preset != null ? QmCompat.Preset.Get<string>(preset, "Label") : QmCompat.Text("Standard"));
        }

        private string ViewLabel()
        {
            return QmCompat.Text(view == View.Armor ? "Group_Armor" : view == View.Weapons ? "Group_Weapons" : "Group_Buffs");
        }

        private void SelectView(object group)
        {
            Main.Call(window, "SelectView", group);
            sectionPrefix.Reset();
            RefreshModel();
            Model.Region(GearRegion).MoveTo(Model.Table(GearRegion) != null && gear.Count > 0 ? 1 : 0);
        }

        // ---- Controls ----

        private void BuildSettings()
        {
            settings.Clear();
            if (QmCompat.Wearer.Get<bool>(null, "HasChoices"))
            {
                settings.Add(new QmControl
                {
                    Describe = d =>
                    {
                        d.Label = QmCompat.Caption("Wearer");
                        d.Role = ElementRole.ComboBox;
                        d.Value = QmCompat.Wearer.Get<string>(null, "CurrentLabel");
                        d.Extras = QmCompat.Text("Tip_Wearer");
                    },
                    Activate = OpenWearerMenu,
                    OpensUi = true,
                    Ring = RingWidget(WidgetKind.Button, QmCompat.Wearer.Get<string>(null, "CurrentLabel")),
                });
            }
            // ApplyArmorCapInput ignores anything outside 1 to 2000, leaving the typed text in the box.
            settings.Add(QmControl.TextField(editSession, QmCompat.Caption("MaxArmor"), QmCompat.Text("Tip_MaxArmorModern"),
                () => Main.Get<string>(window, "_armorCapInput"), value => Main.Call(window, "ApplyArmorCapInput", value),
                RingWidget(WidgetKind.TextField, ""), AfterEdit,
                new TextFieldSpec(labelKey: null, minLength: 0, allowedChars: CharEdNumericEntry.DigitsOnly)));
            AddFlag("ShowCrafted", "showCrafted", "RebuildGroupedUtility");
            AddFlag("BestPossible", "showBestPossible", "OnBestPossibleChanged");
            AddFlag("ShowUnavailable", "showUnavailable", "OnShowUnavailableChanged");

            if (view == View.Armor)
            {
                int blend = Main.Get<object>(window, "activePreset") != null ? 1 : 0;
                settings.Add(QmControl.IntSlider(editSession, "RimWorldAccess.Compat.Quartermaster.MinCraftable".Translate(),
                    QmCompat.Text("Tip_MinCraftable"), 1, 100, () => QmCompat.Evaluator.Get<int>(null, "MinCraftCount"),
                    value =>
                    {
                        // MUTATION-C: mirrors DrawModernSliderRow's Min craftable slider, a static write then OnMaterialsChanged, inline in the draw.
                        QmCompat.Evaluator.Set(null, "MinCraftCount", value);
                        Main.Call(window, "OnMaterialsChanged", false);
                    },
                    RingWidget(WidgetKind.Slider, "", blend), AfterEdit));
                settings.Add(QmControl.IntSlider(editSession, "RimWorldAccess.Compat.Quartermaster.MaxPieces".Translate(),
                    QmCompat.Text("Tip_MaxPieces"), 1, 20, () => QmCompat.Evaluator.Get<int>(null, "MaxPieces"),
                    value =>
                    {
                        // MUTATION-C: mirrors DrawModernSliderRow's Max pieces slider, a static write then SoftRefresh, inline in the draw.
                        QmCompat.Evaluator.Set(null, "MaxPieces", value);
                        Main.Call(window, "SoftRefresh", false);
                    },
                    RingWidget(WidgetKind.Slider, "", blend + 1), AfterEdit));
                // The controls on the On the map header, drawn only with it.
                if (onMap.Count > 0)
                {
                    AddFlag("ShowTainted", "showTainted", "CaptureOwnedPool");
                    AddFlag("IncludeSelectedPawn", "includeSelectedPawnGear", "CaptureOwnedPool");
                    settings.Add(new QmControl
                    {
                        Describe = d =>
                        {
                            d.Label = QmCompat.Text("RefreshList");
                            d.Role = ElementRole.Button;
                            d.Extras = QmCompat.Text("Tip_RefreshList");
                        },
                        Activate = delegate
                        {
                            Main.Call(window, "CaptureOwnedPool");
                            TolkHelper.Speak("RimWorldAccess.Compat.Quartermaster.Refreshed".Loc());
                        },
                        OpensUi = true,
                        Ring = RingWidget(WidgetKind.Button, QmCompat.Text("RefreshList")),
                    });
                }
            }
            else if (view == View.Weapons)
            {
                object off = Main.Get<object>(window, "_wTypeOff");
                Type category = off.GetType().GetGenericArguments()[0];
                foreach (string name in new[] { "Melee", "Ranged", "Thrown", "Grenade", "Launcher" })
                    AddWeaponType(off, Enum.Parse(category, name));
                foreach (string name in new[] { "Close", "Short", "Medium", "Long" })
                    AddScoreBand(name);
            }
            else
            {
                settings.Add(QmControl.TextField(editSession, QmCompat.Caption("Filter"), QmCompat.Text("Tip_BuffSearch"),
                    () => Main.Get<string>(window, "_buffSearch"), SetBuffSearch, RingWidget(WidgetKind.TextField, "", 1), AfterEdit));
            }
        }

        private void AddFlag(string key, string field, string changed)
        {
            string label = QmCompat.Text(key);
            settings.Add(QmControl.Check(label, QmCompat.Text("Tip_" + key), () => Flag(field), () => ToggleFlag(field, changed), RingLabel(label)));
        }

        private void ToggleFlag(string field, string changed)
        {
            // MUTATION-C: mirrors the tick buttons of DrawModernTitleRow and DrawOwnedHeader, a flag flip then the named method, inline in the draw.
            Main.Set(window, field, !Flag(field));
            Main.Call(window, changed);
        }

        private void AddWeaponType(object off, object category)
        {
            string name = category.ToString();
            string suffix = name == "Thrown" ? "Throwing" : name == "Grenade" ? "Grenades" : name == "Launcher" ? "Launchers" : name;
            string label = QmCompat.Text("WType_" + suffix);
            Type set = off.GetType();
            object[] args = { category };
            Func<bool> shown = () => !(bool)set.GetMethod("Contains").Invoke(off, args);
            // MUTATION-C: mirrors DrawWeaponTypeFilterRow's add to and remove from _wTypeOff, inline in the draw.
            settings.Add(QmControl.Check(label, QmCompat.Text("Tip_WType" + suffix), shown,
                () => set.GetMethod(shown() ? "Add" : "Remove").Invoke(off, args), RingLabel(label)));
        }

        private void AddScoreBand(string name)
        {
            string field = "scoreBand" + (name == "Close" ? "Touch" : name);
            string label = QmCompat.Text("Band_" + name);
            Func<object> store = () => QmCompat.Mod.Get<object>(null, "Settings");
            settings.Add(QmControl.Check("RimWorldAccess.Compat.Quartermaster.ScoreAt".Translate(label),
                QmCompat.Text("Tip_ScoreBand", QmCompat.Text("BandDesc_" + name)),
                () => QmCompat.Settings.Get<bool>(store(), field),
                delegate
                {
                    bool on = QmCompat.Settings.Get<bool>(store(), field);
                    int chosen = new[] { "scoreBandTouch", "scoreBandShort", "scoreBandMedium", "scoreBandLong" }
                        .Count(f => QmCompat.Settings.Get<bool>(store(), f));
                    if (on && chosen <= 1)
                    {
                        Messages.Message(CompatText.ModText("QM_Msg_OneScoreRange"), MessageTypeDefOf.RejectInput, historical: false);
                        return;
                    }
                    // MUTATION-C: mirrors DrawScoreBandToggles.BandBtn, its last-range refusal above included; a local function inside the draw.
                    QmCompat.Settings.Set(store(), field, !on);
                    QmCompat.Mod.Call(null, "Save");
                    Main.Call(window, "ReapplyWeaponScoreBands");
                },
                RingLabel(label)));
        }

        private void SetBuffSearch(string value)
        {
            // MUTATION-C: mirrors DrawBuffSearchRow's Widgets.TextField write-back to _buffSearch.
            Main.Set(window, "_buffSearch", value ?? "");
            if (!value.NullOrEmpty())
                BuffFolds().Clear();
        }

        private void OpenWearerMenu()
        {
            // The options DrawWearerSelector's button builds inline.
            var options = new List<FloatMenuOption>
            {
                new FloatMenuOption(QmCompat.Text("Wearer_AnyAdult"), () => Main.Call(window, "SetWearer", new object[] { null })),
            };
            foreach (object profile in QmCompat.ListOf(QmCompat.Wearer.Call(null, "BuildProfiles", Find.CurrentMap)))
            {
                object captured = profile;
                options.Add(new FloatMenuOption(QmCompat.Profile.Get<string>(profile, "MenuLabel"), () => Main.Call(window, "SetWearer", captured)));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void BuildPresets()
        {
            presets.Clear();
            if (view != View.Armor)
                return;
            object active = Main.Get<object>(window, "activePreset");
            string standard = QmCompat.Text("Standard");
            presets.Add(QmControl.Choice(standard, null, ElementRole.RadioButton,
                () => Main.Get<object>(window, "activePreset") == null, () => SelectPreset(null), RingWidget(WidgetKind.Button, standard)));
            foreach (object preset in QmCompat.ListOf(QmCompat.Presets.Get<object>(null, "Presets")))
            {
                object captured = preset;
                string label = QmCompat.Preset.Get<string>(preset, "Label");
                string tip = !QmCompat.Preset.Get<bool>(preset, "NudistSafe") ? null
                    : QmCompat.Text(QmCompat.Preset.Get<bool>(preset, "NudistStrict") ? "Tip_NudistPresetStrict" : "Tip_NudistPreset");
                presets.Add(QmControl.Choice(label, tip, ElementRole.RadioButton,
                    () => Main.Get<object>(window, "activePreset") == captured, () => SelectPreset(captured), RingWidget(WidgetKind.Button, label)));
            }
            if (active != null)
                presets.Add(BlendSlider(active));
        }

        private void SelectPreset(object preset)
        {
            // MUTATION-C: mirrors DrawPresetChips' Standard and preset buttons, inline in the draw.
            Main.Set(window, "activePreset", preset);
            if (preset != null)
            {
                Main.Call(window, "ApplyPresetFromCache", preset);
            }
            else
            {
                // MUTATION-C: mirrors the Standard button in DrawPresetChips.
                Main.Set(window, "presetSet", null);
                Main.Call(window, "RecomputeOwnedViews");
            }
            SetScroll(GearRegion, Vector2.zero);
        }

        private QmControl BlendSlider(object preset)
        {
            Func<float> get = () => QmCompat.Preset.Get<float>(preset, "Slider");
            return new QmControl
            {
                Describe = d =>
                {
                    int armor = Mathf.RoundToInt((1f - get()) * 100f);
                    d.Label = "RimWorldAccess.Compat.Quartermaster.Blend".Translate();
                    d.Role = ElementRole.Slider;
                    d.Value = "RimWorldAccess.Compat.Quartermaster.BlendValue".Translate(armor, 100 - armor);
                    d.AtMinimum = get() <= 0f;
                    d.AtMaximum = get() >= 1f;
                    d.Extras = QmCompat.Text("Tip_BlendSlider");
                },
                Adjust = direction =>
                {
                    // MUTATION-C: mirrors DrawModernSliderRow's blend slider, a field write then ApplyPresetFromCache, inline in the draw.
                    QmCompat.Preset.Set(preset, "Slider", SliderStep.Stepped(get(), direction, 0f, 1f, -1f));
                    Main.Call(window, "ApplyPresetFromCache", preset);
                },
                Ring = RingWidget(WidgetKind.Slider, ""),
            };
        }

        // ---- Toolbar: the window's own buttons, clicked where it draws them ----

        private string CraftAllLabel => CompatText.ModArgs("QM_CraftAll", QmCompat.Evaluator.Get<int>(null, "MinCraftCount"));

        private bool AnyCraftable => gear.Any(row => row.Gear != null && !row.Gear.Owned && row.Gear.Available);

        private static string CountedLabel(string key, int count)
        {
            return count > 0 ? CompatText.ModArgs("QM_" + key + "N", count) : CompatText.ModText("QM_" + key);
        }

        private string ToolbarTip(string label)
        {
            if (label == CompatText.ModText("QM_Refresh")) return QmCompat.Text("Tip_Refresh");
            if (label == CountedLabel("Exclusions", QmCompat.HiddenGear.Get<int>(null, "Count"))) return QmCompat.Text("Tip_ExclusionsShort");
            if (label == CompatText.ModText("QM_Options")) return QmCompat.Text("Tip_Options");
            if (view != View.Armor) return null;
            if (label == CompatText.ModText("QM_AddCustom")) return QmCompat.Text("Tip_AddCustom");
            if (label == CountedLabel("AddSetItem", QmCompat.Pins.Get<int>(null, "Count"))) return QmCompat.Text("Tip_AddSetItem");
            if (label == CompatText.ModText("QM_CreatePolicy")) return QmCompat.Text("Tip_CreatePolicy");
            object preset = Main.Get<object>(window, "activePreset");
            if (preset != null && label == CompatText.ModText("QM_EditPreset"))
                return QmCompat.Text("Tip_EditPresetActive", QmCompat.Preset.Get<string>(preset, "Label"));
            if (label == CraftAllLabel && AnyCraftable)
            {
                return QmCompat.Text("Tip_CraftAll", QmCompat.Evaluator.Get<int>(null, "MinCraftCount"),
                    gear.Count(row => !row.Gear.Owned && row.Gear.Available));
            }
            return null;
        }

        protected override bool KeepCapturedButton(string rawLabel)
        {
            return ToolbarTip(rawLabel) != null;
        }

        protected override string CapturedButtonTip(int captureIndex, string rawLabel)
        {
            return ToolbarTip(rawLabel);
        }

        /// <summary>The two buttons the window draws dimmed and inert, and Close, which it has no button for.</summary>
        protected override IReadOnlyList<ScreenAction> DeclaredActions
        {
            get
            {
                actions.Clear();
                if (view == View.Armor)
                {
                    if (Main.Get<object>(window, "activePreset") == null)
                        actions.Add(new ScreenAction(QmCompat.Text("EditPreset"), null, disabled: true, disabledReason: QmCompat.Text("Tip_EditPresetNone")));
                    if (!Flag("showUnavailable") && !AnyCraftable)
                        actions.Add(new ScreenAction(CraftAllLabel, null, disabled: true, disabledReason: QmCompat.Text("Tip_CraftAllNone")));
                }
                actions.Add(new ScreenAction("CloseButton".Translate(), () => window.Close()));
                return actions;
            }
        }

        /// <summary>Refresh rebuilds the recommendations without a word of its own.</summary>
        protected override void OnCapturedButtonPass()
        {
            object current = Main.Get<object>(window, "allRecommendations");
            if (!ReferenceEquals(current, lastRecommendations))
            {
                lastRecommendations = current;
                RefreshModel();
                TolkHelper.Speak("RimWorldAccess.Compat.Quartermaster.Refreshed".Loc());
            }
        }

        public override void OnFocus()
        {
            NoteRecommendations();
            base.OnFocus();
        }

        /// <summary>Rebuilds a control here caused are its own answer, not a refresh to report.</summary>
        private void NoteRecommendations()
        {
            lastRecommendations = Main.Get<object>(window, "allRecommendations");
        }
    }
}
