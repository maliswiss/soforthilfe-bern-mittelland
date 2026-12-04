namespace Soforthilfe.Dienste.Hinweise;

/// <summary>
/// Hinweis in Echtzeit an angemeldete Personen. Er enthält nur die Art und Kennungen, keine Namen, Texte oder
/// Kontaktdaten: Die Oberfläche übersetzt die Art in die Sprache der Person und lädt die Daten danach über die
/// Schnittstelle, mit denselben Berechtigungen wie sonst.
/// </summary>
public sealed record Hinweis(string Art, Guid AnfrageId, Guid? VorschlagId = null);

/// <summary>
/// Arten der Hinweise. Die Werte sind fest, die Oberfläche kennt sie.
/// </summary>
public static class Hinweisarten
{
    // An die angefragte helfende Person: Eine Anfrage wartet auf ihre Antwort.
    public const string NeueAnfrage = "neue-anfrage";

    // An die anfragende Person: Eine angefragte Person hat zugesagt; die Kontaktdaten sind freigegeben.
    public const string Zugesagt = "zugesagt";

    // An die anfragende Person: Eine angefragte Person hat abgesagt.
    public const string Abgesagt = "abgesagt";

    // An die anfragende Person: Alle Angefragten haben abgesagt, die Suche wurde von selbst erweitert.
    public const string SucheErweitert = "suche-erweitert";

    // An die anfragende Person: Die Antwortfrist ist ohne Zusage abgelaufen.
    public const string Erinnerung = "erinnerung";

    // An die anfragende Person und die Koordination der Region: Die Anfrage liegt jetzt bei der Koordination.
    public const string AnKoordination = "an-koordination";

    // An weitere angefragte Helfende: Eine andere Person hat zugesagt oder die Anfrage wurde abgebrochen.
    public const string NichtMehrOffen = "nicht-mehr-offen";

    // An die anfragende Person: Die zusagende Person ist unterwegs.
    public const string Unterwegs = "unterwegs";

    // An die zusagende Person: Die anfragende Person hat die Anfrage abgebrochen.
    public const string Abgebrochen = "abgebrochen";

    // An die anfragende Person: Die zusagende Person hat den Einsatz als erledigt gemeldet.
    public const string Erledigt = "erledigt";

    // An die zusagende Person und die Koordination der Region: Die anfragende Person hat den gemeldeten Auftragswert
    // beanstandet.
    public const string Beanstandet = "beanstandet";

    // An die zusagende Person: Die anfragende Person hat den Einsatz bewertet.
    public const string Bewertet = "bewertet";

    /// <summary>Alle Arten, zum Beispiel für die Prüfung der Übersetzungen.</summary>
    public static IReadOnlyList<string> Alle { get; } =
        [
            NeueAnfrage, Zugesagt, Abgesagt, SucheErweitert, Erinnerung, AnKoordination, NichtMehrOffen, Unterwegs, Abgebrochen,
            Erledigt, Beanstandet, Bewertet,
        ];
}
