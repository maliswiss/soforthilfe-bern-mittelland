# Screenflow und Bildschirme

Ablauf der Oberfläche von der Startseite über Anmeldung oder Registrierung bis zur erfassten Anfrage, dazu das Helferprofil mit Nachweisen, die Prüfung durch die Koordination und die Vermittlung mit Hinweisen in Echtzeit. Eine Regionswahl gibt es nicht: Die Region folgt bei der Registrierung aus der Postleitzahl und danach aus dem Konto.

## Grundsätze der Oberfläche

| Nr. | Grundsatz | Begründung |
|---|---|---|
| 1 | Rotes Notfallband mit «Jetzt 144 anrufen» auf jeder Seite | Abgrenzung: keine medizinischen Leistungen |
| 2 | Support-Block im Fussbereich, getrennt vom Notfallband | Notfall und Anwendungsstörung dürfen nicht verwechselt werden |
| 3 | Anfrage ohne Anmeldung beginnen, Anmeldung erst vor dem Absenden | niedrige Einstiegshürde, trotzdem nachvollziehbare Identität |
| 4 | Genaue Adresse getrennt von Postleitzahl und Ort | Schutz von Standort- und Personendaten |
| 5 | Region jederzeit erkennbar, bestimmt aus der Postleitzahl statt gewählt | Mandantenfähigkeit ohne zusätzliche Frage an die Person |
| 6 | Das Eingabefeld ist das auffälligste Element der Startseite | der erste Schritt soll ohne Suchen auffindbar sein |

## Gesamtablauf Release 1

```mermaid
flowchart TD
    S["Startseite"] --> I{"Eingabeart"}
    I -->|"Kategorie wählen"| H["Hilfe finden"]
    I -->|"Frei beschreiben"| H
    H --> N{"Notfall-<br/>hinweis?"}
    N -->|"Ja"| NF["Notfallseite<br/>144 anrufen"]
    N -->|"Nein"| A{"Angemeldet?"}
    A -->|"Nein"| VS["Vorschau<br/>ohne Namen und Telefonnummern"]
    VS --> AN["Anmeldung oder Registrierung<br/>Region aus der Postleitzahl"]
    AN --> VS2["Vorschau mit Namen"]
    VS2 --> E
    A -->|"Ja"| E["Wo und wann?<br/>Postleitzahl, Ort, Adresse, Zeitfenster"]
    E --> D["Anfrage erfasst<br/>Status offen"]
    D --> M["Meine Anfragen"]
```

Die Eingabe der Startseite bleibt während Anmeldung oder Registrierung im Entwurf erhalten. Ohne Anmeldung zeigt zuerst die unverbindliche Vorschau, wer helfen könnte; nach Anmeldung oder Registrierung erscheint sie mit Namen, und die Postleitzahl geht weiter zu «Wo und wann?». Bleibt die Kategorie beim Freitext offen, führt der Weg ohne Vorschau direkt zur Anmeldung.

## Helferprofil und Freigabe

```mermaid
flowchart TD
    R["Registrierung<br/>Hilfe anbieten"] --> P["Helferprofil<br/>Typ, Ort, Fähigkeiten, Preise"]
    P --> V["Nachweis einreichen<br/>UID, Handelsregister, Telefon, E-Mail, Referenz"]
    V --> K["Koordination<br/>offene Verifizierungen der Region"]
    K -->|"Freigeben"| F["Profil verifiziert"]
    K -->|"Ablehnen"| A["Bemerkung beim Nachweis"]
    A --> V
```

Nach der Anmeldung landen Helfende in «Helfen» (ohne Profil mit dem Hinweis, es anzulegen) und die Koordination auf ihrem Arbeitsplatz.

## Bildschirme

| Nr. | Bildschirm | Pfad | Zugriff | Zweck |
|---|---|---|---|---|
| 01 | Startseite | `/` | offen | Einstieg: Kategorie aus zehn Kacheln oder Anliegen in eigenen Worten, Hinweise für Helfende und fünf Punkte zu Vertrauen und Schutz, darunter transparente Preise; Fusszeile mit Support (Platzhalter), Notfall-Support für wichtige Störungen ausserhalb der Servicezeiten (getrennt von 144), Rechtliches; Quellen und Lizenzen im Impressum |
| 02 | Anmeldung | `/anmeldung` | offen | E-Mail-Adresse und Passwort mit Auge-Knopf zum Einblenden, die Region kommt aus dem Konto; danach zurück zum gewünschten Ziel |
| 03 | Registrierung | `/registrierung` | offen | «Hilfe suchen» oder «Hilfe anbieten», Name, E-Mail-Adresse, freiwillige Telefonnummer, Postleitzahl und Ort (bestimmen die Region), Passwort |
| 04 | Wo und wann? | `/anfrage/erfassen` | Hilfesuchende | beim Freitext die erkannte Kategorie mit Begründung, änderbar oder bei Unsicherheit aus den ähnlichsten zu wählen; Preishinweis vor der Zusage oder «kostenlos»; Postleitzahl mit ergänztem Ort, Adresse mit Hinweis, wer sie wie lange sieht, und Zeitfenster zur Anfrage |
| 05 | Anfrage | `/anfragen/:id` | Hilfesuchende | ohne sichere Kategorie zuerst «Kategorie wählen», danach die Vorschläge; Kategorie, Status, Dringlichkeit, Ort, Suchradius, Beschreibung, kostenlos oder kostenpflichtig mit Preishinweis; Hinweis «erfasst und offen» oder «Passende Helfende sind gefunden»; Vorschläge mit Stand, Begründung, Entfernung, Punktzahl, Teilpunkten als Balken und aufklappbar, Preisangaben; «Diese Person anfragen», «Dringend: alle gleichzeitig anfragen», «Suche erweitern»; nach der Zusage die Kontaktdaten der zusagenden Person; Verlauf des Status und «Anfrage abbrechen» mit Rückfrage ([vermittlung.md](vermittlung.md)); Chat mit der zusagenden Person ([chat.md](chat.md)); nach dem Abschluss der gemeldete Auftragswert mit «Betrag beanstanden» und «Einsatz bewerten» mit 1 bis 5 Sternen und freiwilliger Anmerkung ([vermittlung.md](vermittlung.md#beanstandung-und-bewertung)) |
| 06 | Meine Anfragen | `/anfragen` | Hilfesuchende | eigene Anfragen, neueste zuerst |
| 07 | So funktioniert es | `/so-funktioniert-es` | offen | Ablauf in vier Schritten und Abgrenzung |
| 08 | Notfall | `/notfall` | offen | Notfall-Stopp: «Bitte sofort 144 anrufen», Anrufknopf und Abgrenzung |
| 09 | Helferprofil | `/helfen/profil` | Helfende | Typ, Betriebsname, Postleitzahl und Ort, Adresse, Radius, Fähigkeiten, Preisangaben mit Vorschau des Richtpreises; Nachweise einreichen, Stand der Verifizierung und eingereichte Nachweise mit Bemerkung der Koordination |
| 10 | Koordination | `/koordination` | Koordination | Kennzahlen; Handlungsbedarf mit Anfragen bei der Koordination und beanstandeten Beträgen, je mit Anrufknöpfen und «Als geklärt markieren»; offene Anfragen ohne Zusage; offene Verifizierungen mit Bemerkung, «Freigeben» und «Ablehnen»; Helfende und Betriebe mit Suche, «Profil sperren» mit Grund und Rückfrage, «Sperre aufheben»; Protokoll der Region ([koordination.md](koordination.md)) |
| 11 | Sprachen | `/sprachen` | Plattformbetrieb | importierte Sprachen mit Anzahl Texte und Stand, «Einschalten», «Ausschalten», «Texte ersetzen» und «Löschen»; Sprachdatei importieren mit Prüfung im Browser und deutscher Vorlage ([mehrsprachigkeit.md](mehrsprachigkeit.md)) |
| 12 | Vorschau | `/vorschau` | offen | «Wer könnte helfen?»: beim Freitext ohne sichere Kategorie zuerst die Wahl aus den ähnlichsten oder allen Kategorien; Postleitzahl und Ort, bis drei Helfende mit Begründung, Punktzahl und Preisangaben; ohne Anmeldung Name und Telefonnummer verdeckt, angemeldet mit Namen; «Konto erstellen und Angaben freischalten», «Anmelden» oder «Anfrage erfassen» ([matching.md](matching.md)) |
| 13 | Helfen | `/helfen` | Helfende | Stand von Verfügbarkeit und Verifizierung, bei einer Sperre der Grund; offene Anfragen ohne Namen, Adresse und Kontaktdaten der anfragenden Person mit «Annehmen» und «Ablehnen»; Einsätze nach der Zusage mit Kontaktdaten bis 7 Tage nach dem Abschluss, Anrufknopf, «Ich bin unterwegs» und Chat mit der anfragenden Person; «Erledigt» mit Auftragswert und Vorschau der Vermittlungsgebühr, bei kostenlosen Kategorien ohne Betrag; danach Abrechnung, Beanstandung und Bewertung der anfragenden Person ([vermittlung.md](vermittlung.md#abschluss-und-vermittlungsgebühr)) |
| 14 | Auswertung | `/auswertung` | Koordination, Plattformbetrieb | Zeitraum (Tag, Woche, Monat), Tag und für den Plattformbetrieb die Region; «Bericht erstellen» mit Zusammenfassung in Sätzen, Zahlen, Übersicht je Region, erledigten Einsätzen nach Helfenden und Anfragen im Zeitraum; «CSV herunterladen» und «Drucken» ([auswertung.md](auswertung.md)) |
| 15 | Konten und Rollen | `/konten` | Mandantenadministration, Plattformbetrieb | Konten der eigenen Region oder aller Regionen mit Suche und Filter nach Region und Rolle; Rolle wählen mit Rückfrage und Wirkung der neuen Rolle; das eigene Konto ist gesperrt ([mandanten.md](mandanten.md#konten-und-rollen)) |
| 16 | Regionen | `/regionen` | Plattformbetrieb | Regionen mit Stand und Anzahlen, «Einschalten» und «Ausschalten», neue Region mit Kennung, Name und Gemeinden ([mandanten.md](mandanten.md#regionen-verwalten)) |
| 17 | Impressum | `/impressum` | offen | Betreiberin, Kontakt mit Platzhaltern, Rolle der Plattform, Haftung, Quellen und Lizenzen (© swisstopo, Fotos, Ikonen, MIT-Lizenz) |
| 18 | Nutzungsbedingungen | `/nutzungsbedingungen` | offen | acht Regeln: Vermittlung, kein Notfalldienst, Preise vor der Zusage, Vermittlungsgebühr, Beanstandung, Bewertungen, Sperre, Daten |
| 19 | Datenschutzerklärung | `/datenschutz` | offen | Datenschutzerklärung nach revDSG auf Deutsch und Französisch: Grundsätze in Kürze, verantwortliche Stelle, Daten, Zwecke, Empfänger, Fristen, Rechte, Schutzmassnahmen |
| 20 | Meine Daten | `/meine-daten` | angemeldet, über den eigenen Namen in der Kopfzeile | Konto und Umfang der gespeicherten Angaben, «Alle Daten herunterladen (JSON)»; «Konto löschen» mit Folgen, Passwort und Bestätigung, danach Startseite mit Hinweis; für den Plattformbetrieb ohne Löschung ([anmeldung-und-rollen.md](anmeldung-und-rollen.md#auskunft-und-löschung)) |

## Navigation

| Zustand | Kopfzeile |
|---|---|
| Ohne Anmeldung | Logo mit Region · So funktioniert es · Für Helfende · Anmelden |
| Hilfesuchende | Logo mit Region · So funktioniert es · Meine Anfragen · Name · Abmelden |
| Helfende | Logo mit Region · Helfen · Helferprofil · So funktioniert es · Name · Abmelden |
| Koordination | Logo mit Region · Koordination · Auswertung · So funktioniert es · Name · Abmelden |
| Mandantenadministration | Logo mit Region · Konten und Rollen · So funktioniert es · Name · Abmelden |
| Plattformbetrieb | Logo mit «Alle Regionen» · Auswertung · Konten und Rollen · Regionen · Sprachen · So funktioniert es · Name · Abmelden |
| Andere Rollen | Logo mit Region · So funktioniert es · Name · Abmelden |

Seiten einer bestimmten Rolle führen ohne diese Rolle zur Startseite; die Schnittstelle prüft die Rolle zusätzlich.

Angemeldet verbindet sich die Oberfläche für Hinweise in Echtzeit mit der Schnittstelle. Ein Hinweis erscheint unten rechts für einige Sekunden mit Titel, kurzem Text und «Ansehen»; die offene Seite lädt ihre Daten danach neu, ohne dass die Person etwas tun muss. Chat-Nachrichten erscheinen direkt im offenen Chat, sonst als Hinweis «Neue Nachricht». Texte nach der Art des Hinweises stehen im Bereich `echtzeit` der Sprachdateien.

Am Ende jeder Kopfzeile steht der Sprachumschalter `DE` `FR` ([mehrsprachigkeit.md](mehrsprachigkeit.md)).

«Für Helfende» öffnet die Registrierung mit vorgewählter Kontoart «Hilfe anbieten».

## Prüfungen in der Oberfläche

| Stelle | Prüfung | Meldung |
|---|---|---|
| Startseite | Kategorie gewählt oder Beschreibung mit mindestens zehn Zeichen | «Bitte wählen Sie eine Kategorie.» oder «Bitte beschreiben Sie Ihr Anliegen in einem kurzen Satz.» |
| Registrierung | Mehrwertnummer schon während der Eingabe erkannt (Anforderung A10) | roter Hinweis unter dem Feld, die Registrierung wird nicht gesendet |
| Registrierung | Postleitzahl im Ortschaftenverzeichnis und in einer Region der Plattform | «Für die Postleitzahl … gibt es noch keine Region auf der Plattform.» |
| Anmeldung | gleiche Meldung für falsches Passwort und unbekannte Adresse | «E-Mail-Adresse oder Passwort ist falsch.» |
| Postleitzahl und Ort | Ort aus dem Ortschaftenverzeichnis ergänzt, weitere Ortschaften zur Auswahl | Hinweis, wenn die Postleitzahl mehrere Gemeinden umfasst |
| Standort verwenden | nur auf Klick und nach Freigabe im Browser; übernommen werden Postleitzahl und Ort | «Standort übernommen: … Bitte prüfen»; ohne Freigabe, im Ausland oder ohne sichere Verbindung ein Hinweis, die Felder von Hand auszufüllen |
| Wo und wann? | vierstellige Postleitzahl, Ort ausgefüllt, Postleitzahl in der Region des Kontos | Hinweis über dem Knopf |
| Helferprofil | mindestens eine Fähigkeit; bei bezahlpflichtigen Fähigkeiten Anfahrt und Stundenansatz; Beträge in Franken, Zuschläge in ganzen Prozent | Hinweis über dem Formular |
| Nachweis | Mehrwertnummer schon während der Eingabe erkannt (Anforderung A10); bei der E-Mail-Adresse gilt immer die des Kontos | roter Hinweis unter dem Feld, der Nachweis wird nicht gesendet |

Massgebend bleibt die Schnittstelle; ihre Meldungen (Feld `fehler`) erscheinen unverändert in der Oberfläche.

## Gestaltung

| Nr. | Entscheid | Begründung |
|---|---|---|
| 1 | Farbpalette Tannengrün, Papierweiss, Kiesel, Notrufrot | ruhige, zivile Anmutung; Rot bleibt allein dem Notfall vorbehalten |
| 2 | Archivo für Titel, Source Sans 3 für Text | gut lesbar in kleinen Grössen, klar unterscheidbar |
| 3 | Startseite mit Foto der Stadt Bern, übrige Seiten auf einem weich gezeichneten Foto einer Wiese mit Karten aus Milchglas; abgerundete Karten mit leichtem Schatten | Ortsbezug zur Region, ruhiger Hintergrund; der Inhalt bleibt auf hellen Flächen gut lesbar |
| 4 | Status und Dringlichkeit als Marke mit Wort, nie nur als Farbe | auch ohne Farbwahrnehmung verständlich |
| 5 | Ansicht für Mobilgeräte zuerst, Raster ab mittlerer Breite | Hilfesuchende sind oft unterwegs |
| 6 | Kategorien mit 3D-Ikonen, übrige Ikonen als Linien (Lucide), immer mit Wort daneben | schnelle Orientierung; die Ikonen sind dekorativ und werden nicht vorgelesen |
| 7 | Eigenes Logo: Standortnadel mit Haus, Hand und Münster | Hilfe in der Nähe, erkennbar auch als Symbol im Browser und auf dem Startbildschirm |

Die Farben und Schriften stehen in [`frontend/src/style.css`](../frontend/src/style.css), alle Texte in [`frontend/src/sprachen/de.json`](../frontend/src/sprachen/de.json), Bilder in `frontend/src/assets`. Herkunft und Lizenz der Bilder und Ikonen: [drittkomponenten.md](drittkomponenten.md#bilder-und-ikonen).
