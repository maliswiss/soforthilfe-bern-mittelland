using Soforthilfe.Datenzugriff.Modell;

namespace Soforthilfe.Dienste.Anfragestatus;

/// <summary>
/// Regeln für den Abschluss «Erledigt», ohne Datenbank und darum direkt prüfbar. Den Auftragswert meldet die
/// zusagende Person; bei kostenpflichtigen Kategorien ist er Pflicht (0, wenn nichts verrechnet wurde), bei
/// kostenlosen Kategorien gibt es keinen. Aus dem Auftragswert entsteht die Vermittlungsgebühr.
/// </summary>
public static class Abschlussregeln
{
    public const decimal HoechsterAuftragswert = 100_000m;

    /// <summary>«Erledigt» setzt die zusagende Person nach der Zusage und vor dem Abschluss.</summary>
    public static bool KannErledigen(AnfrageStatus status) =>
        status is AnfrageStatus.Angenommen or AnfrageStatus.Unterwegs;

    /// <summary>
    /// Prüft den gemeldeten Auftragswert und gibt den zu speichernden Wert zurück: auf Rappen gerundet, 0 bei
    /// kostenlosen Kategorien. Bei einem Fehler ist der Wert null.
    /// </summary>
    public static (decimal? Wert, StatusFehler? Fehler) AuftragswertPruefen(bool kostenpflichtig, decimal? gemeldet)
    {
        if (!kostenpflichtig)
        {
            return gemeldet is null or 0m ? (0m, null) : (null, StatusFehler.KeinAuftragswertBeiKostenlos);
        }

        if (gemeldet is not decimal wert)
        {
            return (null, StatusFehler.AuftragswertFehlt);
        }

        var gerundet = Math.Round(wert, 2, MidpointRounding.AwayFromZero);
        return gerundet is < 0m or > HoechsterAuftragswert
            ? (null, StatusFehler.AuftragswertBereich)
            : (gerundet, null);
    }

    /// <summary>
    /// Vermittlungsgebühr in Franken: Satz in Prozent vom Auftragswert, kaufmännisch auf Rappen gerundet
    /// (CHF 180.56 bei 10 % ergibt CHF 18.06).
    /// </summary>
    public static decimal GebuehrBerechnen(decimal auftragswert, decimal satzProzent) =>
        Math.Round(auftragswert * satzProzent / 100m, 2, MidpointRounding.AwayFromZero);
}
