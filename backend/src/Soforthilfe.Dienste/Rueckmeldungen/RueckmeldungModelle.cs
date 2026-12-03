namespace Soforthilfe.Dienste.Rueckmeldungen;

/// <summary>
/// Gründe, aus denen eine Beanstandung oder Bewertung nicht möglich ist.
/// </summary>
public enum RueckmeldungFehler
{
    // Die Anfrage gibt es nicht oder sie gehört nicht zum Konto.
    NichtGefunden,

    // Bewerten erst nach dem Abschluss.
    NichtAbgeschlossen,

    // Je Anfrage gibt es höchstens eine Bewertung.
    BereitsBewertet,

    // Sterne ausserhalb von 1 bis 5.
    SterneUngueltig,

    // Anmerkung länger als 500 Zeichen.
    AnmerkungZuLang,

    // Kein gemeldeter Auftragswert: nicht abgeschlossen oder kostenlose Kategorie.
    BeanstandungNichtMoeglich,

    // Der Auftragswert ist schon beanstandet.
    BereitsBeanstandet,

    // Grund fehlt, ist kürzer als 5 oder länger als 500 Zeichen.
    GrundUngueltig,
}
