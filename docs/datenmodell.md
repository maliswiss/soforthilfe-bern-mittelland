# Datenmodell

Die Daten liegen in PostgreSQL mit PostGIS. Das Schema entsteht ausschliesslich über die Migrationen von Entity Framework Core in [`backend/src/Soforthilfe.Datenzugriff/Migrations`](../backend/src/Soforthilfe.Datenzugriff/Migrations).

## Übersicht

```mermaid
erDiagram
  REGION |o--o{ KONTO : "gehört zu"
  REGION ||--o{ HELFERPROFIL : "gehört zu"
  REGION ||--o{ ANFRAGE : "gehört zu"
  HELFERPROFIL ||--o{ VERIFIZIERUNG : "hat"
  REGION |o--o{ PROTOKOLLEINTRAG : "gehört zu"
  KONTO ||--o| HELFERPROFIL : hat
  KONTO ||--o{ ANFRAGE : stellt
  KATEGORIE ||--o{ SKILL : umfasst
  KATEGORIE |o--o{ ANFRAGE : ordnet
  HELFERPROFIL }o--o{ SKILL : bietet
  ANFRAGE ||--o{ VORSCHLAG : erhält
  HELFERPROFIL ||--o{ VORSCHLAG : "wird vorgeschlagen"
  HELFERPROFIL |o--o{ ANFRAGE : "sagt zu"
  ANFRAGE ||--o{ STATUSEINTRAG : "hat Verlauf"
  ANFRAGE ||--o{ NACHRICHT : "hat Chat"
  KONTO |o--o{ NACHRICHT : "sendet"
  ANFRAGE ||--o| BEWERTUNG : "wird bewertet"
  HELFERPROFIL ||--o{ BEWERTUNG : erhält

  REGION {
    uuid Id PK
    text Kennung UK
    text Name
    bool Aktiv
    int[] Gemeinden
  }
  KONTO {
    uuid Id PK
    uuid RegionId FK
    text EMail UK
    text Anzeigename
    text Telefon
    text PasswortHash
    text Rolle
    timestamptz GeloeschtAm
  }
  KATEGORIE {
    uuid Id PK
    text Kennung UK
    text Bezeichnung
    bool Kostenpflichtig
    bool NurOrientierung
    int Reihenfolge
  }
  SKILL {
    uuid Id PK
    uuid KategorieId FK
    text Kennung UK
    text Bezeichnung
  }
  HELFERPROFIL {
    uuid Id PK
    uuid KontoId FK
    uuid RegionId FK
    text Typ
    text Betriebsname
    text Beschreibung
    text Adresse
    text Postleitzahl
    text Ort
    geography Standort
    int EinsatzradiusKm
    decimal AnfahrtChf
    decimal StundenansatzChf
    int NachtzuschlagProzent
    int WochenendzuschlagProzent
    bool MwstPflichtig
    bool Einsatzbereit
    text Verifizierung
    text Sperrgrund
    timestamptz GesperrtAm
    uuid GesperrtVonId
    text VerifizierungVorSperre
    bool Partner
    double Bewertungsschnitt
    int AnzahlBewertungen
    int AnzahlEinsaetze
  }
  ANFRAGE {
    uuid Id PK
    uuid RegionId FK
    uuid KontoId FK
    uuid KategorieId FK
    text Freitext
    text Postleitzahl
    text Ort
    text Adresse
    text Zeitfenster
    text Prioritaet
    text Status
    text Erfassungsweg
    float EinordnungKonfidenz
    int EinordnungDauerMs
    int SuchradiusKm
    timestamptz AngenommenAm
    uuid AngenommenVonHelferprofilId FK
    timestamptz ErinnertAm
    timestamptz AnKoordinationAm
    timestamptz ErledigtAm
    numeric Auftragswert
    numeric Vermittlungsgebuehr
    numeric Gebuehrensatz
    timestamptz BeanstandetAm
    varchar Beanstandungsgrund
    timestamptz BeanstandungGeklaertAm
  }
  ORTSCHAFT {
    int Id PK
    text Postleitzahl
    text Zusatzziffer
    text Name
    text Gemeinde
    int BfsNummer
    text Kanton
    double Adressenanteil
    text Sprache
    geography Standort
  }
  VERIFIZIERUNG {
    uuid Id PK
    uuid RegionId FK
    uuid HelferprofilId FK
    text Art
    text Nachweiswert
    text Status
    text Bemerkung
    uuid GeprueftVonId
    timestamptz EingereichtAm
    timestamptz GeprueftAm
  }
  PROTOKOLLEINTRAG {
    bigint Id PK
    uuid RegionId FK
    text Aktion
    text Objekt
    text ObjektId
    text Detail
    timestamptz Zeitpunkt
  }
  VORSCHLAG {
    uuid Id PK
    uuid RegionId FK
    uuid AnfrageId FK
    uuid HelferprofilId FK
    int Rang
    double Punktzahl
    int DistanzMeter
    double TeilpunkteDistanz
    double TeilpunkteFaehigkeit
    double TeilpunkteBewertung
    double TeilpunkteVerfuegbarkeit
    double TeilpunkteErfahrung
    double GewichtDistanz
    double GewichtFaehigkeit
    double GewichtBewertung
    double GewichtVerfuegbarkeit
    double GewichtErfahrung
    boolean PartnerBevorzugt
    text Begruendung
    timestamptz ErstelltAm
    text Status
    timestamptz AngefragtAm
    timestamptz BeantwortetAm
  }
  STATUSEINTRAG {
    uuid Id PK
    uuid RegionId FK
    uuid AnfrageId FK
    text Status
    timestamptz Zeitpunkt
    text Ausloeser
  }
  NACHRICHT {
    uuid Id PK
    uuid RegionId FK
    uuid AnfrageId FK
    text Seite
    uuid AbsenderKontoId FK
    varchar Text
    timestamptz GesendetAm
  }
  BEWERTUNG {
    uuid Id PK
    uuid RegionId FK
    uuid AnfrageId FK, UK
    uuid HelferprofilId FK
    int Sterne
    varchar Text
    timestamptz ErstelltAm
  }
  SPRACHE {
    varchar Code PK
    varchar Name
    boolean Aktiv
    jsonb Texte
    int AnzahlTexte
    timestamptz GeaendertAm
    uuid GeaendertVonId
  }
```

## Tabellen

| Tabelle | Inhalt | Region |
|---|---|---|
| `Regionen` | Mandanten der Plattform mit ihren Gemeinden (BFS-Nummern) | ist selbst die Region |
| `Konten` | Personen mit Rolle, E-Mail-Adresse, Passwort-Hash und freiwilliger Telefonnummer | genau eine; der Plattformbetrieb hat keine |
| `Kategorien` | Kategorien der Startseite, kostenlos oder kostenpflichtig | für alle Regionen gleich |
| `Skills` | Fähigkeiten je Kategorie | für alle Regionen gleich |
| `Helferprofile` | Privatperson oder Betrieb, Einsatzgebiet, Radius, Fähigkeiten und Verfügbarkeit helfender Personen ([helferprofil.md](helferprofil.md)) | genau eine |
| `Verifizierungen` | Nachweise zu Helferprofilen ohne Ausweisdokumente: Art, normalisierter Wert, Stand der Prüfung ([verifizierung.md](verifizierung.md)) | genau eine |
| `HelferprofilSkills` | Zuordnung Profil zu Fähigkeit | über das Profil |
| `Anfragen` | Anliegen mit Kategorie und/oder Freitext, Ort, Zeitfenster, Dringlichkeit, Status und erweitertem Suchradius | genau eine |
| `Vorschlaege` | Vorschläge des Smart-Matchings je Anfrage mit Rang, Punktzahl, Teilpunkten, Gewichten und Begründung ([matching.md](matching.md)), dazu Stand der Vermittlung mit Zeitpunkt von Anfrage und Antwort ([vermittlung.md](vermittlung.md)) | genau eine |
| `Nachrichten` | Chat je Anfrage zwischen der anfragenden und der zusagenden Person ([chat.md](chat.md)) | genau eine |
| `Bewertungen` | Bewertung eines abgeschlossenen Einsatzes durch die anfragende Person: 1 bis 5 Sterne und freiwillige Anmerkung, höchstens eine je Anfrage ([vermittlung.md](vermittlung.md#beanstandung-und-bewertung)) | genau eine |
| `Statusverlauf` | Jeder Statuswechsel einer Anfrage mit Zeitpunkt und auslösender Seite, ohne Personen ([vermittlung.md](vermittlung.md#status-der-anfrage)) | genau eine |
| `Protokoll` | Sicherheitsrelevante Vorgänge wie der Notfall-Stopp, ohne Personendaten | eine oder keine (ohne Anmeldung) |
| `Sprachen` | Importierte Sprachen der Oberfläche mit ihren Texten ([mehrsprachigkeit.md](mehrsprachigkeit.md)) | für alle Regionen gleich |
| `Ortschaften` | Amtliches Ortschaftenverzeichnis von swisstopo: Postleitzahl, Ortschaft, Gemeinde mit Adressenanteil, Kanton und Punkt | für alle Regionen gleich |

## Stammdaten

Stammdaten kommen mit festen Kennungen über die Migrationen in jede Datenbank.

| Art | Inhalt |
|---|---|
| Region | `bern-mittelland` (Soforthilfe Bern/Mittelland) mit den 74 Gemeinden des Verwaltungskreises Bern-Mittelland |
| Kategorien, kostenpflichtig | Schlüsseldienst, Kleine Reparatur, Sanitär/Heizung/Elektro, Panne und Abschleppdienst, Transport- und Umzugshilfe, IT- und Handy-Soforthilfe, Reinigung nach Schäden, Lieferung Apotheke und Einkauf |
| Kategorien, kostenlos | Nachbarschaftshilfe, Begleitung und Orientierung |
| Fähigkeiten | je Kategorie eine Fähigkeit mit derselben Kennung |

Weitere Regionen entstehen im laufenden Betrieb als Daten (`POST /api/mandanten`), nicht als Migration. Die Testdaten legen auf diesem Weg die zweite Region `biel-seeland` an.

## Entscheide zum Modell

| Nr. | Entscheid | Begründung |
|---|---|---|
| 1 | Konten, Helferprofile, Verifizierungen und Anfragen tragen eine `RegionId` | Mandantentrennung auf Datenebene, Filter und Schreibprüfung im Datenbankkontext |
| 2 | Kategorien und Fähigkeiten gelten für alle Regionen | eine gemeinsame Auswahl, keine Doppelungen |
| 3 | `Adresse` getrennt von `Postleitzahl` und `Ort` | die genaue Adresse wird später erst nach der Zusage ausgeliefert |
| 4 | `Kostenpflichtig` je Kategorie | strikte Trennung kostenloser und kostenpflichtiger Angebote (Anforderung A12) |
| 5 | `NurOrientierung` je Kategorie | gesundheitliche Anliegen bleiben auf Orientierung, Transport und Begleitung begrenzt |
| 6 | Rolle, Status und Dringlichkeit als Text gespeichert | Daten bleiben ohne Code lesbar; an der Schnittstelle gelten feste Zahlenwerte |
| 7 | Eine E-Mail-Adresse gehört plattformweit zu genau einem Konto | eindeutige Anmeldung, keine Verwechslung zwischen Regionen |
| 8 | Nur der Passwort-Hash wird gespeichert | kein Klartext, auch nicht in Testdaten |
| 9 | `Protokoll` ohne Konto, IP-Adresse und Eingaben; das Detail nennt nur den Begriff aus der festen Liste | Nachvollziehbarkeit ohne Personendaten; Einträge ohne Region sieht nur der Plattformbetrieb |
| 10 | `Ortschaften` übernimmt jede Zeile des Verzeichnisses, auch mehrere Gemeinden je Ortschaft | der Adressenanteil zeigt, ob eine Postleitzahl mehrere Gemeinden berührt; Punkte als `geography` mit räumlichem Index |
| 11 | `Regionen.Gemeinden` als Liste von BFS-Gemeindenummern; eine Gemeinde gehört zu höchstens einer Region | die Postleitzahl bestimmt über ihre Gemeinden die Region; keine Regionswahl in der Oberfläche |
| 12 | `Helferprofile.Standort` ist der Punkt der Postleitzahl, nie ein genauer Standort | Entfernungen ohne Ortung der Person; ändert sich der Ort, wird der Punkt neu bestimmt |
| 13 | Preise als `numeric(8,2)` ohne MWST, Zuschläge als ganze Prozent | genaue Beträge ohne Rundungsfehler; der Richtpreis wird berechnet und nicht gespeichert ([preise.md](preise.md)) |
| 14 | `Verifizierungen` speichern nur überprüfbare Angaben, keine Dateien | Datenschutz: keine Ausweisdokumente; die Koordination prüft die Angaben in öffentlichen Registern |
| 15 | `Anfragen.Erfassungsweg` als Text, leer ohne Kategorie; `EinordnungKonfidenz` nur bei Regeln, maschinellem Lernen und Kategorieauswahl; `EinordnungDauerMs` hält die Dauer der Einordnung beim Erfassen fest, leer bei älteren Anfragen | Nachvollziehbarkeit der Verständniskette und Auswertung je Weg ([verstaendniskette.md](verstaendniskette.md)) |
| 16 | `Sprachen.Texte` als `jsonb` mit dem Sprachcode als Schlüssel; Deutsch und Französisch bleiben in der Oberfläche mitgeliefert | neue Sprachen und Korrekturen gelten ohne Deployment; ohne Datenbankeintrag bleibt die Oberfläche vollständig |
| 17 | `Vorschlaege` speichern Teilpunkte, Gewichte und Begründung je Vorschlag; eine helfende Person höchstens einmal je Anfrage | jeder Vorschlag bleibt nachvollziehbar, auch wenn sich Gewichte oder Profil später ändern ([matching.md](matching.md)) |
| 18 | Der Stand der Vermittlung liegt am Vorschlag; die Anfrage hält die erste Zusage in `AngenommenAm` und `AngenommenVonHelferprofilId` | Anfrage, Zusage und Absage je Person bleiben nachvollziehbar; die Zusage wird in einem einzigen bedingten Schritt gesetzt, darum gilt genau eine ([vermittlung.md](vermittlung.md)) |
| 19 | `Anfragen.SuchradiusKm` bleibt leer, solange der Radius der Dringlichkeit gilt; gesetzt erst mit «Suche erweitern» | der Radius folgt ohne Erweiterung weiterhin der Dringlichkeit; die Erweiterung ist an der Anfrage sichtbar ([vermittlung.md](vermittlung.md)) |
| 20 | `Anfragen.ErinnertAm` und `AnKoordinationAm` halten die Eskalation ohne Zusage fest | jede Stufe gilt einmal und bleibt sichtbar; die Prüfung setzt sie bedingt, auch bei mehreren Instanzen ([vermittlung.md](vermittlung.md)) |
| 21 | `Statusverlauf` als eigene Tabelle; `Ausloeser` nennt nur die Seite (Plattform, anfragende Person, helfende Person, Koordination), nie eine Person | der Verlauf bleibt nachvollziehbar, ohne zusätzliche Personendaten; der Eintrag entsteht in derselben Speicherung wie der Wechsel |
| 22 | `Nachrichten` mit `Seite` und `AbsenderKontoId` (bei gelöschtem Konto leer, die Seite bleibt); Löschen der Anfrage löscht ihren Chat | der Verlauf bleibt lesbar, ohne die Nachricht an ein gelöschtes Konto zu binden ([chat.md](chat.md)) |
| 23 | `Anfragen.ErledigtAm` und `Auftragswert` (`numeric(10,2)`, Franken) | den Auftragswert meldet die helfende Seite beim Abschluss; Grundlage für Vermittlungsgebühr und Auswertung ([vermittlung.md](vermittlung.md#status-der-anfrage)) |
| 24 | `Anfragen.Vermittlungsgebuehr` (`numeric(10,2)`) und `Gebuehrensatz` (`numeric(5,2)`, Prozent), beim Abschluss gespeichert, leer bei kostenlosen Kategorien | ein später geänderter Satz verändert keine abgeschlossenen Einsätze; die Auswertung summiert gespeicherte Beträge ([vermittlung.md](vermittlung.md#abschluss-und-vermittlungsgebühr)) |
| 25 | `Bewertungen` als eigene Tabelle mit eindeutiger `AnfrageId` und Prüfregel für 1 bis 5 Sterne; `Helferprofile.Bewertungsschnitt` und `AnzahlBewertungen` werden beim Speichern nachgeführt | das Matching liest den Durchschnitt direkt am Profil, ohne bei jedem Vorschlag alle Bewertungen zu zählen; die einzelnen Bewertungen bleiben nachvollziehbar |
| 26 | `Anfragen.BeanstandetAm` und `Beanstandungsgrund` (höchstens 500 Zeichen) an der Anfrage | höchstens eine Beanstandung je Anfrage, bedingt gesetzt; die Koordination sieht Grund und Betrag an derselben Stelle |
| 27 | Sperre am Helferprofil: `Sperrgrund` (höchstens 300 Zeichen), `GesperrtAm`, `GesperrtVonId` und `VerifizierungVorSperre`; der Stand der Prüfung wird «Gesperrt» | gesperrte Profile fallen aus jedem Vorschlag, weil das Matching nur verifizierte Profile nimmt; beim Aufheben gilt der gemerkte Stand wieder. Der Grund steht nur hier, nicht im Protokoll ([koordination.md](koordination.md)) |
| 28 | `Anfragen.BeanstandungGeklaertAm` | die Koordination markiert eine Beanstandung einmal als geklärt; Auftragswert, Gebühr und Grund bleiben unverändert |
| 29 | `Anfragen.Adresse` wird nach der Frist geleert, die Anfrage bleibt | Postleitzahl, Ort und der Ablauf bleiben für Verlauf und Auswertung erhalten; die genaue Adresse gibt es nur so lange, wie sie gebraucht wird ([orte-und-standort.md](orte-und-standort.md#schutz-der-standortdaten)) |
| 30 | `Konten.GeloeschtAm`; beim Löschen auf eigenen Wunsch werden Name, E-Mail-Adresse, Telefon und Passwort entfernt, die Zeile bleibt | abgeschlossene Anfragen behalten ihren Bezug, ohne Personendaten; Auftragswert und Gebühr bleiben für die Abrechnung; ein gelöschtes Konto meldet sich nicht mehr an ([anmeldung-und-rollen.md](anmeldung-und-rollen.md#auskunft-und-löschung)) |

## Testdaten

Mit `Testdaten__Laden=true` lädt die Schnittstelle beim Start fiktive Daten in eine Datenbank ohne Konten: acht Konten auf `beispiel.invalid` in beiden Regionen und im Plattformbetrieb, drei Helferprofile, zwei davon mit Preisangaben, zwei Nachweise und zwei Anfragen. Die CI prüft die Anzahl der Zeilen je Tabelle. Alle Konten, Profile und Anfragen: [testdaten.md](testdaten.md).
