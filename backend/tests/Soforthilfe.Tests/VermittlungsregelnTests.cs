using Soforthilfe.Datenzugriff.Modell;
using Soforthilfe.Dienste.Vermittlung;

namespace Soforthilfe.Tests;

/// <summary>
/// Regeln der Vermittlung: offene Anfrage, wer angefragt werden und wer antworten kann, Freigabe der Kontaktdaten.
/// </summary>
public sealed class VermittlungsregelnTests
{
    [Theory]
    [InlineData(AnfrageStatus.Offen)]
    [InlineData(AnfrageStatus.Vorgeschlagen)]
    public void Ohne_Zusage_laeuft_die_Vermittlung(AnfrageStatus status) =>
        Assert.True(Vermittlungsregeln.AnfrageOffen(status));

    [Theory]
    [InlineData(AnfrageStatus.Entwurf)]
    [InlineData(AnfrageStatus.Angenommen)]
    [InlineData(AnfrageStatus.Unterwegs)]
    [InlineData(AnfrageStatus.Erledigt)]
    [InlineData(AnfrageStatus.Abgebrochen)]
    [InlineData(AnfrageStatus.Notfallgestoppt)]
    public void Nach_Zusage_Abschluss_oder_Notfall_ist_die_Vermittlung_beendet(AnfrageStatus status) =>
        Assert.False(Vermittlungsregeln.AnfrageOffen(status));

    [Fact]
    public void Angefragt_wird_nur_ein_neuer_Vorschlag() =>
        Assert.True(Vermittlungsregeln.KannAngefragtWerden(Vorschlagsstatus.Vorgeschlagen));

    [Theory]
    [InlineData(Vorschlagsstatus.Benachrichtigt)]
    [InlineData(Vorschlagsstatus.Angenommen)]
    [InlineData(Vorschlagsstatus.Abgelehnt)]
    [InlineData(Vorschlagsstatus.Abgelaufen)]
    public void Dieselbe_Person_wird_nicht_zweimal_angefragt(Vorschlagsstatus status) =>
        Assert.False(Vermittlungsregeln.KannAngefragtWerden(status));

    [Fact]
    public void Antworten_kann_nur_wer_angefragt_ist() =>
        Assert.True(Vermittlungsregeln.KannAntworten(Vorschlagsstatus.Benachrichtigt));

    [Theory]
    [InlineData(Vorschlagsstatus.Vorgeschlagen)]
    [InlineData(Vorschlagsstatus.Angenommen)]
    [InlineData(Vorschlagsstatus.Abgelehnt)]
    [InlineData(Vorschlagsstatus.Abgelaufen)]
    public void Ohne_Anfrage_oder_nach_der_Antwort_keine_weitere_Antwort(Vorschlagsstatus status) =>
        Assert.False(Vermittlungsregeln.KannAntworten(status));

    [Theory]
    [InlineData(AnfrageStatus.Angenommen)]
    [InlineData(AnfrageStatus.Unterwegs)]
    [InlineData(AnfrageStatus.Erledigt)]
    public void Kontaktdaten_nach_der_Zusage(AnfrageStatus status) =>
        Assert.True(Vermittlungsregeln.KontaktFreigegeben(status, Vorschlagsstatus.Angenommen));

    [Theory]
    [InlineData(AnfrageStatus.Vorgeschlagen)]
    [InlineData(AnfrageStatus.Abgebrochen)]
    [InlineData(AnfrageStatus.Notfallgestoppt)]
    public void Keine_Kontaktdaten_vor_der_Zusage_und_nach_einem_Abbruch(AnfrageStatus status) =>
        Assert.False(Vermittlungsregeln.KontaktFreigegeben(status, Vorschlagsstatus.Angenommen));

    [Fact]
    public void Keine_Kontaktdaten_fuer_Personen_ohne_Zusage() =>
        Assert.False(Vermittlungsregeln.KontaktFreigegeben(AnfrageStatus.Angenommen, Vorschlagsstatus.Abgelaufen));
}
