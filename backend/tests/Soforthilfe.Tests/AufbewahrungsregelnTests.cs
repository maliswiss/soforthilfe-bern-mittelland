using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Aufbewahrung;

namespace Soforthilfe.Tests;

/// <summary>
/// Befristung der Standortdaten: Adresse und Kontaktdaten bis zum Ende der Frist nach dem Abschluss, danach wird die
/// Adresse gelöscht; nach Abbruch oder Notfall-Stopp sofort. Dazu die übrigen Aufbewahrungsfristen.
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

    [Theory]
    [InlineData(AnfrageStatus.Erledigt, true)]
    [InlineData(AnfrageStatus.Abgebrochen, true)]
    [InlineData(AnfrageStatus.Notfallgestoppt, true)]
    [InlineData(AnfrageStatus.Offen, false)]
    [InlineData(AnfrageStatus.Vorgeschlagen, false)]
    [InlineData(AnfrageStatus.Angenommen, false)]
    [InlineData(AnfrageStatus.Unterwegs, false)]
    public void Nur_beendete_Anfragen_verlieren_Inhalte(AnfrageStatus status, bool beendet) =>
        Assert.Equal(beendet, Aufbewahrungsregeln.InhaltLoeschen(status, null, Erledigt, Erledigt.AddYears(1), 90));

    [Fact]
    public void Inhalte_nach_90_Tagen_ab_dem_Abschluss()
    {
        var erstellt = Erledigt.AddDays(-30);
        Assert.False(Aufbewahrungsregeln.InhaltLoeschen(AnfrageStatus.Erledigt, Erledigt, erstellt, Erledigt.AddDays(89), 90));
        Assert.True(Aufbewahrungsregeln.InhaltLoeschen(AnfrageStatus.Erledigt, Erledigt, erstellt, Erledigt.AddDays(90), 90));
    }

    [Fact]
    public void Ohne_Abschluss_zaehlt_die_Erfassung()
    {
        Assert.Equal(Erledigt, Aufbewahrungsregeln.Bezugszeitpunkt(null, Erledigt));
        Assert.True(Aufbewahrungsregeln.InhaltLoeschen(AnfrageStatus.Abgebrochen, null, Erledigt, Erledigt.AddDays(90), 90));
    }

    [Fact]
    public void Abrechnung_zehn_Jahre_danach_die_ganze_Anfrage()
    {
        Assert.False(Aufbewahrungsregeln.AnfrageLoeschen(AnfrageStatus.Erledigt, Erledigt, Erledigt, Erledigt.AddYears(10).AddDays(-1), 10));
        Assert.True(Aufbewahrungsregeln.AnfrageLoeschen(AnfrageStatus.Erledigt, Erledigt, Erledigt, Erledigt.AddYears(10), 10));
        Assert.False(Aufbewahrungsregeln.AnfrageLoeschen(AnfrageStatus.Offen, null, Erledigt, Erledigt.AddYears(20), 10));
    }

    [Fact]
    public void Nur_abgelehnte_Nachweise_nach_der_Frist_loeschen()
    {
        Assert.True(Aufbewahrungsregeln.NachweisLoeschen(Verifizierungsstatus.Abgelehnt, Erledigt, Erledigt.AddDays(90), 90));
        Assert.False(Aufbewahrungsregeln.NachweisLoeschen(Verifizierungsstatus.Abgelehnt, Erledigt, Erledigt.AddDays(89), 90));
        Assert.False(Aufbewahrungsregeln.NachweisLoeschen(Verifizierungsstatus.Verifiziert, Erledigt, Erledigt.AddYears(5), 90));
        Assert.False(Aufbewahrungsregeln.NachweisLoeschen(Verifizierungsstatus.InPruefung, null, Erledigt.AddYears(5), 90));
    }

    [Fact]
    public void Standardfristen()
    {
        var standard = AufbewahrungEinstellungen.Standard;
        Assert.Equal((7, 90, 90, 365, 10), (standard.AdresseTage, standard.InhaltTage, standard.NachweisTage, standard.ProtokollTage, standard.AbrechnungJahre));
        Assert.Equal(TimeSpan.FromHours(1), standard.Pruefintervall);
        Assert.Same(standard, standard.Geprueft());
    }

    [Theory]
    [InlineData(0, 90, 90, 365, 10, 60)]
    [InlineData(7, 5, 90, 365, 10, 60)]
    [InlineData(7, 90, 0, 365, 10, 60)]
    [InlineData(7, 90, 90, 0, 10, 60)]
    [InlineData(7, 90, 90, 365, 0, 60)]
    [InlineData(7, 90, 90, 365, 10, 0)]
    public void Ungueltige_Einstellungen_verhindern_den_Start(int adresse, int inhalt, int nachweis, int protokoll, int jahre, int minuten) =>
        Assert.Throws<InvalidOperationException>(() =>
            new AufbewahrungEinstellungen(adresse, inhalt, nachweis, protokoll, jahre, TimeSpan.FromMinutes(minuten)).Geprueft());

    [Fact]
    public void Protokoll_nennt_nur_Anzahlen_mit_Loeschungen()
    {
        var ergebnis = new BereinigungErgebnis(1, 2, 3, 0, 0, 0, 0) + new BereinigungErgebnis(0, 0, 0, 0, 1, 0, 0);
        Assert.Equal("Adressen: 1, Inhalte: 2, Nachrichten: 3, Nachweise: 1", ergebnis.Detail());
        Assert.Equal(7, ergebnis.Gesamt);
    }
}
