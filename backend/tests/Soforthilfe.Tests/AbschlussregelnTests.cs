using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Anfragestatus;

namespace Soforthilfe.Tests;

/// <summary>
/// Abschluss «Erledigt»: wann er möglich ist, wie der Auftragswert geprüft und die Vermittlungsgebühr berechnet wird.
/// </summary>
public sealed class AbschlussregelnTests
{
    [Theory]
    [InlineData(AnfrageStatus.Angenommen, true)]
    [InlineData(AnfrageStatus.Unterwegs, true)]
    [InlineData(AnfrageStatus.Vorgeschlagen, false)]
    [InlineData(AnfrageStatus.Erledigt, false)]
    [InlineData(AnfrageStatus.Abgebrochen, false)]
    public void Erledigt_nach_der_Zusage_und_vor_dem_Abschluss(AnfrageStatus status, bool erwartet) =>
        Assert.Equal(erwartet, Abschlussregeln.KannErledigen(status));

    [Theory]
    [InlineData("180", "180")]
    [InlineData("0", "0")]
    [InlineData("99.995", "100.00")]
    [InlineData("12.344", "12.34")]
    [InlineData("100000", "100000")]
    public void Kostenpflichtig_mit_Auftragswert_auf_Rappen_gerundet(string gemeldet, string gespeichert)
    {
        var (wert, fehler) = Abschlussregeln.AuftragswertPruefen(true, decimal.Parse(gemeldet, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Null(fehler);
        Assert.Equal(decimal.Parse(gespeichert, System.Globalization.CultureInfo.InvariantCulture), wert);
    }

    [Fact]
    public void Kostenpflichtig_ohne_Auftragswert_fehlt_er() =>
        Assert.Equal((null, StatusFehler.AuftragswertFehlt), Abschlussregeln.AuftragswertPruefen(true, null));

    [Theory]
    [InlineData("-0.01")]
    [InlineData("100000.01")]
    public void Ausserhalb_des_Bereichs(string gemeldet) =>
        Assert.Equal(StatusFehler.AuftragswertBereich,
            Abschlussregeln.AuftragswertPruefen(true, decimal.Parse(gemeldet, System.Globalization.CultureInfo.InvariantCulture)).Fehler);

    [Fact]
    public void Kostenlos_ohne_Auftragswert_gilt_null_Franken()
    {
        Assert.Equal((0m, null), Abschlussregeln.AuftragswertPruefen(false, null));
        Assert.Equal((0m, null), Abschlussregeln.AuftragswertPruefen(false, 0m));
    }

    [Fact]
    public void Kostenlos_mit_Auftragswert_ist_ein_Fehler() =>
        Assert.Equal(StatusFehler.KeinAuftragswertBeiKostenlos, Abschlussregeln.AuftragswertPruefen(false, 50m).Fehler);

    [Theory]
    [InlineData("180.56", "10", "18.06")]
    [InlineData("180.50", "10", "18.05")]
    [InlineData("0.05", "10", "0.01")]
    [InlineData("0.04", "10", "0.00")]
    [InlineData("0", "10", "0")]
    [InlineData("100000", "10", "10000")]
    [InlineData("215.50", "7.5", "16.16")]
    [InlineData("215.50", "0", "0")]
    public void Vermittlungsgebuehr_kaufmaennisch_auf_Rappen_gerundet(string auftragswert, string satz, string gebuehr)
    {
        var kultur = System.Globalization.CultureInfo.InvariantCulture;
        Assert.Equal(decimal.Parse(gebuehr, kultur),
            Abschlussregeln.GebuehrBerechnen(decimal.Parse(auftragswert, kultur), decimal.Parse(satz, kultur)));
    }

    [Fact]
    public void Ohne_Eintrag_gilt_ein_Satz_von_zehn_Prozent() =>
        Assert.Equal(10m, AbrechnungEinstellungen.Standard.Geprueft().GebuehrensatzProzent);

    [Theory]
    [InlineData("-0.01")]
    [InlineData("100.01")]
    public void Ungueltiger_Satz_verhindert_den_Start(string satz) =>
        Assert.Throws<InvalidOperationException>(() =>
            new AbrechnungEinstellungen(decimal.Parse(satz, System.Globalization.CultureInfo.InvariantCulture)).Geprueft());
}
