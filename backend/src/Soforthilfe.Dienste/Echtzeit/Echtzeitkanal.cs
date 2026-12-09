using System.Text;
using System.Text.Json;
using Soforthilfe.Dienste.Hinweise;

namespace Soforthilfe.Dienste.Echtzeit;

/// <summary>
/// Eine Sendung zwischen den Instanzen der Schnittstelle: an wen und was, aber nur Kennungen. Ein Hinweis trägt Art,
/// Kennungen und Zeitpunkt; eine Chat-Nachricht nur ihre Kennung, den Text liest jede Instanz selbst aus der Datenbank.
/// So gehen weder Namen noch Texte über den Kanal.
/// </summary>
public sealed record Echtzeitsendung(
    string Typ,
    IReadOnlyList<Guid> KontoIds,
    string? Region,
    string? Art,
    Guid AnfrageId,
    Guid? VorschlagId,
    Guid? NachrichtId,
    bool Eigene,
    DateTimeOffset Zeitpunkt)
{
    public const string TypHinweis = "hinweis";
    public const string TypNachricht = "nachricht";

    public static Echtzeitsendung HinweisAnKonten(IReadOnlyList<Guid> kontoIds, Hinweis hinweis, DateTimeOffset zeitpunkt) =>
        new(TypHinweis, kontoIds, null, hinweis.Art, hinweis.AnfrageId, hinweis.VorschlagId, null, false, zeitpunkt);

    public static Echtzeitsendung HinweisAnKoordination(string region, Hinweis hinweis, DateTimeOffset zeitpunkt) =>
        new(TypHinweis, [], region, hinweis.Art, hinweis.AnfrageId, hinweis.VorschlagId, null, false, zeitpunkt);

    public static Echtzeitsendung Nachricht(Guid kontoId, Guid anfrageId, Guid nachrichtId, bool eigene, DateTimeOffset zeitpunkt) =>
        new(TypNachricht, [kontoId], null, null, anfrageId, null, nachrichtId, eigene, zeitpunkt);

    public Hinweis AlsHinweis() => new(Art!, AnfrageId, VorschlagId);
}

/// <summary>
/// Kanal «echtzeit» in PostgreSQL (NOTIFY und LISTEN): Jede Instanz veröffentlicht ihre Sendungen dort und erhält
/// alle Sendungen, auch die eigenen, und stellt sie ihren offenen Verbindungen zu. PostgreSQL begrenzt eine Meldung
/// auf 8000 Bytes; lange Listen von Konten werden darum aufgeteilt.
/// </summary>
public static class Echtzeitkanal
{
    public const string Name = "echtzeit";

    // Unter der Grenze von PostgreSQL (8000 Bytes), mit Reserve.
    public const int HoechstensBytes = 7_500;

    // Etwa 40 Bytes je Kennung: 100 Konten bleiben sicher unter der Grenze.
    public const int KontenJeSendung = 100;

    private static readonly JsonSerializerOptions Optionen = new(JsonSerializerDefaults.Web);

    public static string Schreiben(Echtzeitsendung sendung) => JsonSerializer.Serialize(sendung, Optionen);

    /// <summary>Liest eine Sendung; null, wenn der Inhalt nicht passt. Fremde Inhalte werden so nie zugestellt.</summary>
    public static Echtzeitsendung? Lesen(string? inhalt)
    {
        if (string.IsNullOrEmpty(inhalt) || Encoding.UTF8.GetByteCount(inhalt) > HoechstensBytes)
        {
            return null;
        }

        try
        {
            var sendung = JsonSerializer.Deserialize<Echtzeitsendung>(inhalt, Optionen);
            return sendung is not null && Gueltig(sendung) ? sendung : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Teilt eine Sendung an viele Konten in mehrere Sendungen mit höchstens <see cref="KontenJeSendung"/> Konten.</summary>
    public static IReadOnlyList<Echtzeitsendung> Aufteilen(Echtzeitsendung sendung) =>
        sendung.KontoIds.Count <= KontenJeSendung
            ? [sendung]
            : sendung.KontoIds.Chunk(KontenJeSendung).Select(teil => sendung with { KontoIds = teil }).ToList();

    private static bool Gueltig(Echtzeitsendung sendung) => sendung.Typ switch
    {
        Echtzeitsendung.TypHinweis => sendung.KontoIds is not null
            && Hinweisarten.Alle.Contains(sendung.Art)
            && (sendung.KontoIds.Count > 0 || !string.IsNullOrEmpty(sendung.Region)),
        Echtzeitsendung.TypNachricht => sendung.KontoIds is { Count: 1 } && sendung.NachrichtId is not null,
        _ => false,
    };
}
