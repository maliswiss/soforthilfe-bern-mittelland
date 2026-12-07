namespace Soforthilfe.Dienste.Protokoll;

/// <summary>
/// Feste Namen der protokollierten Vorgänge und der betroffenen Bereiche.
/// </summary>
public static class ProtokollAktionen
{
    public const string NotfallStopp = "Notfall.Stopp";

    // Anmeldung nach zu vielen Fehlversuchen mit derselben Adresse vorübergehend gesperrt, ohne die Adresse.
    public const string AnmeldungBegrenzt = "Anmeldung.Begrenzt";

    // Weg der Einordnung einer neuen Anfrage, ohne Freitext und ohne Personendaten.
    public const string AnfrageEingeordnet = "Anfrage.Eingeordnet";

    // Vorschläge des Smart-Matchings, nur mit Anzahl.
    public const string AnfrageVorgeschlagen = "Anfrage.Vorgeschlagen";

    // Vermittlung: Anfrage an eine helfende Person, Zusage und Absage, ohne Namen und Kontaktdaten.
    public const string VorschlagAngefragt = "Vorschlag.Angefragt";
    public const string VorschlagAngenommen = "Vorschlag.Angenommen";
    public const string VorschlagAbgelehnt = "Vorschlag.Abgelehnt";

    // Suche erweitern (von Hand oder nach Absage aller Angefragten) und «Dringend: alle gleichzeitig».
    public const string AnfrageSucheErweitert = "Anfrage.SucheErweitert";
    public const string AnfrageAlleAngefragt = "Anfrage.AlleAngefragt";

    // Antwortfrist ohne Zusage: Erinnerung an die anfragende Person, danach Übergabe an die Koordination.
    public const string AnfrageErinnerung = "Anfrage.Erinnerung";
    public const string AnfrageAnKoordination = "Anfrage.AnKoordination";

    // Status nach der Zusage: unterwegs durch die zusagende Person, Abbruch durch die anfragende Person.
    public const string AnfrageUnterwegs = "Anfrage.Unterwegs";
    public const string AnfrageAbgebrochen = "Anfrage.Abgebrochen";

    // Abschluss durch die zusagende Person, mit dem gemeldeten Auftragswert und der Vermittlungsgebühr.
    public const string AnfrageErledigt = "Anfrage.Erledigt";

    // Rückmeldungen der anfragenden Person nach dem Abschluss: Beanstandung mit dem gemeldeten Betrag, Bewertung mit
    // den Sternen; Grund und Anmerkung stehen nie im Protokoll.
    public const string AnfrageBeanstandet = "Anfrage.Beanstandet";
    public const string AnfrageBewertet = "Anfrage.Bewertet";

    // Koordination: Helferprofil sperren und entsperren (ohne Grund), Beanstandung als geklärt markieren.
    public const string ProfilGesperrt = "Profil.Gesperrt";
    public const string ProfilEntsperrt = "Profil.Entsperrt";
    public const string BeanstandungGeklaert = "Anfrage.BeanstandungGeklaert";

    // Auswertung erstellt, mit Zeitraum und gegebenenfalls gewählter Region, ohne Zahlen.
    public const string AuswertungErstellt = "Auswertung.Erstellt";

    // Plattformbetrieb und Mandantenadministration: Rolle eines Kontos geändert (alte und neue Rolle), Region angelegt,
    // ein- oder ausgeschaltet.
    public const string KontoRolleGeaendert = "Konto.RolleGeaendert";

    // Rechte der betroffenen Person: Auskunft erstellt, Konto auf eigenen Wunsch gelöscht (nur Anzahlen).
    public const string KontoAuskunft = "Konto.Auskunft";
    public const string KontoGeloescht = "Konto.Geloescht";
    public const string RegionAngelegt = "Region.Angelegt";
    public const string RegionEingeschaltet = "Region.Eingeschaltet";
    public const string RegionAusgeschaltet = "Region.Ausgeschaltet";

    // Bereinigung nach den Aufbewahrungsfristen: je Region die Anzahl gelöschter Angaben, ohne Inhalte.
    public const string BereinigungAusgefuehrt = "Bereinigung.Ausgefuehrt";

    public const string ObjektVerstaendnis = "Verstaendnis";
    public const string ObjektAnfrage = "Anfrage";
    public const string ObjektHelferprofil = "Helferprofil";
    public const string ObjektAuswertung = "Auswertung";
    public const string ObjektKonto = "Konto";
    public const string ObjektRegion = "Region";
}
