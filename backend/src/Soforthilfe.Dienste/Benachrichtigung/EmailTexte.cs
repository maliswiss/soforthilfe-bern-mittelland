using Soforthilfe.Dienste.Hinweise;

namespace Soforthilfe.Dienste.Benachrichtigung;

/// <summary>
/// Betreff und Text der E-Mail zu einem Hinweis, auf Deutsch und Französisch. Die E-Mail nennt wie der Hinweis in
/// Echtzeit nur, dass sich etwas geändert hat, und verlinkt auf die Anfrage: keine Namen, Adressen, Telefonnummern
/// oder Beschreibungen. Was genau geschehen ist, sieht die Person nach der Anmeldung.
/// </summary>
public static class EmailTexte
{
    private static readonly Dictionary<string, (string Deutsch, string Franzoesisch)> Saetze = new()
    {
        [Hinweisarten.NeueAnfrage] = ("Eine Anfrage wartet auf Ihre Antwort.", "Une demande attend votre réponse."),
        [Hinweisarten.Zugesagt] = ("Ihre Anfrage wurde zugesagt.", "Votre demande a été acceptée."),
        [Hinweisarten.Abgesagt] = ("Eine angefragte Person hat abgesagt.", "Une personne sollicitée a refusé."),
        [Hinweisarten.SucheErweitert] = ("Die Suche für Ihre Anfrage wurde erweitert.", "La recherche pour votre demande a été élargie."),
        [Hinweisarten.Erinnerung] = ("Ihre Anfrage hat noch keine Zusage.", "Votre demande n’a pas encore été acceptée."),
        [Hinweisarten.AnKoordination] = ("Ihre Anfrage liegt jetzt bei der Koordination.", "Votre demande est maintenant entre les mains de la coordination."),
        [Hinweisarten.NichtMehrOffen] = ("Eine Anfrage an Sie ist nicht mehr offen.", "Une demande qui vous était adressée n’est plus ouverte."),
        [Hinweisarten.Unterwegs] = ("Die helfende Person ist unterwegs.", "La personne aidante est en route."),
        [Hinweisarten.Abgebrochen] = ("Eine Anfrage wurde abgebrochen.", "Une demande a été annulée."),
        [Hinweisarten.Erledigt] = ("Der Einsatz wurde als erledigt gemeldet.", "L’intervention a été signalée comme terminée."),
        [Hinweisarten.Beanstandet] = ("Der gemeldete Auftragswert wurde beanstandet.", "Le montant annoncé a été contesté."),
        [Hinweisarten.Bewertet] = ("Ihr Einsatz wurde bewertet.", "Votre intervention a été évaluée."),
    };

    /// <summary>Alle Arten mit Text; die Tests prüfen, dass jede Art einen hat.</summary>
    public static IReadOnlyCollection<string> Arten => Saetze.Keys;

    public static (string Betreff, string Text) Erstellen(Hinweis hinweis, string plattformadresse)
    {
        var (deutsch, franzoesisch) = Saetze.TryGetValue(hinweis.Art, out var satz)
            ? satz
            : ("Es gibt Neuigkeiten zu Ihrer Anfrage.", "Il y a du nouveau concernant votre demande.");
        var link = $"{plattformadresse.TrimEnd('/')}/anfragen/{hinweis.AnfrageId}";
        var betreff = $"Soforthilfe Bern/Mittelland: {deutsch}";
        var text = $"""
            Guten Tag

            {deutsch}
            Details sehen Sie nach der Anmeldung: {link}

            ---

            Bonjour

            {franzoesisch}
            Vous trouverez les détails après la connexion : {link}

            Soforthilfe Bern/Mittelland
            Diese E-Mail wurde automatisch gesendet. / Cet e-mail a été envoyé automatiquement.
            """;
        return (betreff, text);
    }
}
