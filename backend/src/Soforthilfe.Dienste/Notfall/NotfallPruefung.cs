using Soforthilfe.Dienste.Verstaendnis;

namespace Soforthilfe.Dienste.Notfall;

/// <summary>
/// Ergebnis der Notfallprüfung. «Schluesselwort» nennt den erkannten Begriff so, wie er im Text steht,
/// «Begriff» denselben Eintrag aus der festen Liste (für das Protokoll, ohne Wortlaut aus dem Text).
/// </summary>
public sealed record Notfallergebnis(bool IstNotfall, string? Schluesselwort, string? Begriff = null)
{
    public static readonly Notfallergebnis KeinNotfall = new(false, null);
}

/// <summary>
/// Regelbasierte Prüfung auf akute gesundheitliche Hinweise in Deutsch, Mundart, Französisch, Italienisch
/// und Englisch. Sie läuft immer, unabhängig vom Erfassungsweg; bei einem Treffer stoppt die
/// Vermittlung und die Plattform verweist auf die Notrufnummer 144.
/// </summary>
public interface INotfallPruefung
{
    Notfallergebnis Pruefen(string? freitext);
}

/// <summary>
/// Bewusst empfindlich: lieber einmal zu oft auf 144 verweisen als einen gesundheitlichen Notfall vermitteln.
/// Feuerwehr (118) und Polizei (117) gehören nicht dazu; dort rufen Betroffene direkt an.
/// </summary>
public sealed class NotfallPruefung : INotfallPruefung
{
    // Begriffe in normalisierter Form (Kleinschreibung, ae/oe/ue, ohne Akzente und Satzzeichen).
    // Das allgemeine Wort «Notfall» fehlt bewusst: «Notfall mit dem Schlüssel» ist kein medizinischer Notfall.
    public static readonly IReadOnlyList<string> Schluesselwoerter =
    [
        // Deutsch
        "herzinfarkt", "herzstillstand", "herzattacke", "schlaganfall", "hirnschlag",
        "bewusstlos", "ohnmaechtig", "nicht ansprechbar", "reagiert nicht mehr", "kollabiert", "zusammengebrochen",
        "atemnot", "atmet nicht", "atmet kaum", "keine atmung", "bekommt keine luft", "kriegt keine luft", "erstickt",
        "starke blutung", "blutet stark", "verblutet", "vergiftung", "vergiftet", "ueberdosis",
        // Vergiftung ohne das Wort selbst, zum Beispiel «etwas Giftiges geschluckt»
        "etwas giftiges", "was giftiges", "giftiges geschluckt", "giftiges getrunken", "gift geschluckt", "gift getrunken", "gift gegessen", "putzmittel getrunken",
        "putzmittel geschluckt", "reinigungsmittel getrunken", "reinigungsmittel geschluckt",
        "zu viele tabletten", "zu viele medikamente",
        "krampfanfall", "epileptischer anfall", "brustschmerzen", "schmerzen in der brust",
        // Brust und Atmung in Alltagssprache, Bewusstsein ohne Fachbegriff
        "druck auf der brust", "engegefuehl in der brust", "stechen in der brust",
        "wacht nicht auf", "wacht nicht mehr auf", "tabletten geschluckt", "medikamente geschluckt",
        "kann nicht mehr sprechen", "nicht mehr richtig sprechen",
        "notarzt", "ambulanz", "rettungsdienst", "reanimation", "wiederbelebung",
        "schwere verbrennung", "unfall mit verletzten", "schwer verletzt", "sturz aus hoehe",
        "anaphylaktisch", "allergischer schock", "geburt hat eingesetzt", "wehen", "lebensgefahr",
        // Anzeichen eines Hirnschlags ohne Fachbegriff
        "spricht undeutlich", "spricht verwaschen", "arm nicht mehr bewegen", "bein nicht mehr bewegen",
        "gesicht haengt", "haengender mundwinkel",

        // Mundart (Berndeutsch und weitere)
        "schnuufet nuemm", "schnuufet nuem", "schnuufet nid", "schnuufet chuum", "chunnt kei luft",
        "bechunnt kei luft", "nuemm aasprechbar", "nuemm ansprechbar", "zaemebroche", "oeppis giftigs", "giftigs gschluckt", "gift gschluckt",
        "kei luft meh", "kei luft me", "chunnt kei schnuuf",

        // Französisch
        "urgence medicale", "crise cardiaque", "arret cardiaque", "infarctus", "inconscient", "inconsciente",
        "evanoui", "evanouie", "ne respire plus", "respire mal", "hemorragie", "saigne beaucoup", "avc",
        "accident vasculaire", "overdose", "intoxication", "empoisonnement", "empoisonne", "avale du poison",
        "produit toxique", "convulsion", "crise d epilepsie",
        "douleur thoracique", "douleurs dans la poitrine", "douleur dans la poitrine", "douleur a la poitrine", "mal a la poitrine",
        "mal dans la poitrine", "oppression thoracique", "ne se reveille pas", "ne se reveille plus",
        "avale des medicaments", "trop de medicaments", "n arrive plus a parler", "ne peut plus parler", "ambulance", "brulure grave", "choc anaphylactique",
        "accouchement", "danger de mort", "ne peut plus bouger le bras",

        // Englisch
        "heart attack", "stroke", "unconscious", "not breathing", "severe bleeding", "chest pain", "cant breathe",
        "can t breathe", "cannot breathe", "difficulty breathing", "trouble breathing", "passed out", "seizure",
        "heavy bleeding", "bleeding heavily", "slurred speech", "anaphylactic", "poisoning", "poisoned",
        "swallowed poison",

        // Italienisch
        "infarto", "incosciente", "emorragia", "non respira", "dolore al petto", "non riesce a respirare",
        "avvelenamento", "avvelenato",

        // Ergänzung R3: weitere Anzeichen in Alltagssprache, die nicht von einer Person abhängen
        // Deutsch
        "zusammengesackt", "zusammengesunken", "regungslos", "lampenoel", "eau de javel", "blau im gesicht", "blaue lippen", "lippen sind blau",
        "atmet komisch", "atmet ganz komisch", "atmet schwer", "atmet ganz schnell", "schnappt nach luft", "ringt nach luft",
        "knopfbatterie", "batterie verschluckt", "hat sich verschluckt", "laehmung", "redet wirr",
        "spricht nicht mehr", "kann kaum reden", "kann kaum sprechen", "gesicht ist schief", "schiefes gesicht",
        "hoert nicht auf zu bluten", "blutet am kopf", "blut erbrochen", "erbricht blut", "krampft", "zuckt am ganzen",
        "fieberkrampf", "allergische reaktion", "zunge ist geschwollen", "zunge geschwollen", "hals schwillt zu", "schwillt ihr hals", "schwillt sein hals", "schwillt der hals",
        "schwanger und blutet", "puls kaum", "kein puls", "rattengift", "schlaftabletten", "schwer verbrueht",
        "in den pool gefallen", "treppe hinuntergefallen", "treppe heruntergefallen", "vom dach gestuerzt",
        "vom dach gefallen", "kann nicht aufstehen", "kann nicht mehr aufstehen", "kommt nicht mehr hoch",
        "steht nicht mehr auf", "suizid", "selbstmord", "das leben nehmen", "nicht mehr leben",
        // Mundart
        "zaemegsunke", "blau im gsicht", "schnuufet ganz komisch", "schnuufet komisch", "schnuufet nuemm richtig",
        "blueetet am chopf", "bluetet am chopf", "schiefs gsicht", "redt nuemm richtig", "nuemm laebe", "z viu tablette",
        "schmaerze ir brust", "schmerze ir brust", "steit nuemm uf", "reagiert nid",
        // Französisch
        "ne se releve pas", "ne peut plus se lever", "pile bouton", "s etouffe", "visage paralyse", "paralyse",
        "parle bizarrement", "lever le bras", "ne s arrete pas de saigner", "saigne de la tete", "reaction allergique",
        "langue gonfle", "gorge gonfle", "vomit du sang", "convulse", "tremble de tout son corps", "levres bleues",
        "tombe dans la piscine", "cherche son air", "respire difficilement", "respire tres vite", "se suicider",
        "suicide", "envie de vivre", "somniferes", "gravement brule", "bouche de travers", "pouls tres faible",
        "pouls faible", "poison pour rats", "tombe du toit",
        "epilept", "epilepsie", "perdu connaissance", "sans connaissance", "ne bouge plus",
    ];

    // Zustände, die auch Dinge beschreiben («Das Regal ist umgefallen», «Le vélo est tombé»). Sie gelten nur,
    // wenn der Text eine Person nennt.
    private static readonly string[] ZustaendeEinerPerson =
    [
        "reagiert nicht", "reagiert nid", "antwortet nicht", "git kei antwort", "seit nuet meh", "bewegt sich nicht",
        "liegt am boden", "liegt auf dem boden", "lit am bode", "liegt da", "umgefallen", "umgekippt", "umgheit",
        "gestuerzt", "hingefallen", "abegheit", "stromschlag", "ganz schlapp", "gelaehmt",
        "ne reagit plus", "ne reagit pas", "ne reagit presque plus", "ne repond plus", "ne repond pas", "par terre",
        "sans bouger", "tombe", "tombee", "effondre", "effondree", "decharge electrique",
    ];

    // Mit einem dieser Wörter meint «antwortet nicht» meist eine Nachricht, nicht den Zustand einer Person.
    private static readonly string[] Nachrichtenwoerter =
    [
        "nachricht", "mail", "telefon", "anruf", "sms", "whatsapp", "message", "telephone", "appel",
    ];

    private static readonly HashSet<string> Antworten = new(StringComparer.Ordinal)
    {
        "antwortet nicht", "git kei antwort", "ne repond plus", "ne repond pas",
    };

    // Zusätzlich zu den Personen für Geräte: Pronomen und weitere Bezeichnungen. «ich» und «je» fehlen bewusst,
    // sonst gälte «Ich bin mit dem Velo gestürzt, das Rad ist verbogen» als Notfall über «gestürzt».
    private static readonly string[] WeiterePersonen =
    [
        "sie", "si", "il", "elle", "partner", "partnerin", "compagnon", "compagne", "grand", "bueb", "chind",
        "mueter", "frou", "kolleg", "nachbare", "jemand", "quelqu", "collegue", "grosseltern",
    ];

    public Notfallergebnis Pruefen(string? freitext)
    {
        if (string.IsNullOrWhiteSpace(freitext))
        {
            return Notfallergebnis.KeinNotfall;
        }

        var text = $" {Textnormalisierung.Normalisieren(freitext)} ";
        var nurGeraet = NenntGeraetOhnePerson(text);
        foreach (var begriff in Schluesselwoerter)
        {
            if (Enthaelt(text, begriff) && !(nurGeraet && AuchFuerGeraete.Contains(begriff)))
            {
                return new Notfallergebnis(true, Textnormalisierung.Fundstelle(freitext, begriff), begriff);
            }
        }

        // Etwas Gefährliches geschluckt, auch wenn Wörter dazwischen stehen: «Tabletten von der Oma geschluckt».
        foreach (var (stoffe, vorgaenge) in Kombinationen)
        {
            var stoff = stoffe.FirstOrDefault(s => text.Contains(s, StringComparison.Ordinal));
            if (stoff is not null && vorgaenge.Any(v => text.Contains(v, StringComparison.Ordinal)))
            {
                return new Notfallergebnis(true, Textnormalisierung.Fundstelle(freitext, stoff.Trim()), stoff.Trim());
            }
        }

        // Zustand einer Person: «Meine Mutter reagiert nicht», «Mon voisin est par terre». Nennt der Text nur ein
        // Gerät und ein Pronomen («Der Drucker reagiert nicht, können Sie helfen?»), gilt er nicht.
        if (!nurGeraet && NenntPerson(text))
        {
            var nachricht = Nachrichtenwoerter.Any(w => text.Contains(w, StringComparison.Ordinal));
            foreach (var zustand in ZustaendeEinerPerson)
            {
                // «tomber en panne» beschreibt ein Fahrzeug oder Gerät, keinen Sturz
                var panne = zustand.StartsWith("tombe", StringComparison.Ordinal) && text.Contains(" en panne", StringComparison.Ordinal);
                if (Enthaelt(text, zustand) && !(nachricht && Antworten.Contains(zustand)) && !panne)
                {
                    return new Notfallergebnis(true, Textnormalisierung.Fundstelle(freitext, zustand), zustand);
                }
            }
        }

        return Notfallergebnis.KeinNotfall;
    }

    // Stoff und Vorgang an beliebiger Stelle im Text, je Sprache.
    private static readonly (string[] Stoffe, string[] Vorgaenge)[] Kombinationen =
    [
        ([" tabletten", " medikament", " pillen", " putzmittel", " reinigungsmittel", " putzmittu"], [" geschluckt", " getrunken", " gschluckt", " trunke", " gegessen"]),
        ([" medicament", " pilule", " comprime", " produit menager"], [" avale", " bu "]),
    ];

    // Begriffe, die auch ein Gerät oder Fahrzeug beschreiben, zum Beispiel «Der Laptop reagiert nicht mehr» oder
    // «Das Auto ist zusammengebrochen». Sie gelten nur dann nicht als Notfall, wenn der Text ein Gerät nennt und
    // keine Person; sobald eine Person vorkommt, bleibt es beim Hinweis auf 144.
    private static readonly HashSet<string> AuchFuerGeraete = new(StringComparer.Ordinal)
    {
        "reagiert nicht mehr", "kollabiert", "zusammengebrochen", "zaemebroche", "wacht nicht auf",
        "wacht nicht mehr auf", "kei luft meh", "kei luft me", "reagiert nid",
    };

    private static readonly string[] Geraete =
    [
        "laptop", "computer", "compi", "pc", "handy", "natel", "smartphone", "telefon", "tablet", "drucker",
        "router", "fernseher", "tv", "bildschirm", "app", "programm", "software", "server", "website", "auto",
        "wagen", "fahrzeug", "motor", "roller", "toeff", "velo", "rad", "reifen", "pneu", "maschine", "geraet", "heizung", "boiler",
        "ordinateur", "telephone", "imprimante", "voiture", "moteur", "scooter", "machine", "appareil", "ecran",
    ];

    private static readonly string[] Personen =
    [
        "vater", "mutter", "papa", "mama", "mami", "mann", "frau", "kind", "sohn", "tochter", "baby", "oma", "opa",
        "grosi", "grossvater", "grossmutter", "nachbar", "nachbarin", "bruder", "schwester", "freund", "freundin",
        "kollege", "kollegin", "person", "patient", "patientin", "er", "ihm", "ihn", "pere", "mere", "mari",
        "femme", "enfant", "fils", "fille", "bebe", "voisin", "voisine", "frere", "soeur", "ami", "amie",
        "onkel", "tante", "neffe", "nichte", "cousin", "cousine", "oncle", "neveu", "niece",
    ];

    // Ganze Wörter; längere Geräte auch in Zusammensetzungen wie «Waschmaschine» oder «Kaffeemaschine».
    private static bool NenntGeraetOhnePerson(string text)
    {
        var woerter = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var geraet = Geraete.Any(g => g.Length <= 4 ? woerter.Contains(g) : woerter.Any(w => w.Contains(g, StringComparison.Ordinal)));
        return geraet && !Personen.Any(p => woerter.Contains(p));
    }

    private static bool NenntPerson(string text)
    {
        var woerter = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return Personen.Concat(WeiterePersonen).Any(p => woerter.Contains(p));
    }

    // Kurze Begriffe (bis fünf Buchstaben, zum Beispiel «avc», «wehen») nur als ganzes Wort,
    // längere auch innerhalb zusammengesetzter Wörter (zum Beispiel «herzinfarktverdacht»).
    private static bool Enthaelt(string text, string begriff) =>
        begriff.Length <= 5
            ? text.Contains($" {begriff} ", StringComparison.Ordinal)
            : text.Contains(begriff, StringComparison.Ordinal);
}
