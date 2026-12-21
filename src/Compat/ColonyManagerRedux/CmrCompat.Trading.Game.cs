using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace RimWorldAccess
{
    /// <summary>What the mod draws under one trade entry's header: its warning lines, then its conflict and note.</summary>
    internal sealed class CmrTradeEntryNotes
    {
        public readonly List<string> Warnings = new List<string>();
        public string Conflict;
        public string Note;
        public Func<string> NoteTooltip;
    }

    internal static partial class CmrCompat
    {
        /// <summary>
        /// Colony Manager Redux's Trading tab (<c>ManagerTab_Trading</c>) and its map-wide singleton
        /// job, as far as <see cref="Shell.CmrTradingDetails"/> reads and writes them. Entries travel as
        /// opaque <c>TradeEntry</c> objects and both directions as indices into the
        /// <c>TradeDirection</c> declaration order (0 sell, 1 buy), which is also the sub-tab offset
        /// <c>EntriesTabFor</c> uses. Each entry's warnings, conflict and note are composed by the
        /// tab's own static helpers, so the wording is the mod's.
        ///
        /// MUTATION VEHICLES. Entry properties go through their own setters, as the entry row's
        /// controls do. The add, reorder, duplicate and remove buttons, the mode cells and the three
        /// side-panel fields are inline IMGUI bodies with no method to call, so each is a marked hand
        /// copy of its body.
        /// </summary>
        internal static class Trading
        {
            private static readonly Type tabType;
            private static readonly Type entryType;
            private static readonly Type directionType;
            private static readonly Type modeType;
            private static readonly Type presenceType;
            private static readonly Type filterType;
            private static readonly Type traitsType;

            private static readonly FieldInfo searchField;
            private static readonly FieldInfo visibleTargetsField;
            private static readonly MethodInfo updateVisibleTargetsMethod;
            private static readonly FieldInfo currentSubTabField;
            private static readonly MethodInfo tabListGetter;
            private static readonly MethodInfo tabRecordTabGetter;
            private static readonly MethodInfo entriesTabForMethod;
            private static readonly FieldInfo countInputBuffersField;
            private static readonly FieldInfo reserveSilverInputField;
            private static readonly MethodInfo overlapWarningMethod;
            private static readonly MethodInfo conflictingCountMethod;
            private static readonly MethodInfo sameTargetNoteKeyMethod;
            private static readonly MethodInfo sameTargetTipMethod;

            private static readonly MethodInfo targetThingGetter;
            private static readonly MethodInfo targetCategoryGetter;
            private static readonly MethodInfo targetLabelGetter;

            private static readonly MethodInfo entriesForMethod;
            private static readonly MethodInfo allEntriesGetter;
            private static readonly MethodInfo newEntryMethod;
            private static readonly MethodInfo notifyTargetsChangedMethod;
            private static readonly FieldInfo modeField;
            private static readonly FieldInfo reserveSilverField;
            private static readonly FieldInfo excludeImpairedField;
            private static readonly FieldInfo sendLetterField;
            private static readonly FieldInfo stockAreaField;
            private static readonly FieldInfo tradeVolumeHistoryField;

            private static readonly MethodInfo entryLabelGetter;
            private static readonly MethodInfo entryThingGetter;
            private static readonly PropertyInfo entryCountProperty;
            private static readonly PropertyInfo entryFilterProperty;
            private static readonly PropertyInfo qualityPresenceProperty;
            private static readonly PropertyInfo hitPointsPresenceProperty;
            private static readonly PropertyInfo countUnsellableProperty;
            private static readonly MethodInfo canChooseCountUnsellableGetter;
            private static readonly MethodInfo canChooseQualityPresenceGetter;
            private static readonly MethodInfo canChooseHitPointsPresenceGetter;
            private static readonly MethodInfo supportsQualityGetter;
            private static readonly MethodInfo supportsHitPointsGetter;
            private static readonly MethodInfo copyMethod;
            private static readonly MethodInfo findOverlapsMethod;
            private static readonly MethodInfo findCategoryOverlapsMethod;
            private static readonly MethodInfo findSameTargetOverlapsMethod;

            private static readonly MethodInfo filterQualitiesGetter;
            private static readonly MethodInfo filterHitPointsGetter;
            private static readonly ConstructorInfo filterConstructor;

            private static readonly bool ready;

            static Trading()
            {
                var surface = new ReflectionSurface("CmrCompat.Trading");

                tabType = surface.Type("ColonyManagerRedux.Managers.ManagerTab_Trading");
                Type jobType = surface.Type("ColonyManagerRedux.Managers.ManagerJob_Trading");
                Type managerJobType = surface.Type("ColonyManagerRedux.ManagerJob");
                entryType = surface.Type("ColonyManagerRedux.Managers.TradeEntry");
                directionType = surface.Type("ColonyManagerRedux.Managers.TradeDirection");
                modeType = surface.Type("ColonyManagerRedux.Managers.TradeMode");
                presenceType = surface.Type("ColonyManagerRedux.Managers.PresenceFilter");
                filterType = surface.Type("ColonyManagerRedux.Managers.TradeItemFilter");
                traitsType = surface.Type("ColonyManagerRedux.Managers.TradeEntry+ItemTraits");
                Type targetType = surface.Type("ColonyManagerRedux.Managers.ManagerTab_Trading+AvailableTarget");
                Type tabRecordType = surface.Type("ilyvion.Laboratory.UI.TabRecord");

                searchField = surface.Field(tabType, "_quickSearchWidget");
                visibleTargetsField = surface.Field(tabType, "_visibleTargets");
                updateVisibleTargetsMethod = surface.Method(tabType, "UpdateVisibleTargets", Type.EmptyTypes);
                currentSubTabField = surface.Field(tabType, "_currentTab");
                tabListGetter = Getter(surface.Property(tabType, "TabList"));
                tabRecordTabGetter = Getter(surface.Property(tabRecordType, "Tab"));
                countInputBuffersField = surface.Field(tabType, "_countInputBuffers");
                reserveSilverInputField = surface.Field(tabType, "_reserveSilverInput");

                targetThingGetter = Getter(surface.Property(targetType, "Thing"));
                targetCategoryGetter = Getter(surface.Property(targetType, "Category"));
                targetLabelGetter = Getter(surface.Property(targetType, "Label"));

                allEntriesGetter = Getter(surface.Property(jobType, "AllEntries"));
                notifyTargetsChangedMethod = surface.Method(managerJobType, "Notify_TargetsChanged", Type.EmptyTypes);
                modeField = surface.Field(jobType, "Mode");
                reserveSilverField = surface.Field(jobType, "ReserveSilver");
                excludeImpairedField = surface.Field(jobType, "ExcludeImpairedPawns");
                sendLetterField = surface.Field(jobType, "SendAutoTradeLetter");
                stockAreaField = surface.Field(jobType, "StockArea");
                tradeVolumeHistoryField = surface.Field(jobType, "tradeVolumeHistory");

                entryLabelGetter = Getter(surface.Property(entryType, "Label"));
                entryThingGetter = Getter(surface.Property(entryType, "Thing"));
                entryCountProperty = surface.Property(entryType, "Count");
                entryFilterProperty = surface.Property(entryType, "Filter");
                qualityPresenceProperty = surface.Property(entryType, "QualityPresence");
                hitPointsPresenceProperty = surface.Property(entryType, "HitPointsPresence");
                countUnsellableProperty = surface.Property(entryType, "CountUnsellable");
                canChooseCountUnsellableGetter = Getter(surface.Property(entryType, "CanChooseCountUnsellable"));
                canChooseQualityPresenceGetter = Getter(surface.Property(entryType, "CanChooseQualityPresence"));
                canChooseHitPointsPresenceGetter = Getter(surface.Property(entryType, "CanChooseHitPointsPresence"));
                supportsQualityGetter = Getter(surface.Property(entryType, "SupportsQuality"));
                supportsHitPointsGetter = Getter(surface.Property(entryType, "SupportsHitPoints"));
                copyMethod = surface.Method(entryType, "Copy", Type.EmptyTypes);

                filterQualitiesGetter = Getter(surface.Property(filterType, "Qualities"));
                filterHitPointsGetter = Getter(surface.Property(filterType, "HitPointsPercents"));
                filterConstructor = surface.Constructor(filterType, new[] { typeof(QualityRange), typeof(FloatRange) });

                if (entryType != null && directionType != null && traitsType != null)
                {
                    Type readOnlyEntries = typeof(IReadOnlyList<>).MakeGenericType(entryType);
                    findOverlapsMethod = surface.Method(entryType, "FindOverlaps", new[] { readOnlyEntries });
                    findCategoryOverlapsMethod = surface.Method(entryType, "FindCategoryOverlaps", new[] { readOnlyEntries });
                    findSameTargetOverlapsMethod = surface.Method(entryType, "FindSameTargetOverlaps", new[] { readOnlyEntries });
                    entriesTabForMethod = surface.Method(tabType, "EntriesTabFor", new[] { directionType });
                    entriesForMethod = surface.Method(jobType, "EntriesFor", new[] { directionType });
                    newEntryMethod = surface.Method(jobType, "NewEntry",
                        new[] { typeof(ThingDef), typeof(ThingCategoryDef), directionType });
                    overlapWarningMethod = surface.Method(tabType, "OverlapWarning",
                        new[] { entryType, typeof(bool), typeof(bool) });
                    conflictingCountMethod = surface.Method(tabType, "ConflictingCount",
                        new[] { entryType, typeof(IEnumerable<>).MakeGenericType(entryType) });
                    sameTargetNoteKeyMethod = surface.Method(tabType, "SameTargetOverlapNoteKey", new[] { traitsType });
                    sameTargetTipMethod = surface.Method(tabType, "SameTargetOverlapTip", new[] { entryType, traitsType });
                }

                ready = surface.Ready && History.Ready;
            }

            public static bool Ready
            {
                get { return ready; }
            }

            public static bool HandlesTab(object tab)
            {
                return ready && tab != null && tabType.IsInstanceOfType(tab);
            }

            // ------------------------------------------------------------------
            // Enums, by declaration-order index.
            // ------------------------------------------------------------------

            /// <summary>The direction's enum member name (Sell, Buy), which the mod's per-direction keys end in.</summary>
            public static string DirectionName(int direction)
            {
                return ready ? Enum.GetName(directionType, direction) ?? "" : "";
            }

            /// <summary>The mode enum's member names in declaration order, which its label keys end in.</summary>
            public static string[] ModeNames()
            {
                return ready ? Enum.GetNames(modeType) : new string[0];
            }

            public static string[] PresenceNames()
            {
                return ready ? Enum.GetNames(presenceType) : new string[0];
            }

            // ------------------------------------------------------------------
            // The tab: sub-tabs, the Available list and its search box.
            // ------------------------------------------------------------------

            public static QuickSearchWidget TargetSearch(object tab)
            {
                return ready ? SearchWidgetIn(searchField, tab) : null;
            }

            /// <summary>The search box's own onFilterChange.</summary>
            public static void UpdateVisibleTargets(object tab)
            {
                Call(updateVisibleTargetsMethod, tab, new object[0], "UpdateVisibleTargets");
            }

            /// <summary>The list the Available list draws; the tab swaps it for a new one whenever its search changes.</summary>
            public static IList VisibleTargetsList(object tab)
            {
                return FieldValue(visibleTargetsField, tab, "VisibleTargets") as IList;
            }

            /// <summary>The targets the Available list draws, boxed, in its order.</summary>
            public static List<object> VisibleTargets(object tab)
            {
                return Items(VisibleTargetsList(tab), "VisibleTargets");
            }

            public static ThingDef TargetThing(object target)
            {
                return Get(targetThingGetter, target, "TargetThing") as ThingDef;
            }

            public static ThingCategoryDef TargetCategory(object target)
            {
                return Get(targetCategoryGetter, target, "TargetCategory") as ThingCategoryDef;
            }

            public static string TargetLabel(object target)
            {
                return Get(targetLabelGetter, target, "TargetLabel") as string ?? "";
            }

            /// <summary>
            /// Shows sub-tab <paramref name="index"/> (0 Available, 1 Sell, 2 Buy).
            /// MUTATION-C: mirrors TabDrawer.DrawTabs' click on the strip, a write to the tab's private
            /// _currentTab; purely visual, and the tab has no method that sets it.
            /// </summary>
            public static void ShowSubTab(object tab, int index)
            {
                var records = Get(tabListGetter, tab, "ShowSubTab") as IList;
                if (records == null || index < 0 || index >= records.Count)
                {
                    return;
                }
                object target = Get(tabRecordTabGetter, records[index], "ShowSubTab");
                if (target != null && !ReferenceEquals(FieldValue(currentSubTabField, tab, "ShowSubTab"), target))
                {
                    SetField(currentSubTabField, tab, target, "ShowSubTab");
                }
            }

            /// <summary>
            /// MUTATION-C: mirrors ManagerTab_Trading.DrawAddButton's click body statement for statement
            /// (NewEntry, add to the direction's list, Notify_TargetsChanged, then show that direction's
            /// sub-tab); the button is inline IMGUI with no method of its own. Returns the new entry.
            /// </summary>
            public static object AddEntry(object tab, object job, object target, int direction)
            {
                object directionValue = DirectionValue(direction);
                var entries = EntriesList(job, direction);
                if (entries == null || directionValue == null || target == null)
                {
                    return null;
                }
                object entry = Call(newEntryMethod, job,
                    new[] { TargetThing(target), TargetCategory(target), directionValue }, "AddEntry");
                if (entry == null)
                {
                    return null;
                }
                entries.Add(entry);
                NotifyTargetsChanged(job);
                object subTab = Call(entriesTabForMethod, tab, new[] { directionValue }, "AddEntry");
                if (subTab != null)
                {
                    SetField(currentSubTabField, tab, subTab, "AddEntry");
                }
                return entry;
            }

            // ------------------------------------------------------------------
            // The job's entry lists.
            // ------------------------------------------------------------------

            /// <summary>The direction's entries, in priority order.</summary>
            public static List<object> Entries(object job, int direction)
            {
                return Items(EntriesList(job, direction), "Entries");
            }

            /// <summary>MUTATION-C: mirrors ManagerTab_Trading.DrawEntryList's swap after a reorder arrow click; an inline list swap with no method of its own.</summary>
            public static void SwapEntries(object job, int direction, int from, int to)
            {
                var entries = EntriesList(job, direction);
                if (entries == null || from < 0 || to < 0 || from >= entries.Count || to >= entries.Count)
                {
                    return;
                }
                object moved = entries[from];
                entries[from] = entries[to];
                entries[to] = moved;
            }

            /// <summary>MUTATION-C: mirrors ManagerTab_Trading.DrawEntryList's duplicate body (Copy inserted below, then Notify_TargetsChanged); inline, with no method of its own.</summary>
            public static void DuplicateEntry(object job, int direction, int index)
            {
                var entries = EntriesList(job, direction);
                if (entries == null || index < 0 || index >= entries.Count)
                {
                    return;
                }
                object copy = Call(copyMethod, entries[index], new object[0], "DuplicateEntry");
                if (copy != null)
                {
                    entries.Insert(index + 1, copy);
                    NotifyTargetsChanged(job);
                }
            }

            /// <summary>MUTATION-C: mirrors ManagerTab_Trading.DrawEntryList's remove body (RemoveAt, then Notify_TargetsChanged); inline, with no method of its own.</summary>
            public static void RemoveEntry(object job, int direction, int index)
            {
                var entries = EntriesList(job, direction);
                if (entries == null || index < 0 || index >= entries.Count)
                {
                    return;
                }
                entries.RemoveAt(index);
                NotifyTargetsChanged(job);
            }

            /// <summary>
            /// The lines DrawEntryList draws under each of the direction's entries, keyed by entry: one
            /// pass of the same overlap scans over the same lists, worded by the tab's own helpers.
            /// </summary>
            public static Dictionary<object, CmrTradeEntryNotes> EntryNotes(object job, int direction)
            {
                var result = new Dictionary<object, CmrTradeEntryNotes>();
                if (!ready || job == null)
                {
                    return result;
                }
                try
                {
                    IList all = TypedEntryList(Get(allEntriesGetter, job, "EntryNotes") as IEnumerable);
                    IList same = TypedEntryList(EntriesList(job, direction));
                    IList others = TypedEntryList(EntriesList(job, 1 - direction));
                    List<object> overlaps = Items(findOverlapsMethod.Invoke(null, new object[] { all }) as IEnumerable, "EntryNotes");
                    List<object> categoryOverlaps = Items(findCategoryOverlapsMethod.Invoke(null, new object[] { all }) as IEnumerable, "EntryNotes");
                    List<object> sameTarget = Items(findSameTargetOverlapsMethod.Invoke(null, new object[] { same }) as IEnumerable, "EntryNotes");

                    foreach (object entry in same)
                    {
                        var notes = new CmrTradeEntryNotes();
                        string label = EntryLabel(entry);
                        bool overlap = AnyTupleHas(overlaps, entry);
                        bool categoryOverlap = AnyTupleHas(categoryOverlaps, entry);
                        string warning = overlapWarningMethod.Invoke(null, new[] { entry, overlap, (object)categoryOverlap }) as string;
                        if (!string.IsNullOrEmpty(warning))
                        {
                            notes.Warnings.AddRange(warning.Split('\n'));
                        }
                        if (conflictingCountMethod.Invoke(null, new[] { entry, others }) is int otherCount)
                        {
                            notes.Conflict = ("ColonyManagerRedux.Trading.ConflictWarning." + DirectionName(direction))
                                .Translate(label, otherCount).Resolve();
                        }
                        int traits = SameTargetTraits(sameTarget, entry);
                        if (traits != 0)
                        {
                            object traitsValue = Enum.ToObject(traitsType, traits);
                            string key = sameTargetNoteKeyMethod.Invoke(null, new[] { traitsValue }) as string;
                            notes.Note = key.Translate(label).Resolve();
                            object noteEntry = entry;
                            notes.NoteTooltip = () => Call(sameTargetTipMethod, null, new[] { noteEntry, traitsValue }, "NoteTooltip") as string ?? "";
                        }
                        result[entry] = notes;
                    }
                }
                catch (Exception ex)
                {
                    Fail("EntryNotes", ex);
                }
                return result;
            }

            // ------------------------------------------------------------------
            // One entry.
            // ------------------------------------------------------------------

            public static string EntryLabel(object entry)
            {
                return Get(entryLabelGetter, entry, "EntryLabel") as string ?? "";
            }

            public static ThingDef EntryThing(object entry)
            {
                return Get(entryThingGetter, entry, "EntryThing") as ThingDef;
            }

            public static int EntryCount(object entry)
            {
                return GetProperty(entryCountProperty, entry, "EntryCount") is int count ? count : 0;
            }

            /// <summary>
            /// The count field's own write, through the property's setter; the field's text buffer goes
            /// too so a focused field re-reads the new count.
            /// </summary>
            public static void SetEntryCount(object tab, object entry, int count)
            {
                SetProperty(entryCountProperty, entry, count, "SetEntryCount");
                var buffers = FieldValue(countInputBuffersField, tab, "SetEntryCount") as IDictionary;
                if (buffers != null && buffers.Contains(entry))
                {
                    buffers.Remove(entry);
                }
            }

            public static bool CanChooseCountUnsellable(object entry)
            {
                return Get(canChooseCountUnsellableGetter, entry, "CanChooseCountUnsellable") is bool value && value;
            }

            public static bool CountUnsellable(object entry)
            {
                return GetProperty(countUnsellableProperty, entry, "CountUnsellable") is bool value && value;
            }

            public static void SetCountUnsellable(object entry, bool value)
            {
                SetProperty(countUnsellableProperty, entry, value, "SetCountUnsellable");
            }

            public static bool CanChooseQualityPresence(object entry)
            {
                return Get(canChooseQualityPresenceGetter, entry, "CanChooseQualityPresence") is bool value && value;
            }

            public static bool CanChooseHitPointsPresence(object entry)
            {
                return Get(canChooseHitPointsPresenceGetter, entry, "CanChooseHitPointsPresence") is bool value && value;
            }

            /// <summary>The entry's quality (or, with <paramref name="hitPoints"/>, hit points) presence as a declaration-order index.</summary>
            public static int Presence(object entry, bool hitPoints)
            {
                object value = GetProperty(hitPoints ? hitPointsPresenceProperty : qualityPresenceProperty, entry, "Presence");
                return value == null ? 0 : Convert.ToInt32(value);
            }

            /// <summary>The presence menu option's own body, the property's setter.</summary>
            public static void SetPresence(object entry, bool hitPoints, int index)
            {
                if (!ready)
                {
                    return;
                }
                SetProperty(hitPoints ? hitPointsPresenceProperty : qualityPresenceProperty, entry,
                    Enum.ToObject(presenceType, index), "SetPresence");
            }

            public static bool SupportsQuality(object entry)
            {
                return Get(supportsQualityGetter, entry, "SupportsQuality") is bool value && value;
            }

            public static bool SupportsHitPoints(object entry)
            {
                return Get(supportsHitPointsGetter, entry, "SupportsHitPoints") is bool value && value;
            }

            public static QualityRange EntryQualityRange(object entry)
            {
                object filter = GetProperty(entryFilterProperty, entry, "EntryQualityRange");
                return Get(filterQualitiesGetter, filter, "EntryQualityRange") is QualityRange range ? range : QualityRange.All;
            }

            public static FloatRange EntryHitPointsRange(object entry)
            {
                object filter = GetProperty(entryFilterProperty, entry, "EntryHitPointsRange");
                return Get(filterHitPointsGetter, filter, "EntryHitPointsRange") is FloatRange range ? range : FloatRange.ZeroToOne;
            }

            /// <summary>The slider's own write: the entry's Filter replaced by a copy carrying the new quality range.</summary>
            public static void SetQualityRange(object entry, QualityRange range)
            {
                SetFilter(entry, range, EntryHitPointsRange(entry));
            }

            public static void SetHitPointsRange(object entry, FloatRange range)
            {
                SetFilter(entry, EntryQualityRange(entry), range);
            }

            private static void SetFilter(object entry, QualityRange qualities, FloatRange hitPoints)
            {
                if (!ready || entry == null)
                {
                    return;
                }
                object filter;
                try
                {
                    filter = filterConstructor.Invoke(new object[] { qualities, hitPoints });
                }
                catch (Exception ex)
                {
                    Fail("SetFilter", ex);
                    return;
                }
                SetProperty(entryFilterProperty, entry, filter, "SetFilter");
            }

            // ------------------------------------------------------------------
            // The side panel.
            // ------------------------------------------------------------------

            public static int Mode(object job)
            {
                object value = FieldValue(modeField, job, "Mode");
                return value == null ? 0 : Convert.ToInt32(value);
            }

            /// <summary>MUTATION-C: mirrors ManagerTab_Trading.DrawMode's cell click (<c>job.Mode = mode</c>); a plain public field with no setter.</summary>
            public static void SetMode(object job, int index)
            {
                if (ready)
                {
                    SetField(modeField, job, Enum.ToObject(modeType, index), "SetMode");
                }
            }

            public static int ReserveSilver(object job)
            {
                return FieldValue(reserveSilverField, job, "ReserveSilver") is int value ? value : 0;
            }

            /// <summary>
            /// MUTATION-C: mirrors ManagerTab_Trading.DrawReserveSilver's parse-and-assign of a non-negative count into the
            /// public field, and refreshes the field's text buffer to match.
            /// </summary>
            public static void SetReserveSilver(object tab, object job, int value)
            {
                SetField(reserveSilverField, job, value, "SetReserveSilver");
                SetField(reserveSilverInputField, tab, value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    "SetReserveSilver");
            }

            public static bool ExcludeImpairedPawns(object job)
            {
                return FieldValue(excludeImpairedField, job, "ExcludeImpairedPawns") is bool value && value;
            }

            /// <summary>MUTATION-C: mirrors ManagerTab_Trading.DrawExcludeImpairedPawns' toggle; it writes the field by ref, with no setter.</summary>
            public static void SetExcludeImpairedPawns(object job, bool value)
            {
                SetField(excludeImpairedField, job, value, "SetExcludeImpairedPawns");
            }

            public static bool SendAutoTradeLetter(object job)
            {
                return FieldValue(sendLetterField, job, "SendAutoTradeLetter") is bool value && value;
            }

            /// <summary>MUTATION-C: mirrors ManagerTab_Trading.DrawSendAutoTradeLetter's toggle; it writes the field by ref, with no setter.</summary>
            public static void SetSendAutoTradeLetter(object job, bool value)
            {
                SetField(sendLetterField, job, value, "SetSendAutoTradeLetter");
            }

            public static Area StockArea(object job)
            {
                return FieldValue(stockAreaField, job, "StockArea") as Area;
            }

            /// <summary>MUTATION-C: mirrors ManagerTab_Trading.DrawStockArea's AreaAllowedGUI.DoAllowedAreaSelectors; it writes the field by ref, with no setter.</summary>
            public static void SetStockArea(object job, Area area)
            {
                SetField(stockAreaField, job, area, "SetStockArea");
            }

            public static object TradeVolumeHistory(object job)
            {
                return FieldValue(tradeVolumeHistoryField, job, "TradeVolumeHistory");
            }

            // ------------------------------------------------------------------
            // Plumbing. Gated on this block's own Ready.
            // ------------------------------------------------------------------

            private static object DirectionValue(int direction)
            {
                return ready && Enum.IsDefined(directionType, direction) ? Enum.ToObject(directionType, direction) : null;
            }

            private static IList EntriesList(object job, int direction)
            {
                object value = DirectionValue(direction);
                return value == null ? null : Call(entriesForMethod, job, new[] { value }, "EntriesList") as IList;
            }

            private static void NotifyTargetsChanged(object job)
            {
                Call(notifyTargetsChangedMethod, job, new object[0], "NotifyTargetsChanged");
            }

            /// <summary>A fresh <c>List&lt;TradeEntry&gt;</c>, the collection the tab's scans take, holding <paramref name="items"/>.</summary>
            private static IList TypedEntryList(IEnumerable items)
            {
                var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(entryType));
                if (items != null)
                {
                    foreach (object item in items)
                    {
                        list.Add(item);
                    }
                }
                return list;
            }

            /// <summary>Whether any pair holds <paramref name="entry"/> in either place.</summary>
            private static bool AnyTupleHas(List<object> pairs, object entry)
            {
                foreach (object pair in pairs)
                {
                    Type type = pair.GetType();
                    if (ReferenceEquals(type.GetField("Item1").GetValue(pair), entry)
                        || ReferenceEquals(type.GetField("Item2").GetValue(pair), entry))
                    {
                        return true;
                    }
                }
                return false;
            }

            /// <summary>DrawEntryList's aggregate: the traits of every same-target overlap that holds the entry, or-ed.</summary>
            private static int SameTargetTraits(List<object> triples, object entry)
            {
                int traits = 0;
                foreach (object triple in triples)
                {
                    Type type = triple.GetType();
                    if (ReferenceEquals(type.GetField("Item1").GetValue(triple), entry)
                        || ReferenceEquals(type.GetField("Item2").GetValue(triple), entry))
                    {
                        traits |= Convert.ToInt32(type.GetField("Item3").GetValue(triple));
                    }
                }
                return traits;
            }

            private static List<object> Items(IEnumerable items, string member)
            {
                var result = new List<object>();
                if (items == null)
                {
                    return result;
                }
                try
                {
                    foreach (object item in items)
                    {
                        if (item != null)
                        {
                            result.Add(item);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Fail(member, ex);
                }
                return result;
            }

            private static MethodInfo Getter(PropertyInfo property)
            {
                return property != null ? property.GetGetMethod(true) : null;
            }

            private static object Get(MethodInfo getter, object instance, string member)
            {
                if (!ready || getter == null || instance == null)
                {
                    return null;
                }
                try
                {
                    return getter.Invoke(instance, null);
                }
                catch (Exception ex)
                {
                    Fail(member, ex);
                    return null;
                }
            }

            private static object GetProperty(PropertyInfo property, object instance, string member)
            {
                return Get(property == null ? null : property.GetGetMethod(true), instance, member);
            }

            private static void SetProperty(PropertyInfo property, object instance, object value, string member)
            {
                MethodInfo setter = property == null ? null : property.GetSetMethod(true);
                if (!ready || setter == null || instance == null)
                {
                    return;
                }
                try
                {
                    setter.Invoke(instance, new[] { value });
                }
                catch (Exception ex)
                {
                    Fail(member, ex);
                }
            }

            private static object Call(MethodInfo method, object instance, object[] args, string member)
            {
                if (!ready || method == null || (instance == null && !method.IsStatic))
                {
                    return null;
                }
                try
                {
                    return method.Invoke(instance, args);
                }
                catch (Exception ex)
                {
                    Fail(member, ex);
                    return null;
                }
            }

            private static object FieldValue(FieldInfo field, object instance, string member)
            {
                if (!ready || field == null || instance == null)
                {
                    return null;
                }
                try
                {
                    return field.GetValue(instance);
                }
                catch (Exception ex)
                {
                    Fail(member, ex);
                    return null;
                }
            }

            /// <summary>The single write site for the hand-copied field writes above; each caller carries its marker.</summary>
            private static void SetField(FieldInfo field, object instance, object value, string member)
            {
                if (!ready || field == null || instance == null)
                {
                    return;
                }
                try
                {
                    field.SetValue(instance, value); // MUTATION-C: mirrors each caller's cited draw body; those bodies write fields with no setter
                }
                catch (Exception ex)
                {
                    Fail(member, ex);
                }
            }

            private static readonly HashSet<string> loggedFailures = new HashSet<string>();

            private static void Fail(string member, Exception ex)
            {
                if (loggedFailures.Add(member))
                {
                    ModLogger.Error("CmrCompat.Trading." + member + " failed: " + ex.Message);
                }
            }
        }
    }
}
