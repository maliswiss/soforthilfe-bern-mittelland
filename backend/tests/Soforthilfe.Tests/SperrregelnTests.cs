using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Koordination;

namespace Soforthilfe.Tests;

/// <summary>
/// Sperre eines Helferprofils durch die Koordination: Prüfung des Grunds und Stand der Prüfung nach dem Aufheben.
/// </summary>
public sealed class SperrregelnTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" kurz ")]
    public void Ohne_brauchbaren_Grund_keine_Sperre(string? grund) =>
        Assert.Null(Sperrregeln.GrundPruefen(grund));

    [Fact]
    public void Grund_ohne_Leerraum_am_Rand_und_hoechstens_300_Zeichen()
    {
        Assert.Equal("Mehrere Beschwerden", Sperrregeln.GrundPruefen("  Mehrere Beschwerden \n"));
        Assert.Equal(new string('x', 300), Sperrregeln.GrundPruefen(new string('x', 300)));
        Assert.Null(Sperrregeln.GrundPruefen(new string('x', 301)));
    }

    [Theory]
    [InlineData(Verifizierungsstatus.Verifiziert, Verifizierungsstatus.Verifiziert)]
    [InlineData(Verifizierungsstatus.InPruefung, Verifizierungsstatus.InPruefung)]
    [InlineData(Verifizierungsstatus.Abgelehnt, Verifizierungsstatus.Abgelehnt)]
    [InlineData(Verifizierungsstatus.Unverifiziert, Verifizierungsstatus.Unverifiziert)]
    [InlineData(Verifizierungsstatus.Gesperrt, Verifizierungsstatus.Unverifiziert)]
    [InlineData(null, Verifizierungsstatus.Unverifiziert)]
    public void Nach_dem_Aufheben_gilt_der_Stand_vor_der_Sperre(Verifizierungsstatus? vorher, Verifizierungsstatus erwartet) =>
        Assert.Equal(erwartet, Sperrregeln.NachEntsperren(vorher));
}
