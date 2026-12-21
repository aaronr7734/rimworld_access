using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Verse;

namespace RimWorldAccess
{
    internal static partial class CmrCompat
    {
        /// <summary>
        /// Colony Manager Redux's <c>History</c> (the data behind every job's graph), the
        /// <c>History.Chapter</c> series a legend walks, the plot's own options cog
        /// (<c>History.DrawPlot</c>), and the mod setting that switches recording on. The graphs
        /// themselves are excluded: a line chart has no non-visual reading, so rows present each
        /// chapter's latest and highest count instead. <c>Chapter</c> is an internal type nested in a
        /// second partial declaration of <c>History</c>, so every chapter reader is reflected.
        ///
        /// MUTATION VEHICLES. <see cref="SetPeriodShown"/> and <see cref="ToggleInlineLegend"/> are
        /// the properties' own setters, the writes the cog's options perform; <see cref="Clear"/> is
        /// the method its confirmation runs. <see cref="EnableRecording"/> is a hand copy, marked.
        /// </summary>
        internal static class History
        {
            private const BindingFlags GenericMethodFlags =
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

            private static readonly Type periodType;

            private static readonly MethodInfo compOfTypeHistoryMethod;
            private static readonly MethodInfo historyGetter;

            private static readonly FieldInfo periodsField;
            private static readonly MethodInfo periodShownGetter;
            private static readonly MethodInfo periodShownSetter;
            private static readonly MethodInfo yAxisSuffixGetter;
            private static readonly FieldInfo chaptersField;
            private static readonly MethodInfo drawOptionsGetter;
            private static readonly MethodInfo allowTogglingLegendGetter;
            private static readonly MethodInfo drawInlineLegendGetter;
            private static readonly MethodInfo drawInlineLegendSetter;
            private static readonly MethodInfo clearMethod;

            private static readonly FieldInfo chapterLabelField;
            private static readonly MethodInfo historyLabelGetter;
            private static readonly MethodInfo chapterLastMethod;
            private static readonly MethodInfo chapterTrueMaxGetter;
            private static readonly MethodInfo chapterSuffixGetter;
            private static readonly FieldInfo chapterThingDefCountField;
            private static readonly FieldInfo chapterCountsField;

            private static readonly MethodInfo formatCountMethod;

            private static readonly MethodInfo settingsGetter;
            private static readonly MethodInfo recordHistoricalDataGetter;
            private static readonly MethodInfo recordHistoricalDataSetter;

            private static readonly bool ready;

            static History()
            {
                var surface = new ReflectionSurface("CmrCompat.History");

                Type managerJobType = surface.Type("ColonyManagerRedux.ManagerJob");
                Type compHistoryType = surface.Type("ColonyManagerRedux.CompManagerJobHistory");
                Type historyType = surface.Type("ColonyManagerRedux.History");
                Type chapterType = surface.Type("ColonyManagerRedux.History+Chapter");
                Type historyLabelType = surface.Type("ColonyManagerRedux.HistoryLabel");
                periodType = surface.Type("ColonyManagerRedux.Period");
                Type utilsType = surface.Type("ilyvion.Laboratory.Utils");
                Type modType = surface.Type("ColonyManagerRedux.ColonyManagerReduxMod");
                Type settingsType = surface.Type("ColonyManagerRedux.Settings");

                if (managerJobType != null && compHistoryType != null)
                {
                    compOfTypeHistoryMethod = surface.Required("ManagerJob.CompOfType<CompManagerJobHistory>() closed",
                        CloseGeneric(managerJobType, "CompOfType", compHistoryType));
                }
                historyGetter = Getter(surface.Property(compHistoryType, "History"));

                periodsField = surface.Field(historyType, "Periods");
                PropertyInfo periodShownProperty = surface.Property(historyType, "PeriodShown");
                periodShownGetter = Getter(periodShownProperty);
                periodShownSetter = surface.Required("History.PeriodShown setter", Setter(periodShownProperty));
                yAxisSuffixGetter = Getter(surface.Property(historyType, "YAxisSuffix"));
                chaptersField = surface.Field(historyType, "_chapters");
                drawOptionsGetter = Getter(surface.Property(historyType, "DrawOptions"));
                allowTogglingLegendGetter = Getter(surface.Property(historyType, "AllowTogglingLegend"));
                PropertyInfo inlineLegendProperty = surface.Property(historyType, "DrawInlineLegend");
                drawInlineLegendGetter = Getter(inlineLegendProperty);
                drawInlineLegendSetter = surface.Required("History.DrawInlineLegend setter", Setter(inlineLegendProperty));
                clearMethod = surface.Method(historyType, "Clear", Type.EmptyTypes);

                chapterLabelField = surface.Field(chapterType, "label");
                historyLabelGetter = Getter(surface.Property(historyLabelType, "Label"));
                if (periodType != null)
                {
                    chapterLastMethod = surface.Method(chapterType, "Last", new[] { periodType });
                }
                chapterTrueMaxGetter = Getter(surface.Property(chapterType, "TrueMax"));
                chapterSuffixGetter = Getter(surface.Property(chapterType, "ChapterSuffix"));
                chapterThingDefCountField = surface.Field(chapterType, "ThingDefCount");
                chapterCountsField = surface.Field(chapterType, "counts");

                formatCountMethod = surface.Method(utilsType, "FormatCount",
                    new[] { typeof(float), typeof(string), typeof(int), typeof(string[]) });

                settingsGetter = Getter(surface.Property(modType, "Settings"));
                PropertyInfo recordProperty = surface.Property(settingsType, "RecordHistoricalData");
                recordHistoricalDataGetter = Getter(recordProperty);
                recordHistoricalDataSetter = surface.Required("Settings.RecordHistoricalData setter", Setter(recordProperty));

                ready = surface.Ready;
            }

            public static bool Ready
            {
                get { return ready; }
            }

            /// <summary>The job's own history, from its history comp; null for a job without one.</summary>
            public static object JobHistory(object job)
            {
                if (!ready || job == null)
                {
                    return null;
                }
                object comp;
                try
                {
                    comp = compOfTypeHistoryMethod.Invoke(job, null);
                }
                catch (Exception ex)
                {
                    Fail("JobHistory", ex);
                    return null;
                }
                return comp == null ? null : Get(historyGetter, comp, "JobHistory");
            }

            // ------------------------------------------------------------------
            // Period and the options cog.
            // ------------------------------------------------------------------

            /// <summary>How many periods the mod's own <c>History.Periods</c> offers.</summary>
            public static int PeriodCount()
            {
                if (!ready)
                {
                    return 0;
                }
                try
                {
                    return periodsField.GetValue(null) is Array periods ? periods.Length : 0;
                }
                catch (Exception ex)
                {
                    Fail("PeriodCount", ex);
                    return 0;
                }
            }

            /// <summary>The <c>Period</c> member name for an index, which the mod's label keys end in.</summary>
            public static string PeriodName(int index)
            {
                if (!ready)
                {
                    return "";
                }
                try
                {
                    return Enum.GetName(periodType, index) ?? "";
                }
                catch (Exception ex)
                {
                    Fail("PeriodName", ex);
                    return "";
                }
            }

            public static int PeriodShown(object history)
            {
                object value = Get(periodShownGetter, history, "PeriodShown");
                if (value == null)
                {
                    return 0;
                }
                try
                {
                    return Convert.ToInt32(value, CultureInfo.InvariantCulture);
                }
                catch (Exception ex)
                {
                    Fail("PeriodShown", ex);
                    return 0;
                }
            }

            public static void SetPeriodShown(object history, int index)
            {
                if (!ready || history == null)
                {
                    return;
                }
                try
                {
                    periodShownSetter.Invoke(history, new[] { Enum.ToObject(periodType, index) });
                }
                catch (Exception ex)
                {
                    Fail("SetPeriodShown", ex);
                }
            }

            /// <summary>Whether the plot draws its options cog at all.</summary>
            public static bool DrawsOptions(object history)
            {
                return Get(drawOptionsGetter, history, "DrawsOptions") is bool value && value;
            }

            /// <summary>The cog's show/hide-legend option, offered only for a toggleable legend of several chapters.</summary>
            public static bool OffersLegendToggle(object history)
            {
                return Get(allowTogglingLegendGetter, history, "OffersLegendToggle") is bool allowed && allowed
                    && Chapters(history).Count > 1;
            }

            public static void ToggleInlineLegend(object history)
            {
                if (!ready || history == null)
                {
                    return;
                }
                bool shown = Get(drawInlineLegendGetter, history, "ToggleInlineLegend") is bool value && value;
                try
                {
                    drawInlineLegendSetter.Invoke(history, new object[] { !shown });
                }
                catch (Exception ex)
                {
                    Fail("ToggleInlineLegend", ex);
                }
            }

            public static void Clear(object history)
            {
                if (!ready || history == null)
                {
                    return;
                }
                try
                {
                    clearMethod.Invoke(history, null);
                }
                catch (Exception ex)
                {
                    Fail("Clear", ex);
                }
            }

            public static string YAxisSuffix(object history)
            {
                return Get(yAxisSuffixGetter, history, "YAxisSuffix") as string ?? "";
            }

            // ------------------------------------------------------------------
            // Recording.
            // ------------------------------------------------------------------

            public static bool RecordsHistory()
            {
                object settings = Get(settingsGetter, null, "RecordsHistory");
                return settings == null || Get(recordHistoricalDataGetter, settings, "RecordsHistory") is bool value && value;
            }

            /// <summary>
            /// MUTATION-C: mirrors History.DrawPlot's disabled-overlay click, which sets the setting and
            /// writes the mod's settings; no method wraps the pair.
            /// </summary>
            public static void EnableRecording()
            {
                var settings = Get(settingsGetter, null, "EnableRecording") as ModSettings;
                if (settings == null)
                {
                    return;
                }
                try
                {
                    recordHistoricalDataSetter.Invoke(settings, new object[] { true });
                    settings.Write();
                }
                catch (Exception ex)
                {
                    Fail("EnableRecording", ex);
                }
            }

            // ------------------------------------------------------------------
            // Chapters.
            // ------------------------------------------------------------------

            /// <summary>The history's own chapters, in its storage order.</summary>
            public static List<object> Chapters(object history)
            {
                var result = new List<object>();
                var items = FieldValue(chaptersField, history, "Chapters") as IEnumerable;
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
                    Fail("Chapters", ex);
                }
                return result;
            }

            public static string ChapterLabel(object chapter)
            {
                object label = FieldValue(chapterLabelField, chapter, "ChapterLabel");
                return label == null ? "" : Get(historyLabelGetter, label, "ChapterLabel") as string ?? "";
            }

            /// <summary>The chapter's own last-recorded count for a period; the boxed tuple's first element.</summary>
            public static int ChapterLastCount(object chapter, int periodIndex)
            {
                if (!ready || chapter == null)
                {
                    return 0;
                }
                try
                {
                    object boxed = chapterLastMethod.Invoke(chapter, new[] { Enum.ToObject(periodType, periodIndex) });
                    if (boxed == null)
                    {
                        return 0;
                    }
                    FieldInfo item1 = boxed.GetType().GetField("Item1");
                    return item1 != null && item1.GetValue(boxed) is int count ? count : 0;
                }
                catch (Exception ex)
                {
                    Fail("ChapterLastCount", ex);
                    return 0;
                }
            }

            public static int ChapterTrueMax(object chapter)
            {
                object value = Get(chapterTrueMaxGetter, chapter, "ChapterTrueMax");
                return value is int max ? max : 0;
            }

            public static string ChapterSuffix(object chapter)
            {
                return Get(chapterSuffixGetter, chapter, "ChapterSuffix") as string;
            }

            /// <summary>The def a per-thing chapter tracks, or null for a translation-label chapter.</summary>
            public static ThingDef ChapterThingDef(object chapter)
            {
                object holder = FieldValue(chapterThingDefCountField, chapter, "ChapterThingDef");
                return (holder as ThingDefCountClass)?.thingDef;
            }

            /// <summary>
            /// True when any of the chapter's counts for the period times <paramref name="sign"/> is
            /// positive: DetailedLegendRenderer's positiveOnly/negativeOnly filter.
            /// </summary>
            public static bool ChapterHasSign(object chapter, int periodIndex, int sign)
            {
                if (!ready || chapter == null)
                {
                    return false;
                }
                try
                {
                    var buffers = chapterCountsField.GetValue(chapter) as Array;
                    if (buffers == null || periodIndex < 0 || periodIndex >= buffers.Length)
                    {
                        return false;
                    }
                    var counts = buffers.GetValue(periodIndex) as IEnumerable;
                    if (counts == null)
                    {
                        return false;
                    }
                    foreach (object value in counts)
                    {
                        if (value is int count && count * sign > 0)
                        {
                            return true;
                        }
                    }
                    return false;
                }
                catch (Exception ex)
                {
                    Fail("ChapterHasSign", ex);
                    return false;
                }
            }

            /// <summary>
            /// The legend's own count formatting (ilyvion.Laboratory.Utils.FormatCount), every optional
            /// parameter passed explicitly; a plain number and suffix on decline.
            /// </summary>
            public static string FormatCount(float value, string suffix)
            {
                if (ready)
                {
                    try
                    {
                        return formatCountMethod.Invoke(null, new object[] { value, suffix, 1000, null }) as string;
                    }
                    catch (Exception ex)
                    {
                        Fail("FormatCount", ex);
                    }
                }
                return value.ToString("0.#", CultureInfo.InvariantCulture) + " " + suffix;
            }

            // ------------------------------------------------------------------
            // Plumbing. Gated on this block's own Ready.
            // ------------------------------------------------------------------

            private static MethodInfo Getter(PropertyInfo property)
            {
                return property != null ? property.GetGetMethod(true) : null;
            }

            private static MethodInfo Setter(PropertyInfo property)
            {
                return property != null ? property.GetSetMethod(true) : null;
            }

            /// <summary>Finds the single one-type-parameter generic method <paramref name="name"/> and closes it over <paramref name="argument"/>.</summary>
            private static MethodInfo CloseGeneric(Type declaring, string name, Type argument)
            {
                foreach (MethodInfo m in declaring.GetMethods(GenericMethodFlags))
                {
                    if (m.Name == name && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1)
                    {
                        return m.MakeGenericMethod(argument);
                    }
                }
                return null;
            }

            private static object Get(MethodInfo getter, object instance, string member)
            {
                if (!ready || getter == null || (instance == null && !getter.IsStatic))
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

            private static readonly HashSet<string> loggedFailures = new HashSet<string>();

            private static void Fail(string member, Exception ex)
            {
                if (loggedFailures.Add(member))
                {
                    ModLogger.Error("CmrCompat.History." + member + " failed: " + ex.Message);
                }
            }
        }
    }
}
