namespace Soforthilfe.Dienste.Hinweise;

/// <summary>
/// Sendet Hinweise in Echtzeit. Die Umsetzung liegt in der Schnittstelle (WebSocket); die Dienste kennen nur
/// diese Beschreibung. Ein Hinweis ergänzt die Schnittstelle, er ersetzt sie nicht: Ohne offene Verbindung geht er
/// verloren, der Stand bleibt über die Schnittstelle abrufbar. Ein Fehler beim Senden bricht den Vorgang nicht ab.
/// </summary>
public interface IHinweisDienst
{
    /// <summary>An alle offenen Verbindungen der Konten.</summary>
    Task AnKontenAsync(IReadOnlyCollection<Guid> kontoIds, Hinweis hinweis, CancellationToken abbruch);

    /// <summary>An die Koordination der Region mit dieser Kennung.</summary>
    Task AnKoordinationAsync(string regionKennung, Hinweis hinweis, CancellationToken abbruch);
}
