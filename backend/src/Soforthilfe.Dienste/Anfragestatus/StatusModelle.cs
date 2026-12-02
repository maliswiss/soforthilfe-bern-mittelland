namespace Soforthilfe.Dienste.Anfragestatus;

/// <summary>
/// Eintrag im Statusverlauf an der Schnittstelle: Status und auslösende Seite als Zahl, dazu der Zeitpunkt.
/// </summary>
public sealed record StatuseintragInfo(int Status, DateTimeOffset Zeitpunkt, int Ausloeser);

/// <summary>
/// Gründe, aus denen ein Statuswechsel nicht möglich ist.
/// </summary>
public enum StatusFehler
{
    // Die Anfrage gibt es nicht, oder sie gehört nicht zum Konto oder zum Einsatz der Person.
    NichtGefunden,

    // Der Wechsel ist im aktuellen Status nicht erlaubt.
    NichtMoeglich,

    // «Erledigt» in einer kostenpflichtigen Kategorie ohne Auftragswert.
    AuftragswertFehlt,

    // Auftragswert unter 0 oder über 100 000 Franken.
    AuftragswertBereich,

    // Auftragswert in einer kostenlosen Kategorie.
    KeinAuftragswertBeiKostenlos,
}
