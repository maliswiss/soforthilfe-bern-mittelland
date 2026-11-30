using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Matching;
using Soforthilfe.Dienste.Vermittlung;

namespace Soforthilfe.Tests;

/// <summary>
/// «Suche erweitern»: doppelter Radius bis höchstens 50 km, Radius einer Anfrage und automatische Erweiterung,
/// wenn alle Angefragten abgesagt haben.
/// </summary>
public sealed class SucheErweiternTests
{
    [Theory]
    [InlineData(5, 10)]
    [InlineData(10, 20)]
    [InlineData(15, 30)]
    [InlineData(20, 40)]
    [InlineData(30, 50)]
    [InlineData(40, 50)]
    public void Erweitern_verdoppelt_den_Radius_hoechstens_bis_50_km(int vorher, int nachher) =>
        Assert.Equal(nachher, Suchradius.Erweitert(vorher));

    [Theory]
    [InlineData(5, true)]
    [InlineData(40, true)]
    [InlineData(50, false)]
    public void Bei_50_km_ist_die_Grenze_erreicht(int aktuell, bool erwartet) =>
        Assert.Equal(erwartet, Suchradius.KannErweitern(aktuell));

    [Fact]
    public void Ohne_Erweiterung_gilt_der_Radius_der_Dringlichkeit()
    {
        var anfrage = new Anfrage { Postleitzahl = "3011", Ort = "Bern", Prioritaet = Prioritaet.Mittel };
        Assert.Equal(Suchradius.MittelKm, Suchradius.FuerAnfrage(anfrage));
    }

    [Fact]
    public void Nach_der_Erweiterung_gilt_der_erweiterte_Radius()
    {
        var anfrage = new Anfrage { Postleitzahl = "3011", Ort = "Bern", Prioritaet = Prioritaet.Mittel, SuchradiusKm = 20 };
        Assert.Equal(20, Suchradius.FuerAnfrage(anfrage));
    }

    [Fact]
    public void Alle_abgesagt_erweitert_die_Suche() =>
        Assert.True(Vermittlungsregeln.AlleAbgesagt([Vorschlagsstatus.Abgelehnt, Vorschlagsstatus.Abgelehnt]));

    [Fact]
    public void Solange_jemand_angefragt_ist_bleibt_der_Radius() =>
        Assert.False(Vermittlungsregeln.AlleAbgesagt([Vorschlagsstatus.Abgelehnt, Vorschlagsstatus.Benachrichtigt]));

    [Fact]
    public void Solange_jemand_anzufragen_ist_bleibt_der_Radius() =>
        Assert.False(Vermittlungsregeln.AlleAbgesagt([Vorschlagsstatus.Abgelehnt, Vorschlagsstatus.Vorgeschlagen]));

    [Fact]
    public void Ohne_Vorschlaege_keine_automatische_Erweiterung() =>
        Assert.False(Vermittlungsregeln.AlleAbgesagt([]));
}
