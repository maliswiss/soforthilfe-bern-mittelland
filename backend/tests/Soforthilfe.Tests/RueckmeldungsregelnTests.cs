using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Rueckmeldungen;

namespace Soforthilfe.Tests;

/// <summary>
/// Rückmeldungen nach dem Abschluss: wann Beanstandung und Bewertung möglich sind, wie Grund, Sterne und Anmerkung
/// geprüft werden und wie sich der Durchschnitt im Helferprofil ändert.
/// </summary>
public sealed class RueckmeldungsregelnTests
{
    [Theory]
    [InlineData(AnfrageStatus.Erledigt, true)]
    [InlineData(AnfrageStatus.Angenommen, false)]
    [InlineData(AnfrageStatus.Unterwegs, false)]
    [InlineData(AnfrageStatus.Abgebrochen, false)]
    public void Bewerten_nur_nach_dem_Abschluss(AnfrageStatus status, bool erwartet) =>
        Assert.Equal(erwartet, Rueckmeldungsregeln.KannBewerten(status));

    [Theory]
    [InlineData(AnfrageStatus.Erledigt, true, true)]
    [InlineData(AnfrageStatus.Erledigt, false, false)]
    [InlineData(AnfrageStatus.Unterwegs, true, false)]
    [InlineData(AnfrageStatus.Abgebrochen, true, false)]
    public void Beanstanden_nur_mit_gemeldetem_Auftragswert(AnfrageStatus status, bool kostenpflichtig, bool erwartet) =>
        Assert.Equal(erwartet, Rueckmeldungsregeln.KannBeanstanden(status, kostenpflichtig));

    [Theory]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(0, false)]
    [InlineData(6, false)]
    [InlineData(-3, false)]
    public void Ein_bis_fuenf_Sterne(int sterne, bool erwartet) =>
        Assert.Equal(erwartet, Rueckmeldungsregeln.SterneGueltig(sterne));

    [Fact]
    public void Anmerkung_ist_freiwillig_und_ohne_Leerraum_am_Rand()
    {
        Assert.Equal((null, true), Rueckmeldungsregeln.AnmerkungPruefen(null));
        Assert.Equal((null, true), Rueckmeldungsregeln.AnmerkungPruefen("   "));
        Assert.Equal(("Pünktlich und freundlich.", true), Rueckmeldungsregeln.AnmerkungPruefen("  Pünktlich und freundlich. "));
        Assert.True(Rueckmeldungsregeln.AnmerkungPruefen(new string('a', 500)).Gueltig);
        Assert.False(Rueckmeldungsregeln.AnmerkungPruefen(new string('a', 501)).Gueltig);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("    ", null)]
    [InlineData("zu", null)]
    [InlineData(" Vereinbart waren CHF 150. ", "Vereinbart waren CHF 150.")]
    public void Grund_der_Beanstandung_ist_Pflicht(string? grund, string? erwartet) =>
        Assert.Equal(erwartet, Rueckmeldungsregeln.GrundPruefen(grund));

    [Fact]
    public void Grund_hoechstens_500_Zeichen()
    {
        Assert.NotNull(Rueckmeldungsregeln.GrundPruefen(new string('a', 500)));
        Assert.Null(Rueckmeldungsregeln.GrundPruefen(new string('a', 501)));
    }

    [Theory]
    [InlineData(0, 0, 4, 4)]
    [InlineData(4, 1, 5, 4.5)]
    [InlineData(4.5, 2, 1, 3.3333333333333335)]
    public void Neuer_Durchschnitt_nach_einer_weiteren_Bewertung(double schnitt, int anzahl, int sterne, double erwartet) =>
        Assert.Equal(erwartet, Rueckmeldungsregeln.NeuerSchnitt(schnitt, anzahl, sterne), 10);
}
