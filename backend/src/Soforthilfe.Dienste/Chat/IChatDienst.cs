namespace Soforthilfe.Dienste.Chat;

/// <summary>
/// Chat je Anfrage zwischen der anfragenden und der zusagenden Person.
/// </summary>
public interface IChatDienst
{
    /// <summary>Alle Nachrichten der Anfrage, älteste zuerst.</summary>
    Task<ChatErgebnis<IReadOnlyList<NachrichtInfo>>> VerlaufAsync(Guid anfrageId, Guid kontoId, CancellationToken abbruch);

    /// <summary>Speichert die Nachricht und stellt sie beiden Seiten in Echtzeit zu.</summary>
    Task<ChatErgebnis<NachrichtInfo>> SendenAsync(Guid anfrageId, Guid kontoId, string? text, CancellationToken abbruch);
}
