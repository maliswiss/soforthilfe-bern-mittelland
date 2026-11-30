namespace Soforthilfe.Datenzugriff.Modell;

/// <summary>
/// Stand eines Vorschlags aus Sicht der helfenden Person. Die Zahlenwerte gelten auch an der Schnittstelle;
/// gespeichert wird der Name.
/// </summary>
public enum Vorschlagsstatus
{
    // Vorgeschlagen, aber noch nicht angefragt; die helfende Person sieht die Anfrage noch nicht.
    Vorgeschlagen = 0,

    // Von der anfragenden Person angefragt, Antwort ausstehend.
    Benachrichtigt = 1,

    // Zugesagt; die Kontaktdaten beider Seiten sind freigegeben.
    Angenommen = 2,

    // «Kann nicht helfen»; dieselbe Anfrage geht nicht erneut an diese Person.
    Abgelehnt = 3,

    // Nicht mehr aktuell, weil eine andere Person zugesagt hat.
    Abgelaufen = 4,
}
