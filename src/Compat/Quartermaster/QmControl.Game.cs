using System;
using RimWorld;
using RimWorldAccess.Shell;
using UnityEngine;
using Verse.Sound;

namespace RimWorldAccess
{
    /// <summary>One control row of a Quartermaster window: how it reads, what Enter and Left/Right do, and where it is drawn.</summary>
    internal sealed class QmControl
    {
        public Action<ElementDescription> Describe;
        public Action Activate;
        public Action<int> Adjust;
        public Func<Rect> Ring;

        /// <summary>The activation opens something that speaks for itself, so no state change is announced.</summary>
        public bool OpensUi;

        public ElementDescription Description()
        {
            var d = new ElementDescription();
            Describe(d);
            return d;
        }

        public static QmControl Check(string label, string tip, Func<bool> get, Action toggle, Func<Rect> ring, bool disabled = false)
        {
            return new QmControl
            {
                Describe = d =>
                {
                    d.Label = label;
                    d.Role = ElementRole.Checkbox;
                    d.Check = get() ? CheckState.Checked : CheckState.Unchecked;
                    d.Disabled = disabled;
                    d.Extras = tip;
                },
                Activate = disabled ? (Action)null : () =>
                {
                    bool before = get();
                    toggle();
                    if (get() != before) // a refusal plays its own
                        (get() ? SoundDefOf.Checkbox_TurnedOn : SoundDefOf.Checkbox_TurnedOff).PlayOneShotOnCamera();
                },
                Ring = ring,
            };
        }

        public static QmControl Choice(string label, string tip, ElementRole role, Func<bool> selected, Action select, Func<Rect> ring)
        {
            return new QmControl
            {
                Describe = d =>
                {
                    d.Label = label;
                    d.Role = role;
                    d.Selected = selected();
                    d.Extras = tip;
                },
                Activate = () =>
                {
                    if (!selected())
                        select();
                },
                Ring = ring,
            };
        }

        /// <summary>A whole-number slider: Left and Right step it, Enter types a number.</summary>
        public static QmControl IntSlider(TextFieldEditSession session, string label, string tip, int min, int max,
            Func<int> get, Action<int> set, Func<Rect> ring, Action announce)
        {
            return new QmControl
            {
                Describe = d =>
                {
                    d.Label = label;
                    d.Role = ElementRole.Slider;
                    d.Value = get().ToString();
                    d.AtMinimum = get() <= min;
                    d.AtMaximum = get() >= max;
                    d.EntersEditOnAccept = true;
                    d.Extras = tip;
                },
                Adjust = direction => set(Mathf.Clamp(get() + direction, min, max)),
                Activate = () => CharEdNumericEntry.OpenInt(session, label, get(), min, max, set, announce),
                OpensUi = true,
                Ring = ring,
            };
        }

        public static QmControl TextField(TextFieldEditSession session, string label, string tip,
            Func<string> get, Action<string> set, Func<Rect> ring, Action announce, TextFieldSpec spec = null)
        {
            return new QmControl
            {
                Describe = d =>
                {
                    d.Label = label;
                    d.Role = ElementRole.TextField;
                    d.Value = get();
                    d.ValueBlank = string.IsNullOrEmpty(get());
                    d.EntersEditOnAccept = true;
                    d.Extras = tip;
                },
                Activate = () => session.EnterEdit(get() ?? "", spec ?? new TextFieldSpec(labelKey: null, minLength: 0), label, set, announce),
                OpensUi = true,
                Ring = ring,
            };
        }
    }
}
