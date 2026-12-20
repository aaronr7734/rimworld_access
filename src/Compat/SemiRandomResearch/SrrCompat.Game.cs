using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using RimWorldAccess.Shell;
using Verse;
using Verse.Sound;

namespace RimWorldAccess
{
    /// <summary>
    /// Semi Random Research's reflection surface: its research tab window
    /// (<c>MainTabWindow_NextResearch</c>), the world components behind it, and its settings.
    /// Everything spoken is read from the window's own cached lists and text builders, and every
    /// action calls the window's own handler where one exists.
    /// </summary>
    internal static class SrrCompat
    {
        internal const string PackageId = "cruesoe.semirandompfork.continued"; // l10n-exempt: package id

        internal static readonly Type WindowType;
        private static readonly Type trackerType;
        private static readonly Type snoozeTrackerType;
        private static readonly Type settingsType;
        private static readonly Type modType;
        private static readonly Type switcherType;
        private static readonly Type utilityType;
        private static readonly Type compatibilityType;
        private static readonly Type tabCompatibilityType;
        private static readonly Type timingStatType;
        private static readonly Type footerModeType;

        // Window state.
        private static readonly FieldInfo selectedProjectField;
        private static readonly FieldInfo showingHistoryField;
        private static readonly FieldInfo showingSnoozedField;
        private static readonly FieldInfo activeProjectsField;
        private static readonly FieldInfo standardGroupsField;
        private static readonly FieldInfo anomalyBasicField;
        private static readonly FieldInfo anomalyAdvancedField;
        private static readonly FieldInfo gravshipField;
        private static readonly FieldInfo otherGroupsField;
        private static readonly FieldInfo worldTechField;
        private static readonly FieldInfo timingsField;
        private static readonly FieldInfo footerModeField;
        private static readonly FieldInfo relatedHistoryField;
        private static readonly FieldInfo trackerField;
        private static readonly FieldInfo settingsInTitleField;
        private static readonly FieldInfo techLevelStatsField;
        private static readonly FieldInfo graphSamplesField;
        private static readonly FieldInfo graphAverageField;
        private static readonly FieldInfo requiredProgressField;
        private static readonly FieldInfo leftScrollOutHeightField;
        private static readonly FieldInfo historyOutHeightField;
        private static readonly FieldInfo snoozedOutHeightField;
        private static readonly FieldInfo timingLabelField;
        private static readonly FieldInfo timingValueField;
        private static readonly FieldInfo timingTipField;
        private static readonly FieldInfo progressTechLevelsField;
        private static readonly FieldInfo progressTechLevelsWithAnimalField;
        private static readonly FieldInfo historyProjectField;
        private static readonly FieldInfo historyTickField;
        internal static readonly AccessTools.FieldRef<object, ResearchProjectDef> SelectedProjectRef;
        internal static readonly AccessTools.FieldRef<object, bool> BrowsingRelatedRef;
        internal static readonly AccessTools.FieldRef<object, int> CanStartNowTickRef;
        private static readonly AccessTools.FieldRef<object, bool> techLevelStatsStaleRef;
        internal static readonly AccessTools.FieldRef<object, Vector2> LeftScrollRef;
        internal static readonly AccessTools.FieldRef<object, Vector2> RightScrollRef;
        internal static readonly AccessTools.FieldRef<object, Vector2> HistoryScrollRef;
        internal static readonly AccessTools.FieldRef<object, Vector2> SnoozedScrollRef;

        // Window handlers and text builders.
        private static readonly MethodInfo startSelectedProject;
        private static readonly MethodInfo snoozeOffer;
        private static readonly MethodInfo openHistory;
        private static readonly MethodInfo openSnoozed;
        private static readonly MethodInfo closeHistory;
        private static readonly MethodInfo selectRelatedProject;
        private static readonly MethodInfo returnToPreviousRelated;
        private static readonly MethodInfo invalidateLeftColumn;
        private static readonly MethodInfo rebuildLeftColumnLists;
        private static readonly MethodInfo refreshCanStartNow;
        private static readonly MethodInfo copyAvailableProjects;
        private static readonly MethodInfo warmSelectedUnlocks;
        private static readonly MethodInfo recacheMatchingBench;
        private static readonly MethodInfo costText;
        private static readonly MethodInfo percentText;
        private static readonly MethodInfo durationText;
        private static readonly MethodInfo nodeTechTag;
        private static readonly MethodInfo dependentTooltip;
        private static readonly MethodInfo eraTooltip;
        private static readonly MethodInfo unifiedTooltip;
        private static readonly MethodInfo sumAllTechLevels;
        private static readonly MethodInfo progressionCoreProgress;
        private static readonly MethodInfo refreshTimings;
        private static readonly MethodInfo formatCompletedAgo;
        private static readonly MethodInfo safeLabel;
        private static readonly MethodInfo findModByPackageId;
        private static readonly MethodInfo colorAndGroupGetter;
        private static readonly MethodInfo vfeTribalsGetter;
        private static readonly MethodInfo progressionCoreGetter;
        private static readonly MethodInfo genesisGetter;
        private static readonly MethodInfo inflationInstalledGetter;
        private static readonly MethodInfo totalInstalledGetter;
        private static readonly MethodInfo pacingInstalledGetter;

        // Draw methods the focus-ring patch brackets.
        internal static readonly MethodInfo DoWindowContents;
        internal static readonly MethodInfo DrawResearchButton;
        internal static readonly MethodInfo DrawResearchRateUI;
        internal static readonly MethodInfo DrawTimings;
        internal static readonly MethodInfo DrawHistoryCard;
        internal static readonly MethodInfo DrawSnoozedCard;
        internal static readonly MethodInfo DrawBlockedBySnoozeCard;
        internal static readonly MethodInfo DrawTechLevelProgress;
        internal static readonly MethodInfo DrawTechLevelText;
        internal static readonly MethodInfo DrawLeftColumnFooter;
        internal static readonly MethodInfo DrawHistoryFooter;
        internal static readonly MethodInfo DrawFooterIconButton;
        internal static readonly MethodInfo DrawHistoryToggleButton;
        internal static readonly MethodInfo DrawAutoPickToggle;
        internal static readonly MethodInfo DrawAutoOpenToggle;
        internal static readonly MethodInfo DrawRightColumn;
        internal static readonly MethodInfo DrawPrereqRow;
        internal static readonly MethodInfo DrawDependentResearchRow;
        internal static readonly MethodInfo DrawUnlockTile;
        internal static readonly MethodInfo DrawDefLink;

        // Tracker, snooze tracker, settings, switcher.
        private static readonly MethodInfo canReroll;
        private static readonly MethodInfo reroll;
        private static readonly MethodInfo trackerIsPaused;
        private static readonly MethodInfo pauseResearch;
        private static readonly MethodInfo resumeResearch;
        private static readonly MethodInfo setCurrentByKey;
        private static readonly MethodInfo forceAutoCheck;
        private static readonly MethodInfo peekAvailable;
        private static readonly MethodInfo completedHistoryGetter;
        private static readonly MethodInfo currentProjectsGetter;
        private static readonly MethodInfo categoryKey;
        private static readonly MethodInfo snoozingEnabledGetter;
        private static readonly MethodInfo snoozeTrackerGet;
        private static readonly MethodInfo getSnoozed;
        private static readonly MethodInfo getBlockedBySnooze;
        private static readonly MethodInfo unsnooze;
        private static readonly MethodInfo snoozedPrerequisites;
        private static readonly FieldInfo settingsStaticField;
        private static readonly MethodInfo modInstanceGetter;
        private static readonly MethodInfo saveSettingsOnly;
        private static readonly FieldInfo autoPickField;
        private static readonly FieldInfo autoOpenField;
        private static readonly FieldInfo manualRerollField;
        private static readonly FieldInfo allowSwitchingField;
        private static readonly FieldInfo showGraphField;
        private static readonly MethodInfo switchToPreferredTree;
        private static readonly MethodInfo switchToSemiRandom;
        private static readonly MethodInfo effectivePreferredTree;
        private static readonly MethodInfo isTreeAvailable;
        private static readonly MethodInfo nodeResearchInstalledGetter;
        private static readonly MethodInfo canSelectNormalResearch;
        private static readonly MethodInfo isCurrentForButton;
        private static readonly MethodInfo controllingSelectionGetter;
        private static readonly MethodInfo isCommissionProject;
        private static readonly MethodInfo selectProjectExternal;
        private static readonly MethodInfo formatRate;
        private static readonly MethodInfo hidesCost;
        private static readonly MethodInfo hidesCostsGetter;
        private static readonly FieldInfo unlocksField;
        private static readonly FieldInfo unlocksProjectField;
        private static readonly FieldInfo matchingBenchField;
        private static readonly MethodInfo dependentResearch;
        private static readonly MethodInfo showsAsDependent;
        private static readonly MethodInfo otherUnfinishedPrerequisites;
        private static readonly MethodInfo colonistsHaveBench;
        private static readonly FieldInfo currentOffersField;
        private static readonly object manualRerollNone;
        private static readonly object treeNodeResearch;
        private static readonly object modeFinished;
        private static readonly object modeInProgress;
        private static readonly object modeCanStart;
        private static readonly object modeLocked;

        internal static readonly bool Ready;

        static SrrCompat()
        {
            var s = new ReflectionSurface("SemiRandomResearch");
            WindowType = s.Type("CM_Semi_Random_Research.MainTabWindow_NextResearch");
            trackerType = s.Type("CM_Semi_Random_Research.ResearchTracker");
            snoozeTrackerType = s.Type("CM_Semi_Random_Research.ResearchSnoozeTracker");
            settingsType = s.Type("CM_Semi_Random_Research.SemiRandomResearchSettings");
            modType = s.Type("CM_Semi_Random_Research.SemiRandomResearchMod");
            switcherType = s.Type("CM_Semi_Random_Research.ResearchTabWindowSwitcher");
            utilityType = s.Type("CM_Semi_Random_Research.SemiRandomResearchUtility");
            compatibilityType = s.Type("CM_Semi_Random_Research.Compatibility");
            tabCompatibilityType = s.Type("CM_Semi_Random_Research.ResearchTabCompatibility");
            Type historyEntryType = s.Type("CM_Semi_Random_Research.ResearchHistoryEntry");
            Type manualRerollType = s.Type("CM_Semi_Random_Research.ManualReroll");
            Type preferredTreeType = s.Type("CM_Semi_Random_Research.PreferredResearchTree");
            timingStatType = s.Supplied("MainTabWindow_NextResearch.TimingStat",
                WindowType?.GetNestedType("TimingStat", BindingFlags.NonPublic));
            footerModeType = s.Supplied("MainTabWindow_NextResearch.FooterStartMode",
                WindowType?.GetNestedType("FooterStartMode", BindingFlags.NonPublic));
            Type rpd = typeof(ResearchProjectDef);
            Type rpdList = typeof(List<ResearchProjectDef>);

            selectedProjectField = s.Field(WindowType, "selectedProject");
            showingHistoryField = s.Field(WindowType, "showingHistory");
            showingSnoozedField = s.Field(WindowType, "showingSnoozed");
            activeProjectsField = s.Field(WindowType, "cachedActiveProjects");
            standardGroupsField = s.Field(WindowType, "cachedStandardGroups");
            anomalyBasicField = s.Field(WindowType, "cachedAnomalyBasic");
            anomalyAdvancedField = s.Field(WindowType, "cachedAnomalyAdvanced");
            gravshipField = s.Field(WindowType, "cachedGravshipProjects");
            otherGroupsField = s.Field(WindowType, "cachedOtherGroups");
            worldTechField = s.Field(WindowType, "cachedWorldTech");
            timingsField = s.Field(WindowType, "timings");
            footerModeField = s.Field(WindowType, "cachedFooterStartMode");
            relatedHistoryField = s.Field(WindowType, "relatedProjectHistory");
            trackerField = s.Field(WindowType, "cachedTracker");
            settingsInTitleField = s.Field(WindowType, "settingsInTitle");
            techLevelStatsField = s.Field(WindowType, "cachedTechLevelStats");
            graphSamplesField = s.Field(WindowType, "cachedGraphSamples");
            graphAverageField = s.Field(WindowType, "cachedGraphAverage");
            requiredProgressField = s.Field(WindowType, "cachedRequiredProgress");
            leftScrollOutHeightField = s.Field(WindowType, "leftScrollOutHeight");
            historyOutHeightField = s.Field(WindowType, "historyOutHeight");
            snoozedOutHeightField = s.Field(WindowType, "snoozedOutHeight");
            progressTechLevelsField = s.Field(WindowType, "ProgressTechLevels");
            progressTechLevelsWithAnimalField = s.Field(WindowType, "ProgressTechLevelsWithAnimal");
            historyProjectField = s.Field(historyEntryType, "project");
            historyTickField = s.Field(historyEntryType, "tick");
            timingLabelField = s.Field(timingStatType, "Label");
            timingValueField = s.Field(timingStatType, "Value");
            timingTipField = s.Field(timingStatType, "Tip");
            FieldInfo browsingField = s.Field(WindowType, "browsingRelatedProject");
            FieldInfo canStartTickField = s.Field(WindowType, "cachedCanStartNowTick");
            FieldInfo leftScrollField = s.Field(WindowType, "leftScrollPosition");
            FieldInfo rightScrollField = s.Field(WindowType, "rightScrollPosition");
            FieldInfo historyScrollField = s.Field(WindowType, "historyScrollPosition");
            FieldInfo snoozedScrollField = s.Field(WindowType, "snoozedScrollPosition");

            startSelectedProject = s.Method(WindowType, "StartSelectedProject", new[] { trackerType });
            snoozeOffer = s.Method(WindowType, "SnoozeOffer", new[] { rpd });
            openHistory = s.Method(WindowType, "OpenHistory", Type.EmptyTypes);
            openSnoozed = s.Method(WindowType, "OpenSnoozed", Type.EmptyTypes);
            closeHistory = s.Method(WindowType, "CloseHistory", Type.EmptyTypes);
            selectRelatedProject = s.Method(WindowType, "SelectRelatedProject", new[] { rpd });
            returnToPreviousRelated = s.Method(WindowType, "ReturnToPreviousRelatedProject", Type.EmptyTypes);
            invalidateLeftColumn = s.Method(WindowType, "InvalidateLeftColumnCache", Type.EmptyTypes);
            rebuildLeftColumnLists = s.Method(WindowType, "RebuildLeftColumnLists", new[] { trackerType });
            refreshCanStartNow = s.Method(WindowType, "RefreshCanStartNow", new[] { typeof(int) });
            copyAvailableProjects = s.Method(WindowType, "CopyAvailableProjects", new[] { rpdList });
            warmSelectedUnlocks = s.Method(WindowType, "WarmSelectedUnlocks", Type.EmptyTypes);
            recacheMatchingBench = s.Method(WindowType, "RecacheMatchingBenchIfNeeded", Type.EmptyTypes);
            costText = s.Method(WindowType, "GetProjectCostText", new[] { rpd });
            percentText = s.Method(WindowType, "GetProjectPercentText", new[] { rpd });
            durationText = s.Method(WindowType, "GetProjectDurationText", new[] { rpd });
            nodeTechTag = s.Method(WindowType, "GetNodeTechTag", new[] { rpd });
            dependentTooltip = s.Method(WindowType, "GetDependentResearchTooltip", new[] { rpd });
            eraTooltip = s.Method(WindowType, "BuildEraTooltip", new[] { typeof(TechLevel) });
            unifiedTooltip = s.Method(WindowType, "BuildUnifiedTooltip", Type.EmptyTypes);
            sumAllTechLevels = s.Method(WindowType, "SumAllTechLevels", new[]
            {
                typeof(int).MakeByRefType(), typeof(int).MakeByRefType(),
                typeof(float).MakeByRefType(), typeof(float).MakeByRefType(),
            });
            progressionCoreProgress = s.Method(WindowType, "ProgressionCoreProgress", new[]
            {
                typeof(TechLevel), typeof(int).MakeByRefType(), typeof(int).MakeByRefType(),
            });
            refreshTimings = s.Method(WindowType, "RefreshTimings", Type.EmptyTypes);
            formatCompletedAgo = s.Method(WindowType, "FormatCompletedAgo", new[] { typeof(int) });
            safeLabel = s.Method(WindowType, "SafeLabel", new[] { rpd });
            findModByPackageId = s.Method(WindowType, "FindModByPackageId", new[] { typeof(string) });
            colorAndGroupGetter = s.Property(WindowType, "ColorAndGroupByTechLevel")?.GetGetMethod(true);
            vfeTribalsGetter = s.Property(WindowType, "VfeTribalsActive")?.GetGetMethod(true);
            progressionCoreGetter = s.Property(WindowType, "ProgressionCoreActive")?.GetGetMethod(true);
            genesisGetter = s.Property(WindowType, "GenesisActive")?.GetGetMethod(true);
            inflationInstalledGetter = s.Property(WindowType, "ResearchInflationInstalled")?.GetGetMethod(true);
            totalInstalledGetter = s.Property(WindowType, "ResearchTotalInstalled")?.GetGetMethod(true);
            pacingInstalledGetter = s.Property(WindowType, "PacingManagerInstalled")?.GetGetMethod(true);

            DoWindowContents = s.Method(WindowType, "DoWindowContents", new[] { typeof(Rect) });
            DrawResearchButton = s.Method(WindowType, "DrawResearchButton", new[] { typeof(Rect).MakeByRefType(), rpd, typeof(float) });
            DrawResearchRateUI = s.Method(WindowType, "DrawResearchRateUI", new[] { typeof(Rect), rpd, typeof(bool), typeof(float) });
            DrawTimings = s.Method(WindowType, "DrawTimings", new[] { typeof(Rect) });
            DrawHistoryCard = s.Method(WindowType, "DrawHistoryCard", new[] { typeof(Rect), historyEntryType, typeof(float) });
            DrawSnoozedCard = s.Method(WindowType, "DrawSnoozedCard", new[] { typeof(Rect), rpd, snoozeTrackerType });
            DrawBlockedBySnoozeCard = s.Method(WindowType, "DrawBlockedBySnoozeCard", new[] { typeof(Rect), rpd, snoozeTrackerType });
            DrawTechLevelProgress = s.Method(WindowType, "DrawTechLevelProgress", new[] { typeof(Rect) });
            DrawTechLevelText = s.Method(WindowType, "DrawTechLevelText", new[] { typeof(Rect), typeof(string), typeof(TechLevel) });
            DrawLeftColumnFooter = s.Method(WindowType, "DrawLeftColumnFooter", new[]
            {
                typeof(Rect), trackerType, typeof(float), typeof(float), typeof(float), typeof(float), typeof(float),
            });
            DrawHistoryFooter = s.Method(WindowType, "DrawHistoryFooter", new[] { typeof(Rect), typeof(float), typeof(float), typeof(float) });
            DrawFooterIconButton = s.Method(WindowType, "DrawFooterIconButton", new[]
            {
                typeof(Rect), typeof(Texture2D), typeof(string), typeof(string), typeof(Action),
            });
            DrawHistoryToggleButton = s.Method(WindowType, "DrawHistoryToggleButton", new[] { typeof(Rect) });
            DrawAutoPickToggle = s.Method(WindowType, "DrawAutoPickToggle", new[] { typeof(Rect) });
            DrawAutoOpenToggle = s.Method(WindowType, "DrawAutoOpenToggle", new[] { typeof(Rect) });
            DrawRightColumn = s.Method(WindowType, "DrawRightColumn", new[] { typeof(Rect) });
            DrawPrereqRow = s.Method(WindowType, "DrawPrereqRow", new[] { rpd, typeof(Rect).MakeByRefType() });
            DrawDependentResearchRow = s.Method(WindowType, "DrawDependentResearchRow", new[] { rpd, rpd, typeof(Rect).MakeByRefType() });
            DrawUnlockTile = s.Method(WindowType, "DrawUnlockTile", new[] { typeof(Rect), typeof(Def), typeof(Color) });
            DrawDefLink = s.Method(WindowType, "DrawDefLink", new[] { typeof(Rect), typeof(Def), typeof(string), typeof(float) });

            canReroll = s.Method(trackerType, "CanReroll", Type.EmptyTypes);
            reroll = s.Method(trackerType, "Reroll", Type.EmptyTypes);
            trackerIsPaused = s.Method(trackerType, "IsProjectPaused", new[] { rpd });
            pauseResearch = s.Method(trackerType, "PauseResearch", new[] { rpd });
            resumeResearch = s.Method(trackerType, "ResumeResearch", new[] { rpd });
            setCurrentByKey = s.Method(trackerType, "SetCurrentProjectByKey", new[] { rpd, typeof(string) });
            forceAutoCheck = s.Method(trackerType, "ForceAutoReseachCheckNextTick", Type.EmptyTypes);
            peekAvailable = s.Method(trackerType, "PeekAvailableProjects", Type.EmptyTypes);
            completedHistoryGetter = s.Property(trackerType, "CompletedHistory")?.GetGetMethod();
            currentProjectsGetter = s.Property(trackerType, "CurrentProject")?.GetGetMethod();
            categoryKey = s.Method(trackerType, "GetCategoryKey", new[] { rpd });
            snoozingEnabledGetter = s.Property(snoozeTrackerType, "SnoozingEnabled")?.GetGetMethod();
            snoozeTrackerGet = s.Method(snoozeTrackerType, "Get", Type.EmptyTypes);
            getSnoozed = s.Method(snoozeTrackerType, "GetSnoozedProjects", new[] { rpdList });
            getBlockedBySnooze = s.Method(snoozeTrackerType, "GetBlockedBySnooze", new[] { rpdList });
            unsnooze = s.Method(snoozeTrackerType, "Unsnooze", new[] { rpd });
            snoozedPrerequisites = s.Method(snoozeTrackerType, "SnoozedPrerequisites", new[] { rpd });
            settingsStaticField = s.Field(modType, "settings");
            modInstanceGetter = s.Property(modType, "Instance")?.GetGetMethod();
            saveSettingsOnly = s.Method(modType, "SaveSettingsOnly", Type.EmptyTypes);
            autoPickField = s.Field(settingsType, "autoPickNextResearch");
            autoOpenField = s.Field(settingsType, "autoOpenOnCompletion");
            manualRerollField = s.Field(settingsType, "allowManualReroll");
            allowSwitchingField = s.Field(settingsType, "allowSwitchingResearch");
            showGraphField = s.Field(settingsType, "showResearchRateGraph");
            switchToPreferredTree = s.Method(switcherType, "SwitchToPreferredTree", new[] { typeof(Window) });
            switchToSemiRandom = s.Method(switcherType, "SwitchToSemiRandomResearch", new[] { typeof(Window) });
            effectivePreferredTree = s.Method(switcherType, "GetEffectivePreferredTree", Type.EmptyTypes);
            isTreeAvailable = s.Method(switcherType, "IsTreeAvailable", new[] { preferredTreeType });
            nodeResearchInstalledGetter = s.Property(switcherType, "NodeResearchInstalled")?.GetGetMethod();
            canSelectNormalResearch = s.Method(utilityType, "CanSelectNormalResearchNow", new[] { rpd });
            isCurrentForButton = s.Method(utilityType, "IsCurrentProject", new[] { rpd });
            controllingSelectionGetter = s.Property(utilityType, "IsControllingResearchSelection")?.GetGetMethod();
            isCommissionProject = s.Method(compatibilityType, "IsCommissionProject", new[] { rpd });
            selectProjectExternal = s.Method(tabCompatibilityType, "SelectProject", new[] { rpd });
            formatRate = s.Method(s.Type("CM_Semi_Random_Research.ResearchRateTracker"), "FormatRate", new[] { typeof(float) });
            unlocksField = s.Field(WindowType, "cachedSelectedUnlocks");
            unlocksProjectField = s.Field(WindowType, "cachedUnlocksProject");
            matchingBenchField = s.Field(WindowType, "cachedMatchingBench");
            dependentResearch = s.Method(WindowType, "GetDependentResearch", new[] { rpd });
            showsAsDependent = s.Method(WindowType, "ShowsAsDependent", new[] { rpd });
            otherUnfinishedPrerequisites = s.Method(WindowType, "GetOtherUnfinishedPrerequisites", new[] { rpd, rpd });
            Type researchLevels = s.Type("CM_Semi_Random_Research.ResearchLevels");
            hidesCost = s.Method(researchLevels, "HidesCost", new[] { rpd });
            hidesCostsGetter = s.Property(researchLevels, "HidesCosts")?.GetGetMethod();
            colonistsHaveBench = s.Property(WindowType, "ColonistsHaveResearchBench")?.GetGetMethod(true);
            currentOffersField = s.Field(WindowType, "currentAvailableProjects");
            manualRerollNone = s.EnumValue(manualRerollType, "None");
            treeNodeResearch = s.EnumValue(preferredTreeType, "NodeResearch");
            modeFinished = s.EnumValue(footerModeType, "Finished");
            modeInProgress = s.EnumValue(footerModeType, "InProgress");
            modeCanStart = s.EnumValue(footerModeType, "CanStart");
            modeLocked = s.EnumValue(footerModeType, "Locked");

            if (WindowType != null)
            {
                SelectedProjectRef = FieldRef<ResearchProjectDef>(selectedProjectField);
                BrowsingRelatedRef = FieldRef<bool>(browsingField);
                CanStartNowTickRef = FieldRef<int>(canStartTickField);
                techLevelStatsStaleRef = FieldRef<bool>(s.Field(WindowType, "techLevelStatsStale"));
                LeftScrollRef = FieldRef<Vector2>(leftScrollField);
                RightScrollRef = FieldRef<Vector2>(rightScrollField);
                HistoryScrollRef = FieldRef<Vector2>(historyScrollField);
                SnoozedScrollRef = FieldRef<Vector2>(snoozedScrollField);
            }
            Ready = s.Ready;
        }

        private static AccessTools.FieldRef<object, T> FieldRef<T>(FieldInfo field)
        {
            return field != null ? AccessTools.FieldRefAccess<object, T>(field) : null;
        }

        // ------------------------------------------------------------------
        // Footer start-button mode (MainTabWindow_NextResearch.FooterStartMode).
        // ------------------------------------------------------------------

        internal enum StartMode { Empty, Finished, InProgress, CanStart, Locked }

        internal static StartMode FooterMode(Window w)
        {
            object mode = footerModeField?.GetValue(w);
            if (mode == null)
            {
                return StartMode.Empty;
            }
            if (mode.Equals(modeFinished)) return StartMode.Finished;
            if (mode.Equals(modeInProgress)) return StartMode.InProgress;
            if (mode.Equals(modeCanStart)) return StartMode.CanStart;
            if (mode.Equals(modeLocked)) return StartMode.Locked;
            return StartMode.Empty;
        }

        // ------------------------------------------------------------------
        // Window reads.
        // ------------------------------------------------------------------

        internal static ResearchProjectDef Selected(Window w) => SelectedProjectRef(w);

        internal static bool ShowingHistory(Window w) => Guarded.FieldOf(showingHistoryField, w, "SRR showingHistory", false);

        internal static bool ShowingSnoozed(Window w) => Guarded.FieldOf(showingSnoozedField, w, "SRR showingSnoozed", false);

        internal static bool SettingsInTitle(Window w) => Guarded.FieldOf(settingsInTitleField, w, "SRR settingsInTitle", false);

        internal static List<ResearchProjectDef> ActiveProjects(Window w) => ProjectList(activeProjectsField, w);

        internal static List<ResearchProjectDef> AnomalyBasic(Window w) => ProjectList(anomalyBasicField, w);

        internal static List<ResearchProjectDef> AnomalyAdvanced(Window w) => ProjectList(anomalyAdvancedField, w);

        internal static List<ResearchProjectDef> Gravship(Window w) => ProjectList(gravshipField, w);

        private static List<ResearchProjectDef> ProjectList(FieldInfo field, Window w)
        {
            return Guarded.FieldOf<List<ResearchProjectDef>>(field, w, "SRR project list") ?? new List<ResearchProjectDef>();
        }

        internal static List<Pair<TechLevel, List<ResearchProjectDef>>> StandardGroups(Window w)
        {
            return Guarded.FieldOf<List<Pair<TechLevel, List<ResearchProjectDef>>>>(standardGroupsField, w, "SRR standard groups")
                ?? new List<Pair<TechLevel, List<ResearchProjectDef>>>();
        }

        internal static List<Pair<KnowledgeCategoryDef, List<ResearchProjectDef>>> OtherGroups(Window w)
        {
            return Guarded.FieldOf<List<Pair<KnowledgeCategoryDef, List<ResearchProjectDef>>>>(otherGroupsField, w, "SRR other groups")
                ?? new List<Pair<KnowledgeCategoryDef, List<ResearchProjectDef>>>();
        }

        internal static TechLevel WorldTech(Window w) => Guarded.FieldOf(worldTechField, w, "SRR world tech", TechLevel.Undefined);

        internal static int RelatedHistoryCount(Window w)
        {
            return Guarded.FieldOf<ICollection>(relatedHistoryField, w, "SRR related history")?.Count ?? 0;
        }

        internal static ResearchProjectDef RelatedHistoryTop(Window w)
        {
            var stack = Guarded.FieldOf<Stack<ResearchProjectDef>>(relatedHistoryField, w, "SRR related history");
            return stack != null && stack.Count > 0 ? stack.Peek() : null;
        }

        internal static object Tracker(Window w) => trackerField?.GetValue(w);

        internal static float LeftScrollOutHeight(Window w) => Guarded.FieldOf(leftScrollOutHeightField, w, "SRR left out height", 0f);

        internal static float HistoryOutHeight(Window w) => Guarded.FieldOf(historyOutHeightField, w, "SRR history out height", 0f);

        internal static float SnoozedOutHeight(Window w) => Guarded.FieldOf(snoozedOutHeightField, w, "SRR snoozed out height", 0f);

        /// <summary>The (completed, total) project counts behind one era's progress segment.</summary>
        internal static bool TechLevelCounts(Window w, TechLevel level, out int completed, out int total)
        {
            completed = 0;
            total = 0;
            var stats = Guarded.FieldOf<ValueTuple<int, int, float, float>[]>(techLevelStatsField, w, "SRR tech stats");
            int i = (int)level;
            if (stats == null || i < 0 || i >= stats.Length)
            {
                return false;
            }
            completed = stats[i].Item1;
            total = stats[i].Item2;
            return true;
        }

        /// <summary>The eras the header bar draws, in drawing order.</summary>
        internal static TechLevel[] ProgressTechLevels()
        {
            bool vfe = Guarded.Get(vfeTribalsGetter, null, "SRR VfeTribalsActive", false);
            return Guarded.FieldOf<TechLevel[]>(vfe ? progressTechLevelsWithAnimalField : progressTechLevelsField, null, "SRR progress levels")
                ?? new TechLevel[0];
        }

        internal static bool ColorAndGroupByTechLevel() => Guarded.Get(colorAndGroupGetter, null, "SRR ColorAndGroupByTechLevel", true);

        internal static string EraTooltip(Window w, TechLevel level)
        {
            return Guarded.Call(eraTooltip, w, "SRR BuildEraTooltip", level) as string;
        }

        internal static string UnifiedTooltip(Window w) => Guarded.Call(unifiedTooltip, w, "SRR BuildUnifiedTooltip") as string;

        internal static void SumAllTechLevels(Window w, out int completed, out int total)
        {
            completed = 0;
            total = 0;
            if (sumAllTechLevels == null)
            {
                return;
            }
            object[] args = { 0, 0, 0f, 0f };
            try
            {
                sumAllTechLevels.Invoke(w, args);
                completed = (int)args[0];
                total = (int)args[1];
            }
            catch (Exception ex)
            {
                ModLogger.LimitedError("SRR SumAllTechLevels", ex);
            }
        }

        /// <summary>
        /// The caption under the current era's marker, or null where the bar draws none: shown only
        /// with Progression: Core and neither Node Research nor Genesis (DrawTechLevelProgress).
        /// </summary>
        internal static string AdvanceCaption(Window w, TechLevel level)
        {
            if (Faction.OfPlayer?.def.techLevel != level
                || !Guarded.Get(progressionCoreGetter, null, "SRR ProgressionCoreActive", false)
                || Guarded.Get(genesisGetter, null, "SRR GenesisActive", false)
                || Guarded.Get(nodeResearchInstalledGetter, null, "SRR NodeResearchInstalled", false))
            {
                return null;
            }
            object[] args = { level, 0, 0 };
            object progress = Guarded.Call(progressionCoreProgress, w, "SRR ProgressionCoreProgress", args);
            float required = Guarded.FieldOf(requiredProgressField, w, "SRR required progress", 1f);
            if (!(progress is float p))
            {
                return null;
            }
            return CompatText.ModText(p >= required
                ? "CM_Semi_Random_Research_ReadyToAdvance"
                : "CM_Semi_Random_Research_AdvanceTechLevel");
        }

        internal struct Timing
        {
            public string Label;
            public string Value;
            public string Tip;
        }

        internal static List<Timing> Timings(Window w)
        {
            Guarded.Call(refreshTimings, w, "SRR RefreshTimings");
            var result = new List<Timing>();
            if (!(timingsField?.GetValue(w) is IList list))
            {
                return result;
            }
            foreach (object stat in list)
            {
                result.Add(new Timing
                {
                    Label = timingLabelField.GetValue(stat) as string,
                    Value = timingValueField.GetValue(stat) as string,
                    Tip = timingTipField.GetValue(stat) as string,
                });
            }
            return result;
        }

        internal static List<float> GraphSamples(Window w) => Guarded.FieldOf<List<float>>(graphSamplesField, w, "SRR graph samples") ?? new List<float>();

        internal static float GraphAverage(Window w) => Guarded.FieldOf(graphAverageField, w, "SRR graph average", 0f);

        internal static string FormatRate(float rate) => Guarded.Call(formatRate, null, "SRR FormatRate", rate) as string ?? rate.ToString("N0");

        internal static string Label(ResearchProjectDef p) => Guarded.Call(safeLabel, null, "SRR SafeLabel", p) as string ?? p.LabelCap.ToString();

        internal static string CostText(Window w, ResearchProjectDef p) => Guarded.Call(costText, w, "SRR cost text", p) as string;

        internal static string PercentText(Window w, ResearchProjectDef p) => Guarded.Call(percentText, w, "SRR percent text", p) as string;

        internal static string DurationText(Window w, ResearchProjectDef p) => Guarded.Call(durationText, w, "SRR duration text", p) as string;

        internal static string NodeTechTag(Window w, ResearchProjectDef p) => Guarded.Call(nodeTechTag, w, "SRR node tag", p) as string;

        internal static string DependentTooltip(Window w, ResearchProjectDef p) => Guarded.Call(dependentTooltip, w, "SRR dependent tooltip", p) as string;

        internal static string CompletedAgo(int tick) => Guarded.Call(formatCompletedAgo, null, "SRR FormatCompletedAgo", tick) as string;

        internal static bool PackedModInstalled(string packageId)
        {
            switch (packageId)
            {
                case "cruesoe.research.inflation": return Guarded.Get(inflationInstalledGetter, null, "SRR inflation", false); // l10n-exempt: package id
                case "cruesoe.research.total": return Guarded.Get(totalInstalledGetter, null, "SRR total", false); // l10n-exempt: package id
                case "ferny.pacingmanager": return Guarded.Get(pacingInstalledGetter, null, "SRR pacing", false); // l10n-exempt: package id
                default: return false;
            }
        }

        internal static Mod FindModByPackageId(string packageId) => Guarded.Call(findModByPackageId, null, "SRR FindModByPackageId", packageId) as Mod;

        // ------------------------------------------------------------------
        // Window handlers.
        // ------------------------------------------------------------------

        internal static void StartSelectedProject(Window w) => Guarded.Call(startSelectedProject, w, "SRR StartSelectedProject", Tracker(w));

        internal static void SnoozeOffer(Window w, ResearchProjectDef p) => Guarded.Call(snoozeOffer, w, "SRR SnoozeOffer", p);

        internal static void OpenHistory(Window w) => Guarded.Call(openHistory, w, "SRR OpenHistory");

        internal static void OpenSnoozed(Window w) => Guarded.Call(openSnoozed, w, "SRR OpenSnoozed");

        internal static void CloseHistory(Window w) => Guarded.Call(closeHistory, w, "SRR CloseHistory");

        internal static void SelectRelatedProject(Window w, ResearchProjectDef p) => Guarded.Call(selectRelatedProject, w, "SRR SelectRelatedProject", p);

        internal static void ReturnToPreviousRelated(Window w) => Guarded.Call(returnToPreviousRelated, w, "SRR ReturnToPreviousRelatedProject");

        internal static void InvalidateLeftColumn(Window w) => Guarded.Call(invalidateLeftColumn, w, "SRR InvalidateLeftColumnCache");

        /// <summary>The window's own left-column rebuild, a no-op unless its offers or current project changed since the last pass.</summary>
        internal static void RebuildLeftColumnLists(Window w) => Guarded.Call(rebuildLeftColumnLists, w, "SRR RebuildLeftColumnLists", Tracker(w));

        internal static void RefreshCanStartNow(Window w) => Guarded.Call(refreshCanStartNow, w, "SRR RefreshCanStartNow", Find.TickManager.TicksGame);

        internal static void CopyAvailableProjects(Window w)
        {
            object tracker = Tracker(w);
            if (tracker != null)
            {
                Guarded.Call(copyAvailableProjects, w, "SRR CopyAvailableProjects", Guarded.Call(peekAvailable, tracker, "SRR PeekAvailableProjects"));
            }
        }

        /// <summary>
        /// Moves the window's selection to an offered or active card without the click sound or
        /// the 0.4-second double-click start that <c>HandleCardClick</c> carries.
        /// </summary>
        internal static void SelectCard(Window w, ResearchProjectDef p)
        {
            if (SelectedProjectRef(w) == p)
            {
                return;
            }
            // Mirrors HandleCardClick's selection branch.
            SelectedProjectRef(w) = p;
            var history = Guarded.FieldOf<Stack<ResearchProjectDef>>(relatedHistoryField, w, "SRR related history");
            history?.Clear();
            BrowsingRelatedRef(w) = false;
            CanStartNowTickRef(w) = -1;
            RefreshCanStartNow(w);
        }

        /// <summary>Mirrors DrawHistoryCard's click: selection only, the history list keeps showing.</summary>
        internal static void SelectHistoryCard(Window w, ResearchProjectDef p)
        {
            if (SelectedProjectRef(w) == p)
            {
                return;
            }
            SelectedProjectRef(w) = p;
            Guarded.Call(warmSelectedUnlocks, w, "SRR WarmSelectedUnlocks");
            Guarded.Call(recacheMatchingBench, w, "SRR RecacheMatchingBenchIfNeeded");
        }

        // ------------------------------------------------------------------
        // Tracker and settings.
        // ------------------------------------------------------------------

        internal static object Settings() => settingsStaticField?.GetValue(null);

        internal static bool AutoPick() => Guarded.FieldOf(autoPickField, Settings(), "SRR autoPick", false);

        internal static bool AutoOpen() => Guarded.FieldOf(autoOpenField, Settings(), "SRR autoOpen", false);

        internal static bool AllowSwitching() => Guarded.FieldOf(allowSwitchingField, Settings(), "SRR allowSwitching", false);

        internal static bool ShowGraph() => Guarded.FieldOf(showGraphField, Settings(), "SRR showGraph", false);

        internal static bool RerollShown()
        {
            object value = manualRerollField?.GetValue(Settings());
            return value != null && !value.Equals(manualRerollNone);
        }

        internal static void ToggleSetting(bool autoPick)
        {
            object settings = Settings();
            FieldInfo field = autoPick ? autoPickField : autoOpenField;
            if (settings == null || field == null)
            {
                return;
            }
            bool current = (bool)field.GetValue(settings);
            // MUTATION-C: mirrors MainTabWindow_NextResearch.DrawAutoPickToggle/DrawAutoOpenToggle;
            // the flip and SaveSettingsOnly run inline in the toggle's click branch, no method to call.
            field.SetValue(settings, !current);
            Guarded.Call(saveSettingsOnly, Guarded.Get<Mod>(modInstanceGetter, null, "SRR mod instance"), "SRR SaveSettingsOnly");
        }

        internal static Mod ModInstance() => Guarded.Get<Mod>(modInstanceGetter, null, "SRR mod instance");

        internal static bool CanReroll(Window w)
        {
            object tracker = Tracker(w);
            return tracker != null && Guarded.Call(canReroll, tracker, "SRR CanReroll") is bool b && b;
        }

        internal static void Reroll(Window w) => Guarded.Call(reroll, Tracker(w), "SRR Reroll");

        internal static bool IsPaused(Window w, ResearchProjectDef p)
        {
            object tracker = Tracker(w);
            return tracker != null && Guarded.Call(trackerIsPaused, tracker, "SRR IsProjectPaused", p) is bool b && b;
        }

        internal static void PauseSelected(Window w, ResearchProjectDef p)
        {
            SoundDefOf.Click.PlayOneShotOnCamera();
            // MUTATION-C: mirrors MainTabWindow_NextResearch.DrawLeftColumnFooter's Pause branch; the
            // pause, message and refresh run inline in the button's click branch, no method to call.
            Guarded.Call(pauseResearch, Tracker(w), "SRR PauseResearch", p);
            Messages.Message(CompatText.ModText("CM_Semi_Random_Research_ResearchPausedMessage"), MessageTypeDefOf.NeutralEvent, false);
            AfterStartModeChange(w);
        }

        internal static void ResumeSelected(Window w, ResearchProjectDef p)
        {
            SoundDefOf.ResearchStart.PlayOneShotOnCamera();
            // MUTATION-C: mirrors MainTabWindow_NextResearch.DrawLeftColumnFooter's Resume branch; the
            // resume, refresh, tutor event and bench caution run inline in the click branch, no method to call.
            Guarded.Call(resumeResearch, Tracker(w), "SRR ResumeResearch", p);
            AfterStartModeChange(w);
            TutorSystem.Notify_Event("StartResearchProject");
            if (!Guarded.Get(colonistsHaveBench, w, "SRR ColonistsHaveResearchBench", true))
            {
                Messages.Message("MessageResearchMenuWithoutBench".Translate(), MessageTypeDefOf.CautionInput);
            }
        }

        private static void AfterStartModeChange(Window w)
        {
            InvalidateLeftColumn(w);
            CopyAvailableProjects(w);
            CanStartNowTickRef(w) = -1;
            RefreshCanStartNow(w);
        }

        internal static void DevFinishSelected(Window w, ResearchProjectDef p)
        {
            SoundDefOf.Click.PlayOneShotOnCamera();
            // MUTATION-C: mirrors MainTabWindow_NextResearch.DrawWindowBody's dev-mode finish icon; its
            // finish and invalidate run in an inline lambda, no method to call.
            Find.ResearchManager.FinishProject(p, false, null, true);
            InvalidateLeftColumn(w);
        }

        /// <summary>The unlocks the details column draws for the selection, already filtered by the mod; empty until it has warmed them.</summary>
        internal static List<Def> Unlocks(Window w, ResearchProjectDef p)
        {
            var result = new List<Def>();
            if (unlocksProjectField?.GetValue(w) != p || !(unlocksField?.GetValue(w) is List<Def> unlocks))
            {
                return result;
            }
            foreach (Def def in unlocks)
            {
                if (def != null)
                {
                    result.Add(def);
                }
            }
            return result;
        }

        /// <summary>The column's "Required for research" rows: unfinished, unhidden dependents.</summary>
        internal static List<ResearchProjectDef> Dependents(Window w, ResearchProjectDef p)
        {
            var result = new List<ResearchProjectDef>();
            if (!(Guarded.Call(dependentResearch, w, "SRR GetDependentResearch", p) is List<ResearchProjectDef> all))
            {
                return result;
            }
            foreach (ResearchProjectDef dependent in all)
            {
                if (Guarded.Call(showsAsDependent, null, "SRR ShowsAsDependent", dependent) is bool shows && shows)
                {
                    result.Add(dependent);
                }
            }
            return result;
        }

        internal static string OtherUnfinishedPrerequisites(Window w, ResearchProjectDef dependent, ResearchProjectDef shown)
        {
            return Guarded.Call(otherUnfinishedPrerequisites, w, "SRR GetOtherUnfinishedPrerequisites", dependent, shown) as string;
        }

        /// <summary>The bench the column judges facility requirements against.</summary>
        internal static Building_ResearchBench MatchingBench(Window w)
        {
            return Guarded.FieldOf<Building_ResearchBench>(matchingBenchField, w, "SRR cachedMatchingBench");
        }

        internal static bool HidesCosts() => Guarded.Get(hidesCostsGetter, null, "SRR HidesCosts", false);

        internal static bool HidesCost(ResearchProjectDef p) => Guarded.Call(hidesCost, null, "SRR HidesCost", p) is bool b && b;

        internal static List<ResearchProjectDef> CurrentOffers(Window w)
        {
            return Guarded.FieldOf<List<ResearchProjectDef>>(currentOffersField, w, "SRR currentAvailableProjects") ?? new List<ResearchProjectDef>();
        }

        internal static void StopActiveProject(Window w, ResearchProjectDef p)
        {
            object tracker = Tracker(w);
            if (tracker == null)
            {
                return;
            }
            // MUTATION-C: mirrors MainTabWindow_NextResearch.DrawResearchRateUI's stop button; its
            // clear-current, auto-check and invalidate run inline in the click branch, no method to call.
            Guarded.Call(setCurrentByKey, tracker, "SRR SetCurrentProjectByKey", null, CategoryKey(p));
            Guarded.Call(forceAutoCheck, tracker, "SRR ForceAutoReseachCheckNextTick");
            InvalidateLeftColumn(w);
        }

        internal static string CategoryKey(ResearchProjectDef p) => Guarded.Call(categoryKey, null, "SRR GetCategoryKey", p) as string;

        internal static bool IsActiveProject(Window w, ResearchProjectDef p)
        {
            object tracker = Tracker(w);
            return tracker != null && Guarded.Get<List<ResearchProjectDef>>(currentProjectsGetter, tracker, "SRR CurrentProject")?.Contains(p) == true;
        }

        /// <summary>(project, completed tick) pairs, most recent first, as the history column lists them.</summary>
        internal static List<Pair<ResearchProjectDef, int>> CompletedHistory(Window w)
        {
            var result = new List<Pair<ResearchProjectDef, int>>();
            object tracker = Tracker(w);
            if (!(Guarded.Get<IList>(completedHistoryGetter, tracker, "SRR CompletedHistory") is IList list))
            {
                return result;
            }
            foreach (object entry in list)
            {
                if (entry == null)
                {
                    continue;
                }
                var project = historyProjectField.GetValue(entry) as ResearchProjectDef;
                int tick = (int)historyTickField.GetValue(entry);
                if (project != null)
                {
                    result.Add(new Pair<ResearchProjectDef, int>(project, tick));
                }
            }
            return result;
        }

        internal static ResearchProjectDef HistoryEntryProject(object entry)
        {
            return entry != null ? historyProjectField?.GetValue(entry) as ResearchProjectDef : null;
        }

        internal static bool SnoozingEnabled() => Guarded.Get(snoozingEnabledGetter, null, "SRR SnoozingEnabled", false);

        internal static List<ResearchProjectDef> Snoozed() => SnoozeList(getSnoozed);

        internal static List<ResearchProjectDef> BlockedBySnooze() => SnoozeList(getBlockedBySnooze);

        private static List<ResearchProjectDef> SnoozeList(MethodInfo filler)
        {
            var buffer = new List<ResearchProjectDef>();
            object tracker = Guarded.Call(snoozeTrackerGet, null, "SRR snooze tracker");
            if (tracker != null)
            {
                Guarded.Call(filler, tracker, "SRR snooze list", buffer);
            }
            return buffer;
        }

        internal static List<ResearchProjectDef> SnoozedPrerequisites(ResearchProjectDef p)
        {
            object tracker = Guarded.Call(snoozeTrackerGet, null, "SRR snooze tracker");
            return Guarded.Call(snoozedPrerequisites, tracker, "SRR SnoozedPrerequisites", p) as List<ResearchProjectDef>
                ?? new List<ResearchProjectDef>();
        }

        internal static void Unsnooze(Window w, ResearchProjectDef p)
        {
            object tracker = Guarded.Call(snoozeTrackerGet, null, "SRR snooze tracker");
            if (tracker == null)
            {
                return;
            }
            // MUTATION-C: mirrors MainTabWindow_NextResearch.DrawSnoozedCard's click; the unsnooze,
            // offer refresh and message run inline in the card's click branch, no method to call.
            Guarded.Call(unsnooze, tracker, "SRR Unsnooze", p);
            CopyAvailableProjects(w);
            InvalidateLeftColumn(w);
            techLevelStatsStaleRef(w) = true;
            Messages.Message(CompatText.ModArgs("CM_Semi_Random_Research_Unsnoozed", Label(p)), MessageTypeDefOf.NeutralEvent, false);
        }

        internal static void SwitchToPreferredTree(Window w) => Guarded.Call(switchToPreferredTree, null, "SRR SwitchToPreferredTree", w);

        internal static void SwitchToSemiRandom(Window w) => Guarded.Call(switchToSemiRandom, null, "SRR SwitchToSemiRandomResearch", w);

        /// <summary>The tree button's caption: Node Research names itself, every other tree is "Research tree".</summary>
        internal static bool TreeButtonIsNodeResearch()
        {
            object tree = Guarded.Call(effectivePreferredTree, null, "SRR GetEffectivePreferredTree");
            return tree != null && tree.Equals(treeNodeResearch)
                && Guarded.Call(isTreeAvailable, null, "SRR IsTreeAvailable", tree) is bool b && b;
        }

        internal static bool CanSelectNormalResearchNow(ResearchProjectDef p)
        {
            return Guarded.Call(canSelectNormalResearch, null, "SRR CanSelectNormalResearchNow", p) is bool b ? b : p.CanStartNow;
        }

        internal static bool IsCurrentForButton(ResearchProjectDef p)
        {
            return Guarded.Call(isCurrentForButton, null, "SRR IsCurrentProject", p) is bool b
                ? b
                : Find.ResearchManager.IsCurrentProject(p);
        }

        /// <summary>DrawStartButton's added locked reason (Patch_MainTabWindow_Research_DrawStartButton.Prefix).</summary>
        internal static bool AddsActiveReason(ResearchProjectDef p)
        {
            return Guarded.Get(controllingSelectionGetter, null, "SRR IsControllingResearchSelection", false)
                && !(Guarded.Call(isCommissionProject, null, "SRR IsCommissionProject", p) is bool commission && commission);
        }

        internal static void SelectProjectExternal(ResearchProjectDef p) => Guarded.Call(selectProjectExternal, null, "SRR SelectProject", p);
    }
}
