namespace Soforthilfe.Datenzugriff.Modell;

/// <summary>
/// Anfrage einer hilfesuchenden Person, per Kategorie, als Freitext oder mit beidem.
/// </summary>
public sealed class Anfrage
{
    public Guid Id { get; set; }

    public Guid RegionId { get; set; }

    public Region? Region { get; set; }

    // Konto der hilfesuchenden Person.
    public Guid KontoId { get; set; }

    public Konto? Konto { get; set; }

    // Leer, solange die Kategorie noch nicht gewählt oder erkannt ist.
    public Guid? KategorieId { get; set; }

    public Kategorie? Kategorie { get; set; }

    public string? Freitext { get; set; }

    // Ort grob öffentlich (Postleitzahl und Ort), die genaue Adresse wird getrennt gespeichert.
    public required string Postleitzahl { get; set; }

    public required string Ort { get; set; }

    public string? Adresse { get; set; }

    // Wann die Hilfe passt, in eigenen Worten, zum Beispiel «heute zwischen 17 und 19 Uhr».
    public string? Zeitfenster { get; set; }

    public Prioritaet Prioritaet { get; set; } = Prioritaet.Mittel;

    // Erweiterter Suchradius in Kilometern; leer, solange der Radius der Dringlichkeit gilt.
    public int? SuchradiusKm { get; set; }

    // Weg, auf dem die Kategorie bestimmt wurde; leer, wenn keine Stufe sicher entschieden hat.
    public Erfassungsweg? Erfassungsweg { get; set; }

    // Sicherheit der Einordnung (Regeln, maschinelles Lernen); bei Kategorieauswahl 1, beim Sprachmodell leer.
    public double? EinordnungKonfidenz { get; set; }

    // Dauer der Einordnung beim Erfassen in Millisekunden, über alle Stufen der Kette; leer bei älteren Anfragen.
    public int? EinordnungDauerMs { get; set; }

    public AnfrageStatus Status { get; set; } = AnfrageStatus.Offen;

    public DateTimeOffset ErstelltAm { get; set; }

    // Erste Zusage: wann und von welchem Helferprofil. Weitere Zusagen sind danach nicht mehr möglich.
    public DateTimeOffset? AngenommenAm { get; set; }

    public Guid? AngenommenVonHelferprofilId { get; set; }

    public Helferprofil? AngenommenVon { get; set; }

    // Antwortfrist ohne Zusage abgelaufen: Erinnerung an die anfragende Person, nach der doppelten Frist Übergabe
    // an die Koordination. Gezählt wird ab der ersten Anfrage an eine helfende Person.
    public DateTimeOffset? ErinnertAm { get; set; }

    public DateTimeOffset? AnKoordinationAm { get; set; }

    // Abschluss durch die zusagende Person: wann und mit welchem Auftragswert in Franken (0 bei kostenlosen
    // Kategorien oder ohne Verrechnung). Mit «Erledigt» gilt der Auftrag als abgeschlossen.
    public DateTimeOffset? ErledigtAm { get; set; }

    public decimal? Auftragswert { get; set; }

    // Vermittlungsgebühr in Franken und Satz in Prozent, beim Abschluss aus dem Auftragswert berechnet und mit dem
    // damals gültigen Satz gespeichert. Leer bei kostenlosen Kategorien: Dort fällt keine Gebühr an.
    public decimal? Vermittlungsgebuehr { get; set; }

    public decimal? Gebuehrensatz { get; set; }

    // Beanstandung des gemeldeten Auftragswerts durch die anfragende Person, höchstens einmal; der Einsatz bleibt
    // abgeschlossen, die Koordination klärt den Fall.
    public DateTimeOffset? BeanstandetAm { get; set; }

    public string? Beanstandungsgrund { get; set; }

    // Die Koordination hat die Beanstandung mit beiden Seiten geklärt; danach steht sie nicht mehr im Handlungsbedarf.
    public DateTimeOffset? BeanstandungGeklaertAm { get; set; }

    // Bewertung der anfragenden Person nach dem Abschluss, höchstens eine.
    public Bewertung? Bewertung { get; set; }
}
