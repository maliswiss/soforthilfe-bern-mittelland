namespace Soforthilfe.Dienste.Chat;

/// <summary>
/// Nachricht an der Schnittstelle. «Seite» ist 1 für die anfragende und 2 für die helfende Person; «Eigene» gilt aus
/// Sicht der lesenden Person.
/// </summary>
public sealed record NachrichtInfo(Guid Id, Guid AnfrageId, string Text, DateTimeOffset GesendetAm, int Seite, bool Eigene);

/// <summary>
/// Gründe, aus denen Lesen oder Schreiben im Chat nicht möglich ist.
/// </summary>
public enum ChatFehler
{
    // Die Anfrage gibt es nicht, oder die Person ist nicht beteiligt.
    NichtGefunden,

    // Der Chat ist im aktuellen Status nicht offen: vor der Zusage oder nach dem Abschluss.
    NichtOffen,

    // Leer oder länger als erlaubt.
    TextUngueltig,

    // Zu viele Nachrichten in kurzer Zeit.
    ZuViele,
}

/// <summary>Ergebnis mit Wert oder Fehler.</summary>
public sealed record ChatErgebnis<T>(T? Wert, ChatFehler? Fehler)
{
    public static ChatErgebnis<T> Erfolg(T wert) => new(wert, null);

    public static ChatErgebnis<T> Mit(ChatFehler fehler) => new(default, fehler);
}
