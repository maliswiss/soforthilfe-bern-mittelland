namespace Soforthilfe.Dienste.Protokoll;

/// <summary>
/// Feste Namen der protokollierten Vorgänge und der betroffenen Bereiche.
/// </summary>
public static class ProtokollAktionen
{
    public const string NotfallStopp = "Notfall.Stopp";

    // Weg der Einordnung einer neuen Anfrage, ohne Freitext und ohne Personendaten.
    public const string AnfrageEingeordnet = "Anfrage.Eingeordnet";

    // Vorschläge des Smart-Matchings, nur mit Anzahl.
    public const string AnfrageVorgeschlagen = "Anfrage.Vorgeschlagen";

    // Vermittlung: Anfrage an eine helfende Person, Zusage und Absage, ohne Namen und Kontaktdaten.
    public const string VorschlagAngefragt = "Vorschlag.Angefragt";
    public const string VorschlagAngenommen = "Vorschlag.Angenommen";
    public const string VorschlagAbgelehnt = "Vorschlag.Abgelehnt";

    public const string ObjektVerstaendnis = "Verstaendnis";
    public const string ObjektAnfrage = "Anfrage";
}
