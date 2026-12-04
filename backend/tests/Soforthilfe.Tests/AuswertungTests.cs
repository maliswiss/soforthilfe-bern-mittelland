using Soforthilfe.Dienste.Auswertung;

namespace Soforthilfe.Tests;

/// <summary>
/// Auswertung: Zeitraum aus Art und Tag in Schweizer Zeit und Median der Minuten bis zur Zusage.
/// </summary>
public sealed class AuswertungTests
{
    private static readonly DateOnly Heute = new(2026, 12, 4);

    [Fact]
    public void Tag_Woche_und_Monat()
    {
        Assert.Equal(new Zeitraum("tag", Heute, new DateOnly(2026, 12, 5)), Zeitraum.Bestimmen("tag", null, Heute));
        Assert.Equal(new Zeitraum("woche", new DateOnly(2026, 11, 28), new DateOnly(2026, 12, 5)), Zeitraum.Bestimmen("Woche", null, Heute));
        Assert.Equal(new Zeitraum("monat", new DateOnly(2026, 2, 1), new DateOnly(2026, 3, 1)), Zeitraum.Bestimmen("monat", new DateOnly(2026, 2, 14), Heute));
        Assert.Equal(new DateOnly(2026, 12, 4), Zeitraum.Bestimmen(null, null, Heute)!.BisInklusive);
    }

    [Theory]
    [InlineData("jahr")]
    [InlineData("")]
    [InlineData("tage")]
    public void Unbekannte_Art_ergibt_keinen_Zeitraum(string art) =>
        Assert.Null(Zeitraum.Bestimmen(art, null, Heute));

    [Fact]
    public void Tagesbeginn_in_Schweizer_Zeit_im_Winter_und_im_Sommer()
    {
        Assert.Equal(new DateTimeOffset(2026, 12, 3, 23, 0, 0, TimeSpan.Zero), Zeitraum.TagesbeginnUtc(new DateOnly(2026, 12, 4)));
        Assert.Equal(new DateTimeOffset(2026, 7, 3, 22, 0, 0, TimeSpan.Zero), Zeitraum.TagesbeginnUtc(new DateOnly(2026, 7, 4)));
    }

    [Fact]
    public void Heute_wechselt_um_Mitternacht_Schweizer_Zeit() =>
        Assert.Equal(new DateOnly(2026, 12, 5), Zeitraum.Heute(new DateTimeOffset(2026, 12, 4, 23, 30, 0, TimeSpan.Zero)));

    [Fact]
    public void Median_in_ganzen_Minuten()
    {
        Assert.Null(AuswertungDienst.Median([]));
        Assert.Equal(7, AuswertungDienst.Median([7.2]));
        Assert.Equal(5, AuswertungDienst.Median([2, 9, 5]));
        Assert.Equal(6, AuswertungDienst.Median([2, 5, 6, 30]));
    }
}
