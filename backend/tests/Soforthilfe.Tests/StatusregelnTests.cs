using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Anfragestatus;

namespace Soforthilfe.Tests;

/// <summary>
/// Status der Anfrage: «unterwegs» nur nach der Zusage, Abbruch bis zum Abschluss, Verlauf ohne doppelte Einträge.
/// </summary>
public sealed class StatusregelnTests
{
    [Fact]
    public void Unterwegs_nur_nach_der_Zusage() =>
        Assert.True(Statusregeln.KannUnterwegsMelden(AnfrageStatus.Angenommen));

    [Theory]
    [InlineData(AnfrageStatus.Offen)]
    [InlineData(AnfrageStatus.Vorgeschlagen)]
    [InlineData(AnfrageStatus.Unterwegs)]
    [InlineData(AnfrageStatus.Erledigt)]
    [InlineData(AnfrageStatus.Abgebrochen)]
    [InlineData(AnfrageStatus.Notfallgestoppt)]
    public void Unterwegs_ist_sonst_nicht_moeglich(AnfrageStatus status) =>
        Assert.False(Statusregeln.KannUnterwegsMelden(status));

    [Theory]
    [InlineData(AnfrageStatus.Offen)]
    [InlineData(AnfrageStatus.Vorgeschlagen)]
    [InlineData(AnfrageStatus.Angenommen)]
    [InlineData(AnfrageStatus.Unterwegs)]
    public void Abbrechen_bis_zum_Abschluss(AnfrageStatus status) =>
        Assert.True(Statusregeln.KannAbbrechen(status));

    [Theory]
    [InlineData(AnfrageStatus.Entwurf)]
    [InlineData(AnfrageStatus.Erledigt)]
    [InlineData(AnfrageStatus.Abgebrochen)]
    [InlineData(AnfrageStatus.Notfallgestoppt)]
    public void Nach_dem_Abschluss_kein_Abbruch(AnfrageStatus status) =>
        Assert.False(Statusregeln.KannAbbrechen(status));

    [Fact]
    public void Der_erste_Status_kommt_in_den_Verlauf() =>
        Assert.True(Statusregeln.InDenVerlauf(null, AnfrageStatus.Offen));

    [Fact]
    public void Weitere_Vorschlaege_ergeben_keinen_neuen_Eintrag() =>
        Assert.False(Statusregeln.InDenVerlauf(AnfrageStatus.Vorgeschlagen, AnfrageStatus.Vorgeschlagen));

    [Fact]
    public void Ein_Wechsel_kommt_in_den_Verlauf() =>
        Assert.True(Statusregeln.InDenVerlauf(AnfrageStatus.Angenommen, AnfrageStatus.Unterwegs));
}
