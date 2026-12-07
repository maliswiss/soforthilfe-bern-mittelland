using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Datenschutz;

namespace Soforthilfe.Tests;

/// <summary>
/// Löschung des eigenen Kontos: laufende Einsätze verhindern sie, offene Anfragen werden ganz gelöscht, die übrigen
/// bleiben ohne Personendaten.
/// </summary>
public sealed class LoeschregelnTests
{
    [Theory]
    [InlineData(AnfrageStatus.Angenommen)]
    [InlineData(AnfrageStatus.Unterwegs)]
    public void Laufender_Einsatz_verhindert_das_Loeschen(AnfrageStatus status) =>
        Assert.True(Loeschregeln.Laufend(status));

    [Theory]
    [InlineData(AnfrageStatus.Entwurf)]
    [InlineData(AnfrageStatus.Offen)]
    [InlineData(AnfrageStatus.Vorgeschlagen)]
    public void Offene_Anfragen_werden_ganz_geloescht(AnfrageStatus status)
    {
        Assert.True(Loeschregeln.GanzLoeschen(status));
        Assert.False(Loeschregeln.Laufend(status));
    }

    [Theory]
    [InlineData(AnfrageStatus.Erledigt)]
    [InlineData(AnfrageStatus.Abgebrochen)]
    [InlineData(AnfrageStatus.Notfallgestoppt)]
    public void Abgeschlossene_Anfragen_bleiben_ohne_Personendaten(AnfrageStatus status)
    {
        Assert.False(Loeschregeln.GanzLoeschen(status));
        Assert.False(Loeschregeln.Laufend(status));
    }

    [Fact]
    public void Jeder_Status_hat_genau_eine_Regel()
    {
        foreach (var status in Enum.GetValues<AnfrageStatus>())
        {
            var regeln = new[] { Loeschregeln.Laufend(status), Loeschregeln.GanzLoeschen(status) }.Count(r => r);
            Assert.True(regeln <= 1, status.ToString());
        }
    }

    [Fact]
    public void Adresse_des_geloeschten_Kontos_ohne_Bezug_zur_Person()
    {
        var id = Guid.Parse("0a1b2c3d-0000-4000-8000-000000000001");
        Assert.Equal("geloescht.0a1b2c3d000040008000000000000001@geloescht.invalid", Loeschregeln.EMailGeloescht(id));
    }
}
