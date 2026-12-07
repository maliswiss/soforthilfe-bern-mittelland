using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Aufbewahrung;

namespace Soforthilfe.Tests;

/// <summary>
/// Befristung der Standortdaten: Adresse und Kontaktdaten bis zum Ende der Frist nach dem Abschluss, danach wird die
/// Adresse gelöscht; nach Abbruch oder Notfall-Stopp sofort.
/// </summary>
public sealed class AufbewahrungsregelnTests
{
    private static readonly DateTimeOffset Erledigt = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Kontakt_bis_sieben_Tage_nach_dem_Abschluss() =>
        Assert.Equal(Erledigt.AddDays(7), Aufbewahrungsregeln.KontaktBis(Erledigt, 7));

    [Fact]
    public void Vor_dem_Abschluss_ohne_Ende() =>
        Assert.Null(Aufbewahrungsregeln.KontaktBis(null, 7));

    [Fact]
    public void Kontakt_sichtbar_bis_kurz_vor_dem_Ende_der_Frist()
    {
        var bis = Aufbewahrungsregeln.KontaktBis(Erledigt, 7);
        Assert.True(Aufbewahrungsregeln.KontaktSichtbar(true, bis, Erledigt.AddDays(7).AddMinutes(-1)));
        Assert.False(Aufbewahrungsregeln.KontaktSichtbar(true, bis, Erledigt.AddDays(7)));
    }

    [Fact]
    public void Laufender_Einsatz_zeigt_den_Kontakt_ohne_Ende() =>
        Assert.True(Aufbewahrungsregeln.KontaktSichtbar(true, null, Erledigt.AddYears(1)));

    [Fact]
    public void Ohne_Freigabe_nie_ein_Kontakt() =>
        Assert.False(Aufbewahrungsregeln.KontaktSichtbar(false, null, Erledigt));

    [Theory]
    [InlineData(AnfrageStatus.Abgebrochen)]
    [InlineData(AnfrageStatus.Notfallgestoppt)]
    public void Adresse_nach_Abbruch_oder_Notfall_sofort_loeschen(AnfrageStatus status) =>
        Assert.True(Aufbewahrungsregeln.AdresseLoeschen(status, null, Erledigt, 7));

    [Theory]
    [InlineData(AnfrageStatus.Offen)]
    [InlineData(AnfrageStatus.Vorgeschlagen)]
    [InlineData(AnfrageStatus.Angenommen)]
    [InlineData(AnfrageStatus.Unterwegs)]
    public void Offene_und_laufende_Anfragen_behalten_die_Adresse(AnfrageStatus status) =>
        Assert.False(Aufbewahrungsregeln.AdresseLoeschen(status, null, Erledigt.AddYears(1), 7));

    [Fact]
    public void Abgeschlossene_Anfrage_verliert_die_Adresse_nach_der_Frist()
    {
        Assert.False(Aufbewahrungsregeln.AdresseLoeschen(AnfrageStatus.Erledigt, Erledigt, Erledigt.AddDays(6), 7));
        Assert.True(Aufbewahrungsregeln.AdresseLoeschen(AnfrageStatus.Erledigt, Erledigt, Erledigt.AddDays(7), 7));
    }

    [Fact]
    public void Standard_sieben_Tage_und_stuendlich()
    {
        Assert.Equal(7, AufbewahrungEinstellungen.Standard.AdresseTage);
        Assert.Equal(TimeSpan.FromHours(1), AufbewahrungEinstellungen.Standard.Pruefintervall);
    }

    [Theory]
    [InlineData(0, 60)]
    [InlineData(7, 0)]
    public void Ungueltige_Einstellungen_verhindern_den_Start(int tage, int minuten) =>
        Assert.Throws<InvalidOperationException>(() =>
            new AufbewahrungEinstellungen(tage, TimeSpan.FromMinutes(minuten)).Geprueft());
}
