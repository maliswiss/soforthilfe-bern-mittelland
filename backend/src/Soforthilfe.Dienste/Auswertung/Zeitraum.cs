namespace Soforthilfe.Dienste.Auswertung;

/// <summary>
/// Zeitraum einer Auswertung in Schweizer Zeit: «tag» ist der gewählte Tag, «woche» die sieben Tage bis und mit dem
/// gewählten Tag, «monat» der Kalendermonat des gewählten Tags. «Bis» ist der erste Tag nach dem Zeitraum.
/// </summary>
public sealed record Zeitraum(string Art, DateOnly Von, DateOnly Bis)
{
    public const string Tag = "tag";
    public const string Woche = "woche";
    public const string Monat = "monat";

    private static readonly TimeZoneInfo Zeitzone = ZeitzoneLaden();

    /// <summary>Letzter Tag des Zeitraums, für die Anzeige.</summary>
    public DateOnly BisInklusive => Bis.AddDays(-1);

    public DateTimeOffset VonUtc => TagesbeginnUtc(Von);

    public DateTimeOffset BisUtc => TagesbeginnUtc(Bis);

    /// <summary>Zeitraum aus Art und Tag; ohne Tag gilt heute. Null bei unbekannter Art.</summary>
    public static Zeitraum? Bestimmen(string? art, DateOnly? datum, DateOnly heute)
    {
        var tag = datum ?? heute;
        return (art ?? Tag).Trim().ToLowerInvariant() switch
        {
            Tag => new Zeitraum(Tag, tag, tag.AddDays(1)),
            Woche => new Zeitraum(Woche, tag.AddDays(-6), tag.AddDays(1)),
            Monat => new Zeitraum(Monat, new DateOnly(tag.Year, tag.Month, 1), new DateOnly(tag.Year, tag.Month, 1).AddMonths(1)),
            _ => null,
        };
    }

    /// <summary>Heutiger Tag in Schweizer Zeit.</summary>
    public static DateOnly Heute(DateTimeOffset jetzt) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(jetzt, Zeitzone).DateTime);

    /// <summary>Beginn eines Kalendertags in Schweizer Zeit als UTC-Zeitpunkt, auch bei Sommer- und Winterzeit.</summary>
    public static DateTimeOffset TagesbeginnUtc(DateOnly tag)
    {
        var lokal = tag.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(lokal, Zeitzone.GetUtcOffset(lokal)).ToUniversalTime();
    }

    // Ohne Zeitzonendaten im Container gilt UTC, statt beim Start abzubrechen.
    private static TimeZoneInfo ZeitzoneLaden()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}
