using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Vermittlung;

namespace Soforthilfe.Tests;

/// <summary>
/// Antwortfrist nach Dringlichkeit und Eskalation ohne Zusage: Erinnerung nach der Frist, Koordination nach der
/// doppelten Frist.
/// </summary>
public sealed class EskalationTests
{
    private static readonly DateTimeOffset ErsteAnfrage = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Frist = TimeSpan.FromMinutes(20);

    private static Eskalationsstufe Nach(double minuten, bool erinnert) =>
        Vermittlungsregeln.Eskalation(ErsteAnfrage, Frist, ErsteAnfrage.AddMinutes(minuten), erinnert);

    [Theory]
    [InlineData(Prioritaet.Hoch, 5)]
    [InlineData(Prioritaet.Mittel, 20)]
    [InlineData(Prioritaet.Niedrig, 60)]
    public void Antwortfrist_folgt_der_Dringlichkeit(Prioritaet prioritaet, int minuten) =>
        Assert.Equal(TimeSpan.FromMinutes(minuten), Vermittlungsregeln.Antwortfrist(prioritaet, VermittlungEinstellungen.Standard));

    [Fact]
    public void Vor_Ablauf_der_Frist_geschieht_nichts() =>
        Assert.Equal(Eskalationsstufe.Keine, Nach(19.9, erinnert: false));

    [Fact]
    public void Nach_Ablauf_der_Frist_folgt_die_Erinnerung() =>
        Assert.Equal(Eskalationsstufe.Erinnerung, Nach(20, erinnert: false));

    [Fact]
    public void Die_Erinnerung_kommt_nur_einmal() =>
        Assert.Equal(Eskalationsstufe.Keine, Nach(30, erinnert: true));

    [Fact]
    public void Nach_der_doppelten_Frist_uebernimmt_die_Koordination() =>
        Assert.Equal(Eskalationsstufe.Koordination, Nach(40, erinnert: true));

    [Fact]
    public void Nach_der_doppelten_Frist_auch_ohne_vorherige_Erinnerung() =>
        Assert.Equal(Eskalationsstufe.Koordination, Nach(45, erinnert: false));

    [Fact]
    public void Ungueltige_Fristen_verhindern_den_Start() =>
        Assert.Throws<InvalidOperationException>(() =>
            (VermittlungEinstellungen.Standard with { FristMittel = TimeSpan.Zero }).Geprueft());
}
