namespace Soforthilfe.Dienste.Vermittlung;

/// <summary>
/// Vermittlung zwischen anfragender und helfender Person: anfragen, zusagen, absagen und die Einsätze danach.
/// Die anfragende Person entscheidet, wen sie anfragt; das System sendet nichts von sich aus an andere.
/// </summary>
public interface IVermittlungDienst
{
    /// <summary>Die anfragende Person fragt die helfende Person eines Vorschlags an. Null bei Erfolg.</summary>
    Task<VermittlungFehler?> AnfragenAsync(Guid anfrageId, Guid vorschlagId, Guid kontoId, CancellationToken abbruch);

    /// <summary>Anfragen an die helfende Person des Kontos, die noch auf ihre Antwort warten; null ohne Helferprofil.</summary>
    Task<IReadOnlyList<OffeneAnfrageInfo>?> OffeneAsync(Guid kontoId, CancellationToken abbruch);

    /// <summary>Zusage der helfenden Person. Die erste Zusage gilt, auch bei gleichzeitigen Zusagen.</summary>
    Task<VermittlungErgebnis<EinsatzInfo>> AnnehmenAsync(Guid vorschlagId, Guid kontoId, CancellationToken abbruch);

    /// <summary>Absage der helfenden Person. Null bei Erfolg.</summary>
    Task<VermittlungFehler?> AblehnenAsync(Guid vorschlagId, Guid kontoId, CancellationToken abbruch);

    /// <summary>
    /// «Suche erweitern»: verdoppelt den Suchradius der eigenen offenen Anfrage bis höchstens 50 km und ergänzt die
    /// Vorschläge. Wer abgesagt hat, wird nicht erneut vorgeschlagen.
    /// </summary>
    Task<VermittlungErgebnis<SucheErweitertInfo>> SucheErweiternAsync(Guid anfrageId, Guid kontoId, CancellationToken abbruch);

    /// <summary>«Dringend: alle gleichzeitig»: fragt alle Vorschläge an, die noch nicht angefragt sind.</summary>
    Task<VermittlungErgebnis<AlleAngefragtInfo>> AlleAnfragenAsync(Guid anfrageId, Guid kontoId, CancellationToken abbruch);

    /// <summary>Einsätze der helfenden Person nach ihrer Zusage, neueste zuerst; null ohne Helferprofil.</summary>
    Task<IReadOnlyList<EinsatzInfo>?> EinsaetzeAsync(Guid kontoId, CancellationToken abbruch);
}
