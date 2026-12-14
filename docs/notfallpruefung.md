# Notfallprüfung

Die Plattform vermittelt keine medizinischen Leistungen. Jede Beschreibung in eigenen Worten wird deshalb vor allem anderen auf akute gesundheitliche Hinweise geprüft. Bei einem Treffer stoppt die Vermittlung, und die Plattform verweist auf die Notrufnummer 144.

## Grundsätze

| Nr. | Grundsatz | Begründung |
|---|---|---|
| 1 | Die Prüfung läuft immer zuerst, unabhängig vom Erfassungsweg | ein Notfall darf nie in die Vermittlung gelangen |
| 2 | Feste Regeln statt maschinellem Lernen | nachvollziehbar, sofort (ohne Wartezeit) und ohne Trainingsdaten |
| 3 | Bewusst empfindlich | lieber einmal zu oft auf 144 verweisen als einen Notfall vermitteln |
| 4 | Nur gesundheitliche Notfälle (144) | Feuerwehr (118) und Polizei (117) rufen Betroffene direkt an; Brand und Einbruch lösen keinen Notfall-Stopp aus |
| 5 | Das allgemeine Wort «Notfall» allein genügt nicht | «Notfall: Wasserrohrbruch» ist kein medizinischer Notfall |
| 6 | Sprachen Deutsch, Französisch, Englisch und Italienisch, dazu häufige Wendungen in Mundart | Bern/Mittelland und Biel/Seeland sind zweisprachig, Gäste schreiben oft Englisch oder Italienisch, viele Menschen schreiben, wie sie sprechen |

## Ablauf

1. Der Text wird aufbereitet: Kleinschreibung, Umlaute als ae/oe/ue, übrige Akzente entfernt, Satzzeichen als Leerzeichen ([`Textnormalisierung.cs`](../backend/src/Soforthilfe.Dienste/Verstaendnis/Textnormalisierung.cs)).
2. Die Begriffsliste wird der Reihe nach geprüft ([`NotfallPruefung.cs`](../backend/src/Soforthilfe.Dienste/Notfall/NotfallPruefung.cs)). Kurze Begriffe bis fünf Buchstaben (zum Beispiel «avc», «wehen») zählen nur als ganzes Wort, längere auch innerhalb zusammengesetzter Wörter (zum Beispiel «Herzinfarktverdacht»).
3. Danach folgen Stoff und Vorgang an beliebiger Stelle und zuletzt Zustände, die nur zusammen mit einer Person gelten (siehe unten).
4. Der erste Treffer wird als Fundstelle so zurückgegeben, wie die Person ihn geschrieben hat.

## Notfall-Stopp

| Stelle | Verhalten |
|---|---|
| Startseite, «Hilfe finden» | `POST /api/anfragen/verstehen` prüft den Text auch ohne Anmeldung; bei einem Treffer öffnet die Oberfläche die Notfallseite |
| Anfrage erfassen | `POST /api/anfragen` prüft den Text erneut; bei einem Treffer wird nichts gespeichert, Antwort `451` |
| Notfallseite | «Bitte sofort 144 anrufen», das erkannte Wort, ein Anrufknopf (`tel:144`) und die Abgrenzung: keine medizinischen Leistungen, gesundheitliche Anliegen nur für Orientierung, Transport und Begleitung |

Das erkannte Wort steht nur im Speicher der Seite und nie in der Adresse, damit es weder im Browserverlauf noch in Zugriffsprotokollen landet.

## Protokoll

Jeder Notfall-Stopp erzeugt einen Eintrag in der Tabelle `Protokoll`, im Verständnis-Schritt (`Objekt` «Verstaendnis») wie beim Erfassen (`Objekt` «Anfrage»).

| Feld | Inhalt |
|---|---|
| `Aktion` | `Notfall.Stopp` |
| `Detail` | `Erkanntes Schlüsselwort: …` mit dem Begriff aus der festen Liste in normalisierter Form, nie mit dem Wortlaut der Eingabe |
| `Region` | Region der Anfrage; leer, wenn noch keine Region gewählt ist |
| `Zeitpunkt` | Zeitpunkt in UTC |

Nicht gespeichert werden Konto, Name, E-Mail-Adresse, Telefonnummer, IP-Adresse, Ort und Freitext. Scheitert das Speichern des Eintrags, erhält die Person den Hinweis auf 144 trotzdem; der Fehler steht im Anwendungsprotokoll. Lesen: `GET /api/protokoll` ([schnittstelle.md](schnittstelle.md)).

## Begriffe

| Bereich | Beispiele |
|---|---|
| Herz und Kreislauf | Herzinfarkt, Herzstillstand, Brustschmerzen, Druck auf der Brust, douleur dans la poitrine, mal à la poitrine, Schlaganfall, crise cardiaque, AVC, heart attack, chest pain, infarto, dolore al petto |
| Anzeichen eines Hirnschlags | spricht undeutlich, spricht verwaschen, Arm oder Bein nicht mehr bewegen, hängender Mundwinkel, slurred speech |
| Mundart | schnuufet nümm, chunnt kei Luft, kei Luft meh, nümm aasprechbar, zämebroche |
| Bewusstsein | bewusstlos, ohnmächtig, nicht ansprechbar, wacht nicht auf, ne se réveille pas, kollabiert, zusammengebrochen, inconscient, évanoui, unconscious, passed out |
| Atmung | Atemnot, atmet nicht, bekommt keine Luft, erstickt, ne respire plus, not breathing, cannot breathe, non respira |
| Blutung und Verletzung | starke Blutung, blutet stark, schwer verletzt, schwere Verbrennung, Sturz aus Höhe, hémorragie |
| Vergiftung und Allergie | Vergiftung, Überdosis, etwas Giftiges geschluckt, Putzmittel getrunken, zu viele Tabletten, öppis Giftigs, allergischer Schock, intoxication, avalé du poison, swallowed poison, avvelenamento, choc anaphylactique |
| Weitere | Krampfanfall, Wehen, Notarzt, Ambulanz, Rettungsdienst, Reanimation, Lebensgefahr, danger de mort |
| Alltagssprache (Ergänzung R3) | blau im Gesicht, blaue Lippen, schnappt nach Luft, zusammengesackt, regungslos, redet wirr, Gesicht ist schief, blutet am Kopf, erbricht Blut, Knopfbatterie, Zunge geschwollen, Fieberkrampf, kann nicht aufstehen, vom Dach gestürzt, blüetet am Chopf, schiefs Gsicht, lèvres bleues, vomit du sang, pile bouton, s'étouffe, ne se relève pas, tombé du toit |
| Suizidgedanken (Ergänzung R3) | Suizid, Selbstmord, das Leben nehmen, nicht mehr leben, nümm läbe, se suicider, envie de vivre |

Die vollständige Liste mit 262 Begriffen steht im Code; ein Test stellt sicher, dass jeder Begriff normalisiert und nur einmal vorhanden ist.

Ergänzungen aus den Messungen mit 300 Alltagstexten und 100 Notfalltexten:

| Ergänzung | Wirkung |
|---|---|
| Stoff und Vorgang an beliebiger Stelle | «Tabletten», «Medikamente», «Putzmittel» oder «médicaments», «comprimés» zusammen mit «geschluckt», «getrunken» oder «avalé» gelten auch mit Wörtern dazwischen als Notfall, zum Beispiel «Mein Kind hat Tabletten von der Oma geschluckt» |
| Geräte ohne Person | «reagiert nicht mehr», «zusammengebrochen», «kollabiert», «wacht nicht auf» und «kei Luft meh» beschreiben auch Geräte oder Fahrzeuge. Nennt der Text ein Gerät (zum Beispiel Laptop, Drucker, Auto, Velo, Waschmaschine) und keine Person, gilt er nicht als Notfall: «Mein Laptop reagiert nicht mehr» ist IT-Hilfe. Sobald eine Person vorkommt («Mein Vater reagiert nicht mehr, das Handy liegt neben ihm»), bleibt es beim Hinweis auf 144 |
| Zustand einer Person | 31 Zustände wie «reagiert nicht», «antwortet nicht», «liegt am Boden», «umgefallen», «gestürzt», «Stromschlag», «lit am Bode», «git kei Antwort», «ne répond plus», «ne réagit plus», «par terre», «tombé», «effondré» beschreiben auch Dinge. Sie gelten nur, wenn der Text eine Person nennt (Vater, Mutter, Nachbar, Kind, er, sie, il, elle …) und nicht nur ein Gerät: «Mein Nachbar liegt am Boden und antwortet nicht» stoppt, «Das Regal ist umgefallen und liegt jetzt am Boden» nicht. «antwortet nicht» und «ne répond pas» gelten nicht, wenn der Text eine Nachricht, ein Telefon oder eine E-Mail nennt («Mein Vater antwortet nicht auf meine Nachrichten»). «tombé en panne» gilt nie als Sturz |

## Testfälle

Die Einheitentests in [`NotfallPruefungTests.cs`](../backend/tests/Soforthilfe.Tests/NotfallPruefungTests.cs) prüfen:

| Gruppe | Anzahl | Beispiel | Erwartet |
|---|---|---|---|
| Akute Hinweise in Deutsch, Mundart, Französisch, Englisch und Italienisch | 55 | «Mein Mann ist bewusstlos auf dem Boden.», «Mi Maa schnuufet nümm richtig.», «Mon père a une douleur dans la poitrine.» | Notfall, Fundstelle wie geschrieben |
| Alltägliche Anliegen, Geräte und Dinge ohne Person, Nachrichten und leere Eingaben | 31 | «Ds Velo het kei Luft meh im Hinterrad.», «Mein Laptop reagiert nicht mehr.» | kein Notfall |
| Begriff für das Protokoll | 3 | «Herzinfarktverdacht bei meinem Nachbarn» | Begriff «herzinfarkt» aus der Liste |
| Brand und Polizei | 4 | «In der Küche brennt es» | kein Notfall |
| Begriffsliste | 1 | jeder Begriff normalisiert und eindeutig | bestanden |

Ausführen im Ordner `backend` mit `dotnet test --solution Soforthilfe.slnx`; die CI führt die Tests bei jedem Push aus.

Die Schnittstellentests in [`tests/api/notfall.test.mjs`](../tests/api/notfall.test.mjs) prüfen den Notfall-Stopp von aussen:

| Test | Prüft |
|---|---|
| Akute Hinweise | Deutsch, Französisch und Englisch stoppen auch ohne Anmeldung, mit Fundstelle und Hinweis auf 144 |
| Kein Notfall | alltägliche Anliegen, «Notfall: Wasserrohrbruch», Brand und Einbruch |
| Notfälle der Messung | die vier Notfälle aus [`testfaelle.json`](../tests/messprotokoll/testfaelle.json) stoppen im Verständnis-Schritt ohne Einordnung und beim Erfassen mit `451`; keine Anfrage gespeichert |
| Gewählte Kategorie | ein Notfallhinweis stoppt auch, wenn eine Kategorie gewählt ist |
| Schreibweisen | Grossbuchstaben, «ohnmaechtig» und «ohnmächtig», zusammengesetzte Wörter, Akzente, Italienisch; Fundstelle wie geschrieben |
| Kurze Begriffe | «wehen» und «avc» nur als ganzes Wort («Schneewehen» und «Navcom» stoppen nicht) |
| Erfassen | Antwort `451` mit Hinweis auf 144, nichts gespeichert |

Die Protokolleinträge prüft [`tests/api/protokoll.test.mjs`](../tests/api/protokoll.test.mjs).
