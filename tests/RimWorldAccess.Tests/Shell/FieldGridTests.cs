using System.Linq;
using RimWorldAccess.Shell;
using Xunit;

namespace RimWorldAccess.Tests.Shell;

public class FieldGridTests
{
    private static LineBox Box(float x, float y, float width, float height)
    {
        return new LineBox { X = x, Y = y, Width = width, Height = height };
    }

    // Colony Manager Redux's animal counts: Female and Male over Adult and Juvenile.
    private static readonly LineBox[] Fields =
    {
        Box(858f, 342f, 199f, 28f), Box(1059f, 342f, 199f, 28f),
        Box(858f, 372f, 199f, 28f), Box(1059f, 372f, 199f, 28f),
    };

    private static readonly LineBox[] Labels =
    {
        Box(857f, 321f, 201f, 20f), Box(1058f, 321f, 201f, 20f),
        Box(756f, 341f, 101f, 30f), Box(756f, 371f, 101f, 30f),
    };

    [Fact]
    public void NamesEveryFieldByItsRowAndColumn()
    {
        FieldGridHeadings[] headings = FieldGrid.Compute(Fields, Labels);
        Assert.Equal(new[] { 2, 2, 3, 3 }, headings.Select(h => h.Row));
        Assert.Equal(new[] { 0, 1, 0, 1 }, headings.Select(h => h.Column));
    }

    [Fact]
    public void LeavesAGridWithAMissingHeadingAlone()
    {
        Assert.All(FieldGrid.Compute(Fields, Labels.Skip(1).ToArray()), h => Assert.Equal(-1, h.Row));
        Assert.All(FieldGrid.Compute(Fields, Labels.Take(3).ToArray()), h => Assert.Equal(-1, h.Row));
    }

    [Fact]
    public void LeavesASingleLineOfFieldsAlone()
    {
        Assert.All(FieldGrid.Compute(Fields.Take(2).ToArray(), Labels), h => Assert.Equal(-1, h.Column));
    }

    [Fact]
    public void LeavesALabelledColumnOfFieldsAlone()
    {
        LineBox[] column = { Fields[0], Fields[2] };
        Assert.All(FieldGrid.Compute(column, Labels), h => Assert.Equal(-1, h.Row));
    }
}
