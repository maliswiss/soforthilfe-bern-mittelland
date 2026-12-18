# Abnahme Release 3

| Angabe | Wert |
|---|---|
| Release | R3, 30.11. bis 18.12.2026 |
| Aufgaben | 3.1 bis 3.45 (Issues #68 bis #112) |
| Abnahme | 18.12.2026 |
| Tag | `r3-abnahme` |
| Testprotokoll | [testprotokoll-r3.md](testprotokoll-r3.md) |
| Messprotokolle | [messprotokolle](messprotokolle/README.md) |

## Abnahmekriterien

| Nr. | Kriterium | Nachweis | Erfüllt |
|---|---|---|---|
| 1 | Alle Aufgaben von Release 3 sind umgesetzt | Kanban, Commits `R3: … (Refs #68)` bis `(Refs #112)` | ja |
| 2 | Alle automatischen Prüfungen laufen in der CI grün | Jobs Geheimnisprüfung, Hygieneprüfung, Frontend, Backend mit Einheiten-, Schnittstellen- und Oberflächentests, Containerplattform mit Tests der Sicherung; Testübersicht je Job | ja |
| 3 | Vermittlung von der Auswahl bis zur Bewertung: Zusage, «Suche erweitern», «Dringend: alle gleichzeitig», Eskalation, Hinweise in Echtzeit, Chat, Abschluss mit Vermittlungsgebühr | Einheiten-, Schnittstellen- und Oberflächentests, [vermittlung.md](vermittlung.md), [chat.md](chat.md) | ja |
| 4 | Arbeitsplatz der Koordination, Auswertung, Verwaltung von Regionen, Sprachen, Konten und Rollen | Schnittstellen- und Oberflächentests, [koordination.md](koordination.md), [auswertung.md](auswertung.md), [mandanten.md](mandanten.md) | ja |
| 5 | Datenschutz: Schutz der Standortdaten, Auskunft, Löschung, Aufbewahrungsfristen, Datenschutzerklärung | Schnittstellen- und Oberflächentests, [datenschutz.md](datenschutz.md) | ja |
| 6 | Redundanz und Skalierbarkeit mit zwei Instanzen der Schnittstelle | Lasttest und Ausfalltest ohne Fehler ([Last](messprotokolle/r3-last-2026-12-14.md), [Ausfall](messprotokolle/r3-ausfall-2026-12-14.md)), [containerplattform.md](containerplattform.md) | ja |
| 7 | Sicherung mit Wiederherstellungsprobe, verschlüsselte Kopie auf einen USB-Stick, Überwachung und Alarmierung per Telegram | Tests der Sicherung, Messprotokolle [Sicherung](messprotokolle/r3-sicherung-2026-12-14.md) und [USB-Kopie](messprotokolle/r3-sicherung-usb-2026-12-17.md), [betrieb.md](betrieb.md) | ja |
| 8 | Sicherheitsprüfung nach den OWASP Top 10 (Ausgabe 2025) | Tests A01 bis A10 mit Gegenprobe, ZAP passiv und aktiv ohne offenen Befund, manueller Sicherheitstest, [sicherheit.md](sicherheit.md), [Testprotokoll](testprotokoll-r3.md#sicherheitsprüfung-nach-owasp-top-10-ausgabe-2025) | ja |
| 9 | Freitext: richtige Kategorie und richtiger Ablauf; Notfälle auf 144 | 364 von 379 normalen Anliegen richtig, 121 von 121 Notfällen, kein Fehlalarm ([Messprotokoll](messprotokolle/r3-verstaendnis-2026-12-14.md)) | ja |
| 10 | Matching mit Bewertungen und Einsatzerfahrung; Antwortzeit über das Sprachmodell | 6 von 6 Schritten in der erwarteten Reihenfolge; 17 von 17 Fällen über das Sprachmodell vom Absenden bis zu den Vorschlägen unter 7 s, höchstens 4,2 s ([Messprotokoll](messprotokolle/r3-matching-2026-12-18-19-36.md), [messung-matching.md](messung-matching.md#messung-in-release-3-bewertungen-einsatzerfahrung-und-sprachmodell)) | ja |
| 11 | E-Mail-Benachrichtigung zusätzlich zu den Hinweisen in Echtzeit (Anforderung A6) | Schnittstellentest mit Attrappe des Mailservers, Prüfung mit Mailpit ([Testprotokoll](testprotokoll-r3.md#e-mail-benachrichtigung)) | ja |
| 12 | Benutzer-, Installations- und Betriebsdokumentation, Pilotbetrieb mit Abnahmeliste | [benutzerhandbuch.md](benutzerhandbuch.md), [installation.md](installation.md), [betrieb.md](betrieb.md), [pilotbetrieb.md](pilotbetrieb.md) | ja |
| 13 | Keine Geheimnisse, Build-Ausgaben, Office-Dateien oder vollständigen Prüfberichte im Repository | Gitleaks über die gesamte Historie, Hygieneprüfung | ja |
| 14 | README und Dokumentation entsprechen dem Code | Durchsicht von Funktionen, Testständen, Schnittstelle, Testdaten und Links | ja |

## Bekannte Punkte

| Punkt | Behandlung |
|---|---|
| Das Sprachmodell läuft nur auf dem Prozessor; die längste Antwort dauerte 3,2 s, der längste Fall vom Absenden bis zu den Vorschlägen 4,2 s | im Zielbereich von 7 s; die übrigen Stufen antworten in Millisekunden ([Verständniskette](messprotokolle/r3-verstaendnis-2026-12-14.md), [Matching](messprotokolle/r3-matching-2026-12-18-19-36.md)) |
| 15 von 379 normalen Anliegen wurden nicht automatisch richtig eingeordnet (96 % richtig) | die Person sieht die erkannte Kategorie vor dem Absenden, bestätigt sie oder wählt selbst |
| Entfernungen rechnet die Plattform mit dem Punkt der Postleitzahl; liegt eine Ortschaft in mehreren Gemeinden, ist der kleinere Teil im Median 1,4 km davon entfernt und umfasst im Median 1,3 % der Adressen | bewusst so: keine genaue Adresse für die Entfernung, zum Schutz der Standortdaten ([Messprotokoll](messprotokolle/r3-plz-2026-12-15.md)) |
| Das Zertifikat von Let's Encrypt braucht eine öffentliche Adresse | im [Pilotbetrieb](pilotbetrieb.md#zertifikat-von-lets-encrypt) beschrieben; lokal verwendet der Lastverteiler ein eigenes Zertifikat |

## Entscheid

Release 3 ist abgenommen. Der abgenommene Stand trägt den Tag `r3-abnahme`.
