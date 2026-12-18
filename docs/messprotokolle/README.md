# Messprotokolle

Protokolle der Messungen. Das Matching wurde gemessen mit [`messen.mjs`](../../tests/messprotokoll/messen.mjs). Ziel, Testfälle, Kriterien und die Auswertung der Ergebnisse beschreibt [messung-matching.md](../messung-matching.md).

| Messung | Datum | Protokoll | Tabellen | Ergebnis |
|---|---|---|---|---|
| 1 | 24.11.2026, 19:56 | [Protokoll](r2-matching-2026-11-24-19-56.md) | [Fälle](r2-matching-2026-11-24-19-56.csv) | 20 von 20 geeignet, 4 von 4 Notfälle gestoppt |
| 2, vor den Korrekturen | 25.11.2026, 08:00 | [Protokoll](r2-matching-2026-11-25-08-00.md) | [Fälle](r2-matching-2026-11-25-08-00.csv), [Zusatzfälle](r2-matching-2026-11-25-08-00-zusatz.csv) | 20 von 20 geeignet, 4 von 4 Notfälle gestoppt; Zusatzfälle mit 4 Fehlern |
| 3, nach den Korrekturen | 25.11.2026, 08:27 | [Protokoll](r2-matching-2026-11-25-08-27.md) | [Fälle](r2-matching-2026-11-25-08-27.csv), [Zusatzfälle](r2-matching-2026-11-25-08-27-zusatz.csv) | 20 von 20 geeignet, 4 von 4 Notfälle gestoppt; Zusatzfälle ohne Fehler |

Für die Abnahme von Release 2 gilt Messung 3.

## Matching mit Bewertungen, Einsatzerfahrung und Sprachmodell (Release 3)

Protokoll der Messung, erzeugt mit [`messen-r3.mjs`](../../tests/messprotokoll/messen-r3.mjs): wie Bewertungen und Einsatzerfahrung die Reihenfolge der Vorschläge verändern, und die Antwortzeit vom Absenden bis zu den Vorschlägen für Texte über das Sprachmodell ([Beschreibung](../messung-matching.md#messung-in-release-3-bewertungen-einsatzerfahrung-und-sprachmodell)).

| Datum | Protokoll | Tabelle | Ergebnis |
|---|---|---|---|
| 18.12.2026, 19:36 | [Protokoll](r3-matching-2026-12-18-19-36.md) | [Schritte und Fälle](r3-matching-2026-12-18-19-36.csv) | 6 von 6 Schritten wie erwartet; 17 von 17 Fällen unter 7 s, Median 2,9 s, höchstens 4,2 s |

## Lasttest (Release 3)

Protokoll des Lasttests mit k6, erzeugt mit [`lasttest.ps1`](../../tests/last/lasttest.ps1); Szenario, Zielwerte und Befunde beschreibt das Protokoll selbst.

| Messung | Datum | Protokoll | Tabelle | Ergebnis |
|---|---|---|---|---|
| 1, vor der Korrektur | 14.12.2026, 14:51 | [Protokoll](r3-last-2026-12-14.md) | [Stufen](r3-last-2026-12-14-14-51.csv) | Nutzung ohne Fehler; Belastungsgrenze mit zwei Instanzen bis 8,18 % Fehler |
| 2, nach der Korrektur | 14.12.2026, 15:24 | [Protokoll](r3-last-2026-12-14.md) | [Stufen](r3-last-2026-12-14-15-24.csv) | alle zehn Stufen ohne Fehler, Zielwerte erfüllt |

Für Release 3 gilt Messung 2.

## Ausfalltest (Release 3)

Protokoll des Ausfalltests, erzeugt mit [`ausfalltest.ps1`](../../tests/last/ausfalltest.ps1): 20 gleichzeitig Nutzende, nach einer Minute fällt `api-2` abrupt aus, nach drei Minuten startet sie wieder.

| Messung | Datum | Protokoll | Verlauf | Ergebnis |
|---|---|---|---|---|
| 1, vor der Korrektur | 14.12.2026, 20:25 | [Protokoll](r3-ausfall-2026-12-14.md) | [Verlauf](r3-ausfall-2026-12-14-20-25.csv), [Ereignisse](r3-ausfall-2026-12-14-20-25-ereignisse.csv) | 0 Fehler, längste Anfrage 30,3 s |
| 2, nach der Korrektur | 14.12.2026, 20:40 | [Protokoll](r3-ausfall-2026-12-14.md) | [Verlauf](r3-ausfall-2026-12-14-20-39.csv), [Ereignisse](r3-ausfall-2026-12-14-20-39-ereignisse.csv) | 0 Fehler, längste Anfrage 4,4 s |

Für Release 3 gilt Messung 2.

## Sicherung, Wiederherstellung und Alarmierung (Release 3)

Protokoll der Messung, erzeugt mit [`sicherungsmessung.ps1`](../../tests/sicherung/sicherungsmessung.ps1): Sicherung mit Wiederherstellungsprobe, Wiederherstellung bei angehaltener Schnittstelle und Probealarm per Telegram.

| Datum | Protokoll | Tabellen | Ergebnis |
|---|---|---|---|
| 14.12.2026, 23:01 | [Protokoll](r3-sicherung-2026-12-14.md) | [Schritte](r3-sicherung-2026-12-14-23-01.csv), [Zeilen je Tabelle](r3-sicherung-2026-12-14-23-01-tabellen.csv) | Sicherung 5,6 s, Wiederherstellung gesamt 19,9 s, alle 17 Tabellen gleich, Alarm und Behebung per Telegram |

## Gegenprobe der Sicherheitstests (Release 3)

Protokoll der Gegenprobe, erzeugt mit [`gegenprobe.ps1`](../../tests/sicherheit/gegenprobe.ps1): die Tests nach OWASP mit unverändertem Code, mit drei absichtlichen Sicherheitsfehlern und nach dem Zurücknehmen.

| Datum | Protokoll | Tabelle | Ergebnis |
|---|---|---|---|
| 15.12.2026, 21:20 | [Protokoll](r3-owasp-gegenprobe-2026-12-15.md) | [Tests](r3-owasp-gegenprobe-2026-12-15-21-20.csv) | 38 von 38, mit Fehlern 34 von 38, danach wieder 38 von 38 |

## Punkt der Postleitzahl (Release 3)

Protokoll der Messung, erzeugt mit [`plz-genauigkeit.mjs`](../../tests/messprotokoll/plz-genauigkeit.mjs): Abstand zwischen dem verwendeten Punkt einer Postleitzahl und ihren Teilen in anderen Gemeinden.

| Datum | Protokoll | Tabelle | Ergebnis |
|---|---|---|---|
| 15.12.2026, 22:52 | [Protokoll](r3-plz-2026-12-15.md) | [Teile](r3-plz-2026-12-15-22-52.csv) | Bern/Mittelland: 90 von 166 Ortschaften in einer Gemeinde; kleinere Teile im Median 1,4 km entfernt, mit 1,3 % der Adressen |

## Verständniskette (Release 3)

Protokoll der Messung der Verständniskette mit 525 festgelegten Sätzen in Deutsch, Mundart und Französisch über die Schnittstelle `/api/anfragen/verstehen`, mit dem lokalen Sprachmodell.

| Messung | Datum | Protokoll | Tabelle | Ergebnis |
|---|---|---|---|---|
| 1, vor den Verbesserungen | 12.12.2026, 01:42 | [Protokoll](r3-verstaendnis-2026-12-14.md) | [Sätze](r3-verstaendnis-2026-12-12-01-42.csv) | Testsatz: 209 von 288 normalen Anliegen richtig, 11 von 12 Notfällen auf 144 |
| 2, nach den Verbesserungen | 14.12.2026, 14:21 | [Protokoll](r3-verstaendnis-2026-12-14.md) | [Sätze](r3-verstaendnis-2026-12-14-14-21.csv) | 364 von 379 normalen Anliegen richtig, 121 von 121 Notfällen auf 144, kein Fehlalarm |

Für Release 3 gilt Messung 2.

## Sicherheitsprüfung mit ZAP (Release 3)

Protokolle der passiven und der aktiven Prüfung, erzeugt mit [`zap.ps1`](../../tests/sicherheit/zap.ps1): ZAP beobachtet den Verkehr mit der laufenden Plattform und greift sie bei der aktiven Prüfung an, jeweils mit einem angemeldeten Prüfkonto.

| Prüfung | Datum | Protokoll | Tabelle | Ergebnis |
|---|---|---|---|---|
| Passiv | 16.12.2026, 04:11 | [Protokoll](r3-zap-passiv-2026-12-16.md) | [Hinweise](r3-zap-passiv-2026-12-16-04-11.csv) | Hoch 0, Mittel 0, Niedrig 0, Information 3 |
| Aktiv | 16.12.2026, 04:15 | [Protokoll](r3-zap-aktiv-2026-12-16.md) | [Befunde](r3-zap-aktiv-2026-12-16-04-15.csv) | Hoch 0, Mittel 0, Niedrig 1 (behoben), Information 4 |
| Aktiv, nach der Härtung | 16.12.2026, 23:54 | [Protokoll](r3-zap-aktiv-2026-12-16.md#härtung-und-nachprüfung) | [Befunde](r3-zap-aktiv-2026-12-16-23-54.csv) | Hoch 0, Mittel 0, Niedrig 0, Information 4 |

## Manueller Sicherheitstest (Release 3)

Protokoll der Angriffe von Hand im Browser und der Prüfung von Ports und Verschlüsselung mit nmap.

| Datum | Protokoll | Ergebnis |
|---|---|---|
| 16.12.2026 | [Protokoll](r3-manueller-sicherheitstest-2026-12-16.md) | 6 von 6 Angriffen abgewehrt; aus dem Netz nur Ports 80 und 443; alle Verfahren der Verschlüsselung mit Stufe A |

## Verschlüsselte Kopie auf dem USB-Stick (Release 3)

Protokoll der Prüfung auf meinem Rechner mit [`usb-kopie.ps1`](../../deploy/sicherung/usb-kopie.ps1): Kopie auf den Stick, Alarme bei Fehlern und Wiederherstellung aus der Kopie.

| Datum | Protokoll | Ergebnis |
|---|---|---|
| 17.12.2026, 12:49 bis 13:21 | [Protokoll](r3-sicherung-usb-2026-12-17.md) | Kopie mit AES-256 verschlüsselt und auf dem Stick geprüft; zwei Alarme und ihre Behebung per Telegram; Wiederherstellung aus der Kopie mit 17 Tabellen |

## Aufbau

| Datei | Inhalt |
|---|---|
| `r2-matching-<Datum>-<Zeit>.md` | Ergebnis, Antwortzeit je Schritt, Messumgebung, Kriterien K1 bis K6, Testfälle mit Begründungen und Zeiten, Notfälle; ab Messung 2 die Zusatzmessung |
| `r2-matching-<Datum>-<Zeit>.csv` | ein Fall pro Zeile mit Weg, Sicherheit, Kriterien, Rang 1, Distanz und Zeiten je Schritt |
| `r2-matching-<Datum>-<Zeit>-zusatz.csv` | ein Zusatzfall pro Zeile mit erwarteter und erkannter Kategorie, Weg, Bewertung und Zeit |
| `r3-matching-<Datum>-<Zeit>.md` | Ergebnis, Teil A mit Reihenfolge, Teilpunkten und Begründungen je Schritt, Teil B mit Zeiten je Fall und Schritt, Messumgebung |
| `r3-matching-<Datum>-<Zeit>.csv` | Teil A ein Vorschlag pro Zeile mit Teilpunkten und Punktzahl, Teil B ein Fall pro Zeile mit Weg und Zeiten je Schritt |

Die Tabellen sind UTF-8 mit Semikolon als Trennzeichen und lassen sich direkt in einer Tabellenkalkulation öffnen.

## Daten

Die Protokolle enthalten nur fiktive Daten: die Helfenden der Messdaten aus [`testfaelle.json`](../../tests/messprotokoll/testfaelle.json) und [`r3-faelle.json`](../../tests/messprotokoll/r3-faelle.json) mit Adressen unter `beispiel.invalid`, die Testdaten der Plattform und die vor der Messung festgelegten Texte. Sie enthalten keine Zugangsdaten. Bei Notfällen steht nur der erkannte Begriff im Protokoll, nie Konto, Adresse oder Name.
