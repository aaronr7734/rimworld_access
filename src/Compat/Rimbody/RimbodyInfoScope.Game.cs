using System;
using System.Collections.Generic;
using System.Globalization;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// Rimbody's body info window: muscle, body fat and the goal under each, then the fatigue and
    /// exhaustion read-outs the window draws as pictures. The window's edit mode turns the two
    /// amounts, read-only otherwise, into sliders. The edit mode button is captured as drawn.
    /// </summary>
    internal sealed class RimbodyInfoScope : ScreenScope
    {
        private enum Row
        {
            Muscle,
            UseMuscleGoal,
            MuscleGoal,
            Fat,
            UseFatGoal,
            FatGoal,
            Fatigue,
            Exhaustion,
        }

        private readonly Window window;
        private readonly Pawn pawn;
        private readonly List<Row> rows = new List<Row>();
        private readonly List<ScreenAction> actions = new List<ScreenAction>();
        private readonly TextFieldEditSession editSession = new TextFieldEditSession();
        private ThingComp comp;
        private bool editMode = RimbodyCompat.EditMode;

        public RimbodyInfoScope(Window window)
        {
            this.window = window;
            pawn = RimbodyCompat.PawnOf(window);
            RegisterPopTeardown(editSession.CancelIfActive);
        }

        public override string Name => "rimbody-info";

        protected internal override Window OwnedWindow => window;

        protected override string ComposeOpenAnnouncement()
        {
            return CompatText.JoinSentences(new List<string>
            {
                CompatText.ModText("RimbodyWindow"),
                pawn.LabelShortCap,
            });
        }

        protected override void RefreshContent()
        {
            rows.Clear();
            comp = RimbodyCompat.PhysiqueOf(pawn);
            if (comp == null)
                return;

            // The window's own gate on drawing the goals.
            bool goals = pawn.IsColonist || pawn.IsPrisonerOfColony;
            AddAmountRows(true, goals, Row.Muscle, Row.UseMuscleGoal, Row.MuscleGoal);
            AddAmountRows(false, goals, Row.Fat, Row.UseFatGoal, Row.FatGoal);
            if (RimbodyCompat.UseFatigue)
                rows.Add(Row.Fatigue);
            if (RimbodyCompat.UseExhaustion)
                rows.Add(Row.Exhaustion);
        }

        private void AddAmountRows(bool muscle, bool goals, Row amount, Row useGoal, Row goal)
        {
            rows.Add(amount);
            if (!goals)
                return;
            rows.Add(useGoal);
            if (RimbodyCompat.UsesGoal(comp, muscle))
                rows.Add(goal);
        }

        protected override int ContentRegionCount => 1;

        protected override string ContentRegionName(int region) => CompatText.ModText("RimbodyWindow");

        protected override int ContentItemCount(int region) => rows.Count;

        protected override ElementDescription DescribeContentItem(int region, int index)
        {
            var d = new ElementDescription();
            Row row = rows[index];
            bool muscle = IsMuscle(row);
            switch (row)
            {
                case Row.Muscle:
                case Row.Fat:
                    d.Label = CompatText.ModText(muscle ? "RimbodyMuscleMass" : "RimbodyBodyFat");
                    FillNumber(d, RimbodyCompat.Amount(comp, muscle), CanAdjust(row));
                    d.Extras = CompatText.Flatten(CompatText.ModText(muscle ? "RimbodyMuscleTooltip" : "RimbodyFatTooltip"));
                    if (muscle)
                    {
                        d.Extras = CompatText.JoinSentences(new List<string>
                        {
                            "RimWorldAccess.Compat.Rimbody.MuscleGain".Translate(RimbodyCompat.GainFraction(comp).ToStringPercent()),
                            d.Extras,
                        });
                    }
                    break;
                case Row.UseMuscleGoal:
                case Row.UseFatGoal:
                    d.Label = GoalLabel(muscle);
                    d.Role = ElementRole.Checkbox;
                    d.Check = RimbodyCompat.UsesGoal(comp, muscle) ? CheckState.Checked : CheckState.Unchecked;
                    d.Extras = CompatText.Flatten(CompatText.ModText(muscle ? "RimbodyGainGoalTooltip" : "RimbodyDietGoalTooltip"));
                    break;
                case Row.MuscleGoal:
                case Row.FatGoal:
                    d.Label = GoalLabel(muscle);
                    FillNumber(d, RimbodyCompat.Goal(comp, muscle), true);
                    break;
                case Row.Fatigue:
                    string fatigue = RimbodyCompat.FatigueText(comp);
                    d.Label = CompatText.Flatten(CompatText.AfterFirstParagraph(fatigue));
                    d.Extras = CompatText.Flatten(CompatText.FirstParagraph(fatigue));
                    d.ReadOnly = true;
                    break;
                case Row.Exhaustion:
                    string exhaustion = RimbodyCompat.ExhaustionText(comp);
                    d.Label = CompatText.Flatten(CompatText.FirstParagraph(exhaustion));
                    d.Extras = CompatText.Flatten(CompatText.AfterFirstParagraph(exhaustion));
                    d.ReadOnly = true;
                    break;
            }
            return d;
        }

        private static void FillNumber(ElementDescription d, float value, bool adjustable)
        {
            d.Value = Math.Round(value, 1).ToString();
            if (!adjustable)
            {
                d.ReadOnly = true;
                return;
            }
            d.Role = ElementRole.Slider;
            d.AtMinimum = value <= 0f;
            d.AtMaximum = value >= RimbodyCompat.MaxAmount;
            d.EntersEditOnAccept = true;
        }

        private static string GoalLabel(bool muscle)
        {
            return muscle
                ? "RimWorldAccess.Compat.Rimbody.MuscleGoal".Translate()
                : "RimWorldAccess.Compat.Rimbody.FatGoal".Translate();
        }

        protected override bool IncludeCapturedExtrasRegion => true;

        protected internal override Rect FocusedContentRect()
        {
            ListModel region = Model.RegionIndex == 0 ? Model.CurrentRegion : null;
            if (region == null || region.IsEmpty || region.Index >= rows.Count)
                return default(Rect);
            Row row = rows[region.Index];
            bool muscle = IsMuscle(row);
            switch (row)
            {
                case Row.Muscle:
                case Row.Fat:
                    return FindCapturedWidgetRect(WidgetKind.Label, AmountCaption(muscle), 0);
                // The boxes and sliders are captionless, muscle drawn first.
                case Row.UseMuscleGoal:
                case Row.UseFatGoal:
                    return FindCapturedWidgetRect(WidgetKind.Checkbox, "", muscle ? 0 : 1);
                case Row.MuscleGoal:
                case Row.FatGoal:
                    return FindCapturedWidgetRect(WidgetKind.Slider, "", !muscle && RimbodyCompat.UsesGoal(comp, true) ? 1 : 0);
                default:
                    // Bare textures, so the rects are DrawRimbodyCard's own tooltip regions.
                    Rect picture = row == Row.Fatigue ? new Rect(205f, 8f, 50f, 39f) : new Rect(258f, 8f, 9f, 39f);
                    picture.position += window.windowRect.position + new Vector2(Window.StandardMargin, Window.StandardMargin);
                    return picture;
            }
        }

        private static string AmountCaption(bool muscle)
        {
            return CompatText.ModText(muscle ? "RimbodyMuscleMass" : "RimbodyBodyFat") + ": ";
        }

        private static bool IsMuscle(Row row)
        {
            return row == Row.Muscle || row == Row.UseMuscleGoal || row == Row.MuscleGoal;
        }

        private static bool IsAmount(Row row)
        {
            return row == Row.Muscle || row == Row.Fat;
        }

        private static bool CanAdjust(Row row)
        {
            return row == Row.MuscleGoal || row == Row.FatGoal || (IsAmount(row) && RimbodyCompat.EditMode);
        }

        protected override bool CanAdjustContentItem(int region, int index)
        {
            return index < rows.Count && CanAdjust(rows[index]);
        }

        protected override void AdjustContentItem(int region, int index, int direction)
        {
            Row row = rows[index];
            SetNumber(row, SliderStep.Stepped(GetNumber(row), direction, 0f, RimbodyCompat.MaxAmount, -1f));
            SoundDefOf.DragSlider.PlayOneShotOnCamera();
            AnnounceStateChange(index);
        }

        protected override void ActivateContentItem(int region, int index)
        {
            Row row = rows[index];
            if (row == Row.UseMuscleGoal || row == Row.UseFatGoal)
            {
                bool muscle = IsMuscle(row);
                RimbodyCompat.ToggleGoal(comp, muscle);
                (RimbodyCompat.UsesGoal(comp, muscle) ? SoundDefOf.Checkbox_TurnedOn : SoundDefOf.Checkbox_TurnedOff)
                    .PlayOneShotOnCamera();
                RefreshModel();
                AnnounceStateChange(index);
            }
            else if (CanAdjust(row))
            {
                CharEdNumericEntry.OpenFloat(editSession, DescribeContentItem(region, index).Label,
                    GetNumber(row).ToString("0.#", CultureInfo.InvariantCulture),
                    new TextFieldSpec(labelKey: null, minLength: 0, allowedChars: CharEdNumericEntry.UnsignedFloat),
                    0f, RimbodyCompat.MaxAmount,
                    value => SetNumber(row, value),
                    onExit: RefreshModel);
            }
            else
            {
                AnnounceCurrentItem();
            }
        }

        private float GetNumber(Row row)
        {
            return IsAmount(row) ? RimbodyCompat.Amount(comp, IsMuscle(row)) : RimbodyCompat.Goal(comp, IsMuscle(row));
        }

        private void SetNumber(Row row, float value)
        {
            if (IsAmount(row))
                RimbodyCompat.SetAmount(comp, IsMuscle(row), value);
            else
                RimbodyCompat.SetGoal(comp, IsMuscle(row), value);
        }

        private void AnnounceStateChange(int index)
        {
            TolkHelper.SpeakData(AnnouncementComposer.ComposeStateChange(
                DescribeContentItem(0, index), TranslatedShellVocabulary.Instance));
        }

        protected override IReadOnlyList<ScreenAction> DeclaredActions
        {
            get
            {
                actions.Clear();
                if (RimbodyCompat.EditMode && comp != null)
                {
                    actions.Add(new ScreenAction("RimWorldAccess.Compat.Rimbody.RefreshBodyType".Translate(), RefreshBodyType,
                        tooltip: CompatText.Flatten(CompatText.ModText("RimbodyRefreshTooltip"))));
                }
                actions.Add(new ScreenAction("CloseButton".Translate(), () => window.Close()));
                return actions;
            }
        }

        /// <summary>The edit mode button is a toggle whose only state is its caption, so a flip speaks the new one.</summary>
        protected override void OnCapturedButtonPass()
        {
            if (editMode == RimbodyCompat.EditMode)
                return;
            editMode = !editMode;
            RefreshModel();
            TolkHelper.SpeakData(CompatText.ModText(editMode ? "Rimbody_EditModeOff" : "Rimbody_EditModeOn"));
        }

        private void RefreshBodyType()
        {
            SoundDefOf.Tick_Low.PlayOneShotOnCamera();
            RimbodyCompat.ResetBody(comp);
        }
    }
}
