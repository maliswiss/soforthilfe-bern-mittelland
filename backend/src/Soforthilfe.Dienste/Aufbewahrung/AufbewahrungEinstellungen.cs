namespace Soforthilfe.Dienste.Aufbewahrung;

/// <summary>
/// Aufbewahrungsfristen je Datenart und Takt der Bereinigung, aus dem Abschnitt «Aufbewahrung» der Konfiguration.
/// </summary>
/// <param name="AdresseTage">Adresse und Kontaktdaten nach dem Abschluss.</param>
/// <param name="InhaltTage">Text, Zeitfenster, Chat und Vorschläge abgeschlossener, abgebrochener und gestoppter Anfragen.</param>
/// <param name="NachweisTage">Abgelehnte Nachweise nach dem Entscheid.</param>
/// <param name="ProtokollTage">Einträge im Protokoll sicherheitsrelevanter Vorgänge.</param>
/// <param name="AbrechnungJahre">Abgeschlossene Anfragen ohne Personendaten, mit Auftragswert und Vermittlungsgebühr.</param>
/// <param name="Pruefintervall">Takt der Bereinigung im Hintergrund.</param>
public sealed record AufbewahrungEinstellungen(
    int AdresseTage,
    int InhaltTage,
    int NachweisTage,
    int ProtokollTage,
    int AbrechnungJahre,
    TimeSpan Pruefintervall)
{
    // Adresse 7 Tage; Inhalte und abgelehnte Nachweise 90 Tage; Protokoll ein Jahr (genug, um Vorfälle nachzuvollziehen);
    // Abrechnung 10 Jahre wie Geschäftsbücher und Belege (Art. 958f OR). Die Bereinigung läuft stündlich.
    public static AufbewahrungEinstellungen Standard { get; } = new(7, 90, 90, 365, 10, TimeSpan.FromHours(1));

    /// <summary>
    /// Fristen von mindestens einem Tag beziehungsweise Jahr, Inhalte nicht vor der Adresse, und ein Takt grösser als
    /// null; sonst startet die Schnittstelle nicht.
    /// </summary>
    public AufbewahrungEinstellungen Geprueft() =>
        AdresseTage >= 1 && InhaltTage >= AdresseTage && NachweisTage >= 1 && ProtokollTage >= 1 && AbrechnungJahre >= 1
        && Pruefintervall > TimeSpan.Zero
            ? this
            : throw new InvalidOperationException(
                "Aufbewahrungsfristen müssen mindestens einen Tag betragen, Inhalte mindestens so lange wie die Adresse, das Prüfintervall mehr als null.");
}
