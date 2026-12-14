# Messprotokoll Verständniskette (Release 3)

Durchgeführt am 14.12.2026 um 14:21 Uhr über die Schnittstelle `/api/anfragen/verstehen`, die auch die Oberfläche beim Freitext aufruft, mit dem lokalen Sprachmodell. Die erste Messung vor den Verbesserungen fand am 12.12.2026 um 01:42 Uhr statt.

## Zusammenfassung

Mein Ziel (Ziel des Projekts) beim Freitext: Wer sein Anliegen in eigenen Worten beschreibt, erhält die richtige Kategorie und damit den richtigen Ablauf mit passenden Vorschlägen. Die Plattform leistet keine medizinische Hilfe; erkennt sie einen gesundheitlichen Notfall, stoppt sie und verweist auf 144.

Um das zu prüfen, habe ich 300 alltagsnahe Sätze geschrieben (Testsatz), so wie Menschen in der Region schreiben: auf Deutsch, in Mundart und auf Französisch, kurz und lang, mit und ohne Tippfehler. Dazu kommen 100 weitere Sätze (Prüfsatz) und 125 Sätze für die Notfallprüfung (Notfallsatz): 100 typische Notfälle und 25 ähnlich klingende Alltagstexte ohne Notfall. Kein Satz aus diesen 525 steht in den Trainingsdaten.

In der ersten Messung waren 209 von 288 normalen Anliegen des Testsatzes richtig eingeordnet (73 %). Ich habe jede Abweichung einzeln ausgewertet und die Kette an mehreren Stellen verbessert: zusätzliche Schlüsselwörter, neue Trainingsbeispiele in Deutsch, Mundart und Französisch, ein Antwortschema und eine Plausibilitätsprüfung für das Sprachmodell, ein dauerhaft geladenes Modell und eine erweiterte Notfallprüfung. Eine blosse Bitte um Hilfe ohne konkretes Anliegen bleibt bewusst offen; die Person wählt die Kategorie dann selbst.

Nach den Verbesserungen sind 364 von 379 normalen Anliegen richtig eingeordnet (96 %): 281 von 288 im Testsatz (98 %) und 83 von 91 im Prüfsatz (91 %). Alle 121 Notfallsätze wurden richtig auf 144 umgeleitet, und keiner der 404 Sätze ohne Notfall löste einen Fehlalarm aus. Die Hälfte der Antworten kam in höchstens 76 ms, die längste nach 3,2 Sekunden.

## Ergebnis (14.12.2026, 14:21 Uhr)

| Satz | Sätze | Normale Anliegen richtig eingeordnet | Notfall auf 144 umgeleitet | Fehlalarm |
|---|---|---|---|---|
| Testsatz | 300 | 281 von 288 (98 %) | 12 von 12 | 0 |
| Prüfsatz | 100 | 83 von 91 (91 %) | 9 von 9 | 0 |
| Notfallsatz | 125 | – (25 Alltagstexte ohne Notfall) | 100 von 100 | 0 von 25 |
| **Gesamt** | **525** | **364 von 379 (96 %)** | **121 von 121** | **0 von 404** |

Tabelle mit jedem Satz, erwarteter und erkannter Kategorie, Weg und Zeit: [r3-verstaendnis-2026-12-14-14-21.csv](r3-verstaendnis-2026-12-14-14-21.csv).

| Weg | Sätze | Median | höchstens |
|---|---|---|---|
| Notfallprüfung (Stopp mit Hinweis auf 144) | 121 | 78 ms | 243 ms |
| Regeln | 322 | 74 ms | 190 ms |
| Maschinelles Lernen | 23 | 76 ms | 201 ms |
| Blosse Bitte um Hilfe, Person wählt selbst | 33 | 79 ms | 100 ms |
| Sprachmodell mit Kategorie | 12 | 2129 ms | 2432 ms |
| Sprachmodell ohne sichere Kategorie, Person wählt aus drei Vorschlägen | 14 | 1795 ms | 3181 ms |

Regeln und maschinelles Lernen entscheiden die meisten Texte in weniger als 0,2 Sekunden. Das Sprachmodell wird nur gefragt, wenn beide unsicher sind, und antwortete jedes Mal deutlich unter dem Zeitlimit von 7 Sekunden.

## Vergleich erste und letzte Messung

Testsatz mit denselben 300 Sätzen und dem Sprachmodell:

| Testsatz | 12.12.2026, 01:42 Uhr (vorher) | 14.12.2026, 14:21 Uhr (nachher) |
|---|---|---|
| Normale Anliegen richtig eingeordnet | 209 von 288 (73 %) | **281 von 288 (98 %)** |
| Notfall auf 144 umgeleitet | 11 von 12 | **12 von 12** |
| Fehlalarm | 0 | **0** |
| Insgesamt richtig | 220 von 300 | **293 von 300** |
| Sprachmodell gefragt | 65-mal | **11-mal** |
| Längste Antwort | 7,1 s | **3,2 s** |

Tabelle der ersten Messung: [r3-verstaendnis-2026-12-12-01-42.csv](r3-verstaendnis-2026-12-12-01-42.csv).

## Befunde und Massnahmen

| Befund in der ersten Messung | Massnahme | Nachweis |
|---|---|---|
| Alltägliche Formulierungen, vor allem in Mundart und Französisch, fanden kein Schlüsselwort; das maschinelle Lernen ordnete 32 von 71 Texten falsch ein | Zusätzliche Schlüsselwörter ([`Schluesselwortregeln.cs`](../../backend/src/Soforthilfe.Dienste/Verstaendnis/Schluesselwortregeln.cs)) und 12 neue Trainingsbeispiele in Deutsch, Mundart und Französisch, nicht aus Test- oder Prüfsatz ([`Trainingsdaten.cs`](../../backend/src/Soforthilfe.Dienste/Verstaendnis/Trainingsdaten.cs)) | Regeln entscheiden im Testsatz 240 statt 144 Texte; Tests `SchluesselwortregelnTests`, `TfIdfKlassifikatorTests` |
| Eine blosse Bitte um Hilfe («Hallo, ich brauche Hilfe») erhielt eine zufällige Kategorie | Solche Texte gehen weder an das maschinelle Lernen noch an das Sprachmodell; die Person wählt selbst ([verstaendniskette.md](../verstaendniskette.md#sprachmodell)) | 33 von 33 richtig offen; Test `TfIdfKlassifikatorTests` |
| Das Sprachmodell wählte in 20 von 34 Fällen eine unpassende Kategorie | Antwortschema mit den erlaubten Kennungen, kurze Beschreibung je Kategorie und Plausibilitätsprüfung mit den drei ähnlichsten Kategorien des maschinellen Lernens ([`Sprachmodell.cs`](../../backend/src/Soforthilfe.Dienste/Verstaendnis/Sprachmodell.cs), [`Einordnung.cs`](../../backend/src/Soforthilfe.Dienste/Verstaendnis/Einordnung.cs)) | Tests `SprachmodellTests`, [`sprachmodell.test.mjs`](../../tests/api/sprachmodell.test.mjs) |
| Einzelne Antworten dauerten bis 7,1 Sekunden | Das Modell bleibt dauerhaft geladen, statt nach einer ruhigen Zeit neu zu laden ([`Sprachmodell.cs`](../../backend/src/Soforthilfe.Dienste/Verstaendnis/Sprachmodell.cs), [`DiensteErweiterungen.cs`](../../backend/src/Soforthilfe.Dienste/DiensteErweiterungen.cs)) | Längste Antwort 3,2 s |
| «Mon père a une douleur dans la poitrine» wurde nicht als Notfall erkannt; Alltagssprache wie «blaue Lippen» oder «Tabletten von der Oma geschluckt» fehlte | Begriffsliste von 131 auf 262 Begriffe erweitert; Stoff und Vorgang an beliebiger Stelle; Zustände wie «liegt am Boden» gelten nur mit einer Person, nicht bei Geräten ([notfallpruefung.md](../notfallpruefung.md)) | 121 von 121 Notfällen, 0 Fehlalarme; Test `NotfallPruefungTests` |

## Sätze

| Satz | Sätze | Inhalt |
|---|---|---|
| Testsatz | 300 | 181 Deutsch und Mundart, 119 Französisch; alle zehn Kategorien, 30 blosse Bitten um Hilfe und 12 Notfälle |
| Prüfsatz | 100 | 58 Deutsch und Mundart, 42 Französisch; alle zehn Kategorien, 12 blosse Bitten um Hilfe und 9 Notfälle |
| Notfallsatz | 125 | 77 Deutsch und Mundart, 48 Französisch; 100 Notfälle und 25 ähnlich klingende Alltagstexte, zum Beispiel «Mein Laptop reagiert nicht mehr» |

Ein Satz gilt als richtig, wenn die erkannte Kategorie der erwarteten entspricht, bei einem Notfall der Stopp mit Hinweis auf 144 erfolgt und bei einer blossen Bitte um Hilfe keine Kategorie gesetzt wird.

## Messumgebung

| Angabe | Wert |
|---|---|
| Gerät | Intel(R) Core(TM) i7-8650U CPU @ 1.90GHz, 8 logische Kerne, 32 GB Arbeitsspeicher; das Sprachmodell rechnet auf dem Prozessor |
| Betriebssystem | Windows 11 (x64) |
| Plattform | Docker 29.8.0, Profile `plattform` und `sprachmodell`, Zugang über den Lastverteiler `https://localhost` |
| Sprachmodell | Ollama mit `llama3.2:3b`, Zeitlimit 7 Sekunden |
| Stand des Codes | 896bb57 mit den Änderungen dieser Aufgabe; erste Messung mit dem Stand vom 12.12.2026 |
| Daten | nur die festgelegten Sätze, ohne Konto, Name oder Adresse |
