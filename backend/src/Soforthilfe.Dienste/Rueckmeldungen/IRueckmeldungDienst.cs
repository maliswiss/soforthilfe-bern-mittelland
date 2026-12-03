namespace Soforthilfe.Dienste.Rueckmeldungen;

/// <summary>
/// Rückmeldungen der anfragenden Person nach dem Abschluss: den gemeldeten Auftragswert beanstanden und den Einsatz
/// bewerten. Beides nur für die eigene Anfrage; fremde Anfragen gelten als nicht vorhanden.
/// </summary>
public interface IRueckmeldungDienst
{
    Task<RueckmeldungFehler?> BeanstandenAsync(Guid anfrageId, Guid kontoId, string? grund, CancellationToken abbruch);

    Task<RueckmeldungFehler?> BewertenAsync(Guid anfrageId, Guid kontoId, int sterne, string? text, CancellationToken abbruch);
}
