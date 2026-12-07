namespace Soforthilfe.Dienste.Datenschutz;

/// <summary>
/// Rechte der betroffenen Person: Auskunft über die eigenen Daten und Löschung des eigenen Kontos.
/// </summary>
public interface IDatenschutzDienst
{
    /// <summary>Alle gespeicherten Angaben zum Konto; null, wenn es das Konto nicht gibt.</summary>
    Task<Auskunft?> AuskunftAsync(Guid kontoId, CancellationToken abbruch);

    /// <summary>Löscht das eigene Konto nach Bestätigung mit dem Passwort; null bei Erfolg, sonst der Grund.</summary>
    Task<LoeschFehler?> LoeschenAsync(Guid kontoId, string passwort, CancellationToken abbruch);
}
