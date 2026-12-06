using System;
using System.Collections.Generic;
using System.Linq;
using RimWorldAccess.Shell;
using UnityEngine;

namespace RimWorldAccess.Tests.Shell;

public sealed class ChordLayoutTests : IDisposable
{
    // Unshifted character per US-position key; letters not listed type themselves. Null = dead key.
    private static readonly Dictionary<KeyCode, string> PcAzerty = new Dictionary<KeyCode, string>
    {
        [KeyCode.BackQuote] = "²", [KeyCode.Minus] = ")", [KeyCode.Equals] = "=",
        [KeyCode.Q] = "a", [KeyCode.W] = "z", [KeyCode.LeftBracket] = null, [KeyCode.RightBracket] = "$",
        [KeyCode.A] = "q", [KeyCode.Semicolon] = "m", [KeyCode.Quote] = "ù", [KeyCode.Backslash] = "*",
        [KeyCode.Z] = "w", [KeyCode.M] = ",", [KeyCode.Comma] = ";", [KeyCode.Period] = ":", [KeyCode.Slash] = "!",
    };

    private static readonly Dictionary<KeyCode, string> MacFrench = new Dictionary<KeyCode, string>
    {
        [KeyCode.BackQuote] = "@", [KeyCode.Minus] = ")", [KeyCode.Equals] = "-",
        [KeyCode.Q] = "a", [KeyCode.W] = "z", [KeyCode.LeftBracket] = null, [KeyCode.RightBracket] = "$",
        [KeyCode.A] = "q", [KeyCode.Semicolon] = "m", [KeyCode.Quote] = "ù", [KeyCode.Backslash] = "`",
        [KeyCode.Z] = "w", [KeyCode.M] = ",", [KeyCode.Comma] = ";", [KeyCode.Period] = ":", [KeyCode.Slash] = "=",
    };

    private static readonly Dictionary<KeyCode, string> Qwertz = new Dictionary<KeyCode, string>
    {
        [KeyCode.BackQuote] = null, [KeyCode.Minus] = "ß", [KeyCode.Equals] = null,
        [KeyCode.Y] = "z", [KeyCode.Z] = "y", [KeyCode.LeftBracket] = "ü", [KeyCode.RightBracket] = "+",
        [KeyCode.Semicolon] = "ö", [KeyCode.Quote] = "ä", [KeyCode.Backslash] = "#", [KeyCode.Slash] = "-",
    };

    private static readonly Dictionary<KeyCode, string> Dvorak = new Dictionary<KeyCode, string>
    {
        [KeyCode.Minus] = "[", [KeyCode.Equals] = "]",
        [KeyCode.Q] = "'", [KeyCode.W] = ",", [KeyCode.E] = ".", [KeyCode.R] = "p", [KeyCode.T] = "y",
        [KeyCode.Y] = "f", [KeyCode.U] = "g", [KeyCode.I] = "c", [KeyCode.O] = "r", [KeyCode.P] = "l",
        [KeyCode.LeftBracket] = "/", [KeyCode.RightBracket] = "=",
        [KeyCode.S] = "o", [KeyCode.D] = "e", [KeyCode.F] = "u", [KeyCode.G] = "i", [KeyCode.H] = "d",
        [KeyCode.J] = "h", [KeyCode.K] = "t", [KeyCode.L] = "n", [KeyCode.Semicolon] = "s", [KeyCode.Quote] = "-",
        [KeyCode.Z] = ";", [KeyCode.X] = "q", [KeyCode.C] = "j", [KeyCode.V] = "k", [KeyCode.B] = "x",
        [KeyCode.N] = "b", [KeyCode.Comma] = "w", [KeyCode.Period] = "v", [KeyCode.Slash] = "z",
    };

    private static readonly Dictionary<KeyCode, string> UsQwerty = new Dictionary<KeyCode, string>();

    private static readonly Dictionary<string, Dictionary<KeyCode, string>> Layouts = new Dictionary<string, Dictionary<KeyCode, string>>
    {
        ["us"] = UsQwerty, ["pc-azerty"] = PcAzerty, ["mac-french"] = MacFrench, ["qwertz"] = Qwertz, ["dvorak"] = Dvorak,
    };

    private static readonly KeyCode[] PrintableKeys = Enumerable.Range(0, 26).Select(i => KeyCode.A + i)
        .Concat(new[]
        {
            KeyCode.BackQuote, KeyCode.Minus, KeyCode.Equals, KeyCode.LeftBracket, KeyCode.RightBracket,
            KeyCode.Backslash, KeyCode.Semicolon, KeyCode.Quote, KeyCode.Comma, KeyCode.Period, KeyCode.Slash,
        }).ToArray();

    public void Dispose()
    {
        ChordLayout.LabelSource = null;
    }

    private static void Use(Dictionary<KeyCode, string> layout)
    {
        ChordLayout.LabelSource = key =>
        {
            if (layout.TryGetValue(key, out string text))
                return text?.ToUpperInvariant();
            return ((char)key).ToString().ToUpperInvariant();
        };
    }

    [Fact]
    public void NoLayoutAnswer_IsIdentity()
    {
        ChordLayout.LabelSource = null;
        Assert.Equal(KeyCode.W, ChordLayout.ToChordKey(KeyCode.W));
        Assert.Equal(KeyCode.Z, ChordLayout.ToPositional(KeyCode.Z));
    }

    [Theory]
    [InlineData(KeyCode.W, KeyCode.Z)]
    [InlineData(KeyCode.Z, KeyCode.W)]
    [InlineData(KeyCode.Q, KeyCode.A)]
    [InlineData(KeyCode.A, KeyCode.Q)]
    [InlineData(KeyCode.Semicolon, KeyCode.M)]
    [InlineData(KeyCode.M, KeyCode.Comma)]
    [InlineData(KeyCode.Comma, KeyCode.Semicolon)]
    [InlineData(KeyCode.Period, KeyCode.Period)]
    [InlineData(KeyCode.Minus, KeyCode.Minus)]
    [InlineData(KeyCode.F, KeyCode.F)]
    [InlineData(KeyCode.Alpha1, KeyCode.Alpha1)]
    [InlineData(KeyCode.Return, KeyCode.Return)]
    public void PcAzerty_FollowsPrintedKeys(KeyCode positional, KeyCode chord)
    {
        Use(PcAzerty);
        Assert.Equal(chord, ChordLayout.ToChordKey(positional));
    }

    [Fact]
    public void MacFrench_KeyTypingNoChordCharacterYieldsToTheKeyThatTypesIt()
    {
        Use(MacFrench);
        Assert.Equal(KeyCode.Minus, ChordLayout.ToChordKey(KeyCode.Equals));
        Assert.Equal(KeyCode.None, ChordLayout.ToChordKey(KeyCode.Minus));
        Assert.Equal(KeyCode.Equals, ChordLayout.ToPositional(KeyCode.Minus));
    }

    [Fact]
    public void Qwertz_SwapsYAndZ()
    {
        Use(Qwertz);
        Assert.Equal(KeyCode.Z, ChordLayout.ToChordKey(KeyCode.Y));
        Assert.Equal(KeyCode.Y, ChordLayout.ToChordKey(KeyCode.Z));
    }

    [Theory]
    [InlineData("us")]
    [InlineData("pc-azerty")]
    [InlineData("mac-french")]
    [InlineData("qwertz")]
    [InlineData("dvorak")]
    public void EveryLayout_MapsInjectivelyAndInvertsAndLeavesDigits(string name)
    {
        Use(Layouts[name]);
        var seen = new HashSet<KeyCode>();
        foreach (KeyCode positional in PrintableKeys)
        {
            KeyCode chord = ChordLayout.ToChordKey(positional);
            if (chord == KeyCode.None)
                continue;
            Assert.True(seen.Add(chord), name + ": two keys name " + chord);
            Assert.Equal(positional, ChordLayout.ToPositional(chord));
        }
        for (KeyCode digit = KeyCode.Alpha0; digit <= KeyCode.Alpha9; digit++)
            Assert.Equal(digit, ChordLayout.ToChordKey(digit));
    }

    [Fact]
    public void UsQwerty_IsIdentity()
    {
        Use(UsQwerty);
        foreach (KeyCode key in PrintableKeys)
            Assert.Equal(key, ChordLayout.ToChordKey(key));
    }
}
