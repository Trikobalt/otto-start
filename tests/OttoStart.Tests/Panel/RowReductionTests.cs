using OttoStart.Panel;

namespace OttoStart.Tests.Panel;

/// <summary>The row-reduction decision (round-3 handoff §6): the most rows from the setting down to 1 with the whole button stack visible.</summary>
public class RowReductionTests
{
    // Each Pinned row is 100 tall; the All block starts at baseTop + rows x 100.
    private static Func<int, double> Layout(double baseTop) => rows => baseTop + rows * 100;

    [Theory]
    [InlineData(5, 774, 100, 5)]   // 100 + 500 + 154 = 754 <= 774
    [InlineData(5, 774, 140, 4)]   // 5 rows: 794 > 774; 4 rows: 694
    [InlineData(5, 774, 340, 2)]   // 2 rows: 340 + 200 + 154 = 694; 3 rows: 794
    [InlineData(5, 774, 520, 1)]   // only the floor is left
    [InlineData(5, 300, 520, 1)]   // nothing fits: never below 1
    [InlineData(1, 100, 900, 1)]
    [InlineData(0, 774, 100, 1)]   // a nonsense setting still gives 1
    public void ChoosesTheLargestRowCountThatFits(int rowsMax, double viewport, double baseTop, int expected) =>
        Assert.Equal(expected, RowReduction.Choose(rowsMax, viewport, Layout(baseTop)));

    [Fact]
    public void Fits_IsInclusive_OfTheStackHeight()
    {
        Assert.True(RowReduction.Fits(620, 774));  // 620 + 154 = 774
        Assert.False(RowReduction.Fits(620.5, 774));
        Assert.Equal(154, RowReduction.StackHeight); // 3 x 40 + 2 x 6 + 8 + 14
    }

    [Fact]
    public void MeasuresFromTheSettingDown_AndStopsAtTheFirstFit()
    {
        var asked = new List<int>();
        var rows = RowReduction.Choose(5, 774, r =>
        {
            asked.Add(r);
            return 140 + r * 100;
        });
        Assert.Equal(4, rows);
        Assert.Equal([5, 4], asked);
    }

    [Fact]
    public void OneRowIsTheFloor_ItIsNeverMeasured()
    {
        var asked = new List<int>();
        Assert.Equal(1, RowReduction.Choose(3, 10, r =>
        {
            asked.Add(r);
            return 1000;
        }));
        Assert.Equal([3, 2], asked);
    }
}
