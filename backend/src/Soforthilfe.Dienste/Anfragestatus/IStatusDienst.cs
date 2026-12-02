namespace Soforthilfe.Dienste.Anfragestatus;

/// <summary>
/// Status der Anfrage nach der Zusage und ihr Verlauf: «unterwegs» und «erledigt» mit Auftragswert durch die
/// zusagende Person, Abbruch durch die anfragende Person und der Verlauf aller Wechsel.
/// </summary>
public interface IStatusDienst
{
    /// <summary>
    /// Verlauf einer Anfrage, älteste Einträge zuerst. Mit «nurVon» nur für eine eigene Anfrage; null, wenn die
    /// Anfrage nicht gefunden wird oder fremd ist.
    /// </summary>
    Task<IReadOnlyList<StatuseintragInfo>?> VerlaufAsync(Guid anfrageId, Guid? nurVon, CancellationToken abbruch);

    /// <summary>Die zusagende Person meldet sich als unterwegs. Null bei Erfolg.</summary>
    Task<StatusFehler?> UnterwegsAsync(Guid anfrageId, Guid kontoId, CancellationToken abbruch);

    /// <summary>Die zusagende Person schliesst den Einsatz mit dem Auftragswert ab. Null bei Erfolg.</summary>
    Task<StatusFehler?> ErledigenAsync(Guid anfrageId, Guid kontoId, decimal? auftragswert, CancellationToken abbruch);

    /// <summary>Die anfragende Person bricht ihre Anfrage ab. Null bei Erfolg.</summary>
    Task<StatusFehler?> AbbrechenAsync(Guid anfrageId, Guid kontoId, CancellationToken abbruch);
}
