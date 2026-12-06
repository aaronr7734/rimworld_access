using System;
using System.Reflection;
using UnityEngine;

namespace RimWorldAccess.Shell
{
    /// <summary>
    /// Maps a positional key to the key a chord names. RimWorld 1.7 reports a key by its
    /// position on a US keyboard (vanilla bindings rely on that, so WASD stays put on every
    /// layout), while shell chords name the character printed on the key: "Z" must fire on
    /// the key labeled Z under AZERTY, which reports as W. The layout answer is vanilla's own
    /// key label (<c>UnityStubs.Internal.KeyboardLayout.Label</c>, what GenText.ToStringReadable
    /// shows); without it (1.6, where Unity already reports layout keys) the map is identity.
    ///
    /// Only letters and the US unshifted punctuation keys translate; digits stay positional.
    /// The map is injective: a key whose label types no chord key keeps its own position
    /// unless another key already types that character, and then it names no chord at all.
    ///
    /// PURE: links into the test project, which drives it through <see cref="LabelSource"/>.
    /// </summary>
    public static class ChordLayout
    {
        private static readonly KeyCode[] Translatable = BuildTranslatable();

        private static Func<KeyCode, string> labelSource;
        private static bool labelSourceResolved;

        /// <summary>The layout label of a positional key, or null when the layout cannot say.</summary>
        public static Func<KeyCode, string> LabelSource
        {
            get
            {
                if (!labelSourceResolved)
                {
                    labelSourceResolved = true;
                    labelSource = ResolveVanillaLabel();
                }
                return labelSource;
            }
            set
            {
                labelSource = value;
                labelSourceResolved = true;
            }
        }

        /// <summary>The key a chord matches for a press at <paramref name="positional"/>; None when that key names no chord.</summary>
        public static KeyCode ToChordKey(KeyCode positional)
        {
            Func<KeyCode, string> label = LabelSource;
            if (label == null || !IsTranslatable(positional))
                return positional;

            KeyCode typed = TypedKey(label, positional);
            if (typed != KeyCode.None)
                return typed;
            foreach (KeyCode other in Translatable)
            {
                if (other != positional && TypedKey(label, other) == positional)
                    return KeyCode.None;
            }
            return positional;
        }

        /// <summary>The positional key that <see cref="ToChordKey"/> maps to <paramref name="chordKey"/>, for physical-state polls.</summary>
        public static KeyCode ToPositional(KeyCode chordKey)
        {
            if (LabelSource == null || !IsTranslatable(chordKey))
                return chordKey;
            foreach (KeyCode positional in Translatable)
            {
                if (ToChordKey(positional) == chordKey)
                    return positional;
            }
            return chordKey;
        }

        // KeyCode values for printable keys are the key's unshifted US character.
        private static KeyCode TypedKey(Func<KeyCode, string> label, KeyCode positional)
        {
            string text = label(positional);
            if (text == null || text.Length != 1)
                return KeyCode.None;
            KeyCode typed = (KeyCode)char.ToLowerInvariant(text[0]);
            return IsTranslatable(typed) ? typed : KeyCode.None;
        }

        private static bool IsTranslatable(KeyCode key)
        {
            return Array.IndexOf(Translatable, key) >= 0;
        }

        private static KeyCode[] BuildTranslatable()
        {
            KeyCode[] punctuation =
            {
                KeyCode.BackQuote, KeyCode.Minus, KeyCode.Equals, KeyCode.LeftBracket,
                KeyCode.RightBracket, KeyCode.Backslash, KeyCode.Semicolon, KeyCode.Quote,
                KeyCode.Comma, KeyCode.Period, KeyCode.Slash,
            };
            KeyCode[] keys = new KeyCode[26 + punctuation.Length];
            for (int i = 0; i < 26; i++)
                keys[i] = KeyCode.A + i;
            punctuation.CopyTo(keys, 26);
            return keys;
        }

        private static Func<KeyCode, string> ResolveVanillaLabel()
        {
            try
            {
                MethodInfo method = Type.GetType("UnityStubs.Internal.KeyboardLayout, UnityStubs")
                    ?.GetMethod("Label", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(KeyCode) }, null);
                return method == null ? null : (Func<KeyCode, string>)Delegate.CreateDelegate(typeof(Func<KeyCode, string>), method);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
