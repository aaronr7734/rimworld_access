using Xunit;

namespace RimWorldAccess.Tests
{
    public class MarkupStrippingTests
    {
        [Theory]
        [InlineData("<b>Bold</b> and <color=#DCFFAFFF>green</color>", "Bold and green")]
        [InlineData("(*Name)Emmie(/Name) left", "Emmie left")]
        [InlineData("Target: <\u200b 501 (3 <color=#DCFFAFFF>colonists</color>)", "Target: <\u200b 501 (3 colonists)")]
        [InlineData("if <= 5 or > 9", "if <= 5 or > 9")]
        [InlineData("plain (as is)", "plain (as is)")]
        [InlineData("", "")]
        [InlineData(null, null)]
        public void StripsMarkupButKeepsComparisons(string text, string expected)
        {
            Assert.Equal(expected, text.StripTags());
        }
    }
}
