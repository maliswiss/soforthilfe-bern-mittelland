# Testprotokoll Release 3

Release 3 (30.11. bis 18.12.2026): Auswahl und Zusage in der Vorschlagsliste, «Suche erweitern», «Dringend: alle gleichzeitig», Eskalation und Hinweise in Echtzeit, Chat je Anfrage, Abschluss mit Auftragswert, Vermittlungsgebühr und Bewertung, Arbeitsplatz der Koordination und Auswertung, Verwaltung von Regionen, Sprachen, Konten und Rollen, Datenschutz mit Auskunft, Löschung und Aufbewahrungsfristen, Redundanz mit zwei API-Instanzen, Sicherung mit verschlüsselter Kopie auf einen USB-Stick, Überwachung und Alarmierung, E-Mail-Benachrichtigung sowie die Sicherheitsprüfung nach den OWASP Top 10. Alle automatischen Tests laufen bei jedem Push in der CI ([GitHub Actions](https://github.com/maliswiss/soforthilfe-bern-mittelland/actions/workflows/ci.yml)); jeder Job zeigt am Ende eine Testübersicht. Messungen und Prüfungen von aussen liefen auf meinem Rechner gegen die laufende Plattform.

## Testumgebung

| Bereich | CI (GitHub Actions) | Lokal |
|---|---|---|
| Betriebssystem | Ubuntu (`ubuntu-latest`) | Windows mit Docker Desktop (Docker 29.8.0) |
| Schnittstelle | .NET SDK 10, ASP.NET Core 10 im Release-Build, Umgebung `Production`, zwei Instanzen, mit Testdaten | zwei Instanzen hinter dem Lastverteiler, mit Testdaten |
| Datenbank | PostgreSQL 16 mit PostGIS 3.4 als Service-Container, Schema aus den Migrationen | gleiches Image über Docker Compose |
| Sprachmodell | Attrappe mit festen Antworten ([`tests/attrappe`](../tests/attrappe)) | Ollama mit `llama3.2:3b` nur auf dem Prozessor (Intel Core i7-8650U, 32 GB) |
| Mailserver | Attrappe ([`tests/attrappe/mailserver.mjs`](../tests/attrappe/mailserver.mjs)) | Mailpit im Profil `plattform` |
| Oberfläche | Node.js 22, Vite-Vorschau des Builds mit den Sicherheitsköpfen des Betriebs | nginx hinter Traefik |
| Browser | Chromium über Playwright 1.65.0, Desktop und Mobiltelefon (Pixel 7) | Chrome |
| Containerplattform | Docker Compose mit den Profilen `plattform` und `ueberwachung` | Docker Desktop, Zugang über `https://localhost` |
| Werkzeuge von aussen | – | k6, OWASP ZAP, nmap |
| Testdaten | fiktive Personen auf `beispiel.invalid` ([testdaten.md](testdaten.md)), Passwort und Schlüssel je Lauf zufällig erzeugt | lokale `.env` |

## Testumfang

| Testart | Ort | Anzahl | Prüft |
|---|---|---|---|
| Geheimnisprüfung | Gitleaks über die gesamte Historie | 1 Lauf | keine Zugangsdaten in irgendeinem Commit |
| Hygieneprüfung | [`tests/hygiene`](../tests/hygiene) | 11 Tests | keine Geheimnisse, Build-Ausgaben, Office-Dateien oder vollständigen Prüfberichte im Repository |
| Testübersicht der CI | [`tests/ci`](../tests/ci) | 10 Tests | Auswertung der Testausgaben |
| Testfälle der Messung | [`tests/messprotokoll`](../tests/messprotokoll) | 17 Tests | Testfälle passen zu Stammdaten und Ortschaftenverzeichnis; erwartete Reihenfolge mit Bewertungen und Einsatzerfahrung aus Gewichten und Formel |
| Attrappe des Sprachmodells | [`tests/attrappe`](../tests/attrappe) | 5 Tests | feste Antworten, Fehlerfälle und Zählung der Aufrufe |
| Einheitentests | [`backend/tests/Soforthilfe.Tests`](../backend/tests/Soforthilfe.Tests) | 595 Tests | Release 2 sowie Vermittlung, Status, Eskalation, Suche erweitern, Abschluss, Chat, Sperre, Löschung, Aufbewahrung, Auswertung, Echtzeit, Anmeldeschutz und Texte der E-Mail |
| Zustandsprüfung und Stammdaten | CI-Schritte im Job «Backend bauen und testen» | alle Prüfungen | `/health/live`, `/health/ready`, `/api/info`, Fehlerantwort, Anzahl Zeilen je Tabelle |
| Rauchtest der Schnittstelle | [`tests/rauchtest/schnittstelle.sh`](../tests/rauchtest/schnittstelle.sh) | 99 Prüfungen | jeder Endpunkt mit Status und Inhalt |
| Schnittstellentests | [`tests/api`](../tests/api) | 243 Tests in 40 Dateien | Release 2 sowie Vermittlung, Eskalation, Status, Chat, Bewertung, Koordination, Auswertung, Rollen, Mandantentrennung, Datenschutz, Auskunft, Aufbewahrung, Echtzeit, E-Mail, zwei Instanzen und OWASP A01 bis A10 |
| Gleichzeitiger Start | [`tests/start/zwei-instanzen.sh`](../tests/start/zwei-instanzen.sh) | 1 Lauf | zwei Instanzen starten gleichzeitig auf frischer Datenbank, Migrationen und Testdaten nur einmal |
| Oberflächentests | [`tests/oberflaeche`](../tests/oberflaeche) | 55 Tests in 20 Dateien | Release 2 sowie Vermittlung, Abschluss, Chat, Koordination, Auswertung, Meine Daten, Datenschutz, Standortschutz, Fehlertexte auf Französisch |
| Containerplattform | CI-Job «Containerplattform starten» | 6 Schritte | Start mit einem Befehl, Oberfläche und Schnittstelle über HTTPS, beide Instanzen über den Lastverteiler, Alarmregeln mit `promtool`, ausgefallene Instanz ohne Verkehr, Sicherung mit Wiederherstellungsprobe |
| Tests der Sicherung | [`tests/sicherung/sicherung.test.sh`](../tests/sicherung/sicherung.test.sh) | 41 Fälle | Probe, Rechte, Aufbewahrung, Wiederherstellung, beschädigte Sicherung, Alarm, verschlüsselte Kopie für den USB-Stick |
| Messungen und Prüfungen von aussen | [messprotokolle](messprotokolle/README.md) | 11 Protokolle | Last, Ausfall, Sicherung, USB-Kopie, Gegenprobe der Sicherheitstests, Punkt der Postleitzahl, Verständniskette, Matching mit Bewertungen, Einsatzerfahrung und Sprachmodell, ZAP passiv und aktiv, manueller Sicherheitstest |

## Ergebnisse

| Testart | Ergebnis |
|---|---|
| Geheimnisprüfung | keine Funde |
| Hygieneprüfung | 11 von 11 bestanden |
| Testübersicht der CI | 10 von 10 bestanden |
| Testfälle der Messung | 17 von 17 bestanden |
| Attrappe des Sprachmodells | 5 von 5 bestanden |
| Einheitentests | 595 von 595 bestanden |
| Zustandsprüfung und Stammdaten | alle Prüfungen bestanden |
| Rauchtest der Schnittstelle | 99 von 99 bestanden |
| Schnittstellentests | 243 von 243 bestanden, keiner übersprungen |
| Gleichzeitiger Start | bestanden |
| Oberflächentests | 55 von 55 bestanden |
| Containerplattform | alle Schritte bestanden |
| Tests der Sicherung | 41 von 41 bestanden |

Die Ergebnisse der automatischen Tests stammen aus dem CI-Lauf vom 18.12.2026 mit diesem Testprotokoll (Aufgabe 3.43).

| Messung | Ergebnis | Protokoll |
|---|---|---|
| Lasttest | alle zehn Stufen ohne Fehler; mit zwei Instanzen bei 100 Nutzenden 609 statt 299 Anfragen pro Sekunde | [r3-last-2026-12-14.md](messprotokolle/r3-last-2026-12-14.md) |
| Ausfalltest | über 25 000 Anfragen ohne Fehler, Ausfall und Behebung per Telegram | [r3-ausfall-2026-12-14.md](messprotokolle/r3-ausfall-2026-12-14.md) |
| Sicherung und Wiederherstellung | Wiederherstellung in 19,9 s, alle 17 Tabellen gleich | [r3-sicherung-2026-12-14.md](messprotokolle/r3-sicherung-2026-12-14.md) |
| Verschlüsselte Kopie auf dem USB-Stick | Kopie mit AES-256 verschlüsselt und auf dem Stick geprüft, Wiederherstellung aus der Kopie, zwei Alarme mit Behebung | [r3-sicherung-usb-2026-12-17.md](messprotokolle/r3-sicherung-usb-2026-12-17.md) |
| Verständniskette | 364 von 379 normalen Anliegen richtig (96 %), 121 von 121 Notfällen auf 144, kein Fehlalarm | [r3-verstaendnis-2026-12-14.md](messprotokolle/r3-verstaendnis-2026-12-14.md) |
| Matching mit Bewertungen und Einsatzerfahrung | 6 von 6 Schritten wie erwartet: gute Bewertungen und Erfahrung bringen nach vorn, schlechte Bewertungen kosten den Rang, die Nähe bleibt das stärkste Kriterium | [r3-matching-2026-12-18-19-36.md](messprotokolle/r3-matching-2026-12-18-19-36.md) |
| Antwortzeit über das Sprachmodell | vom Absenden bis zu den Vorschlägen im Median 2,9 s, höchstens 4,2 s; 17 von 17 Fällen unter 7 s | [r3-matching-2026-12-18-19-36.md](messprotokolle/r3-matching-2026-12-18-19-36.md#teil-b-antwortzeit-über-das-sprachmodell) |
| Punkt der Postleitzahl | kleinere Teile im Median 1,4 km entfernt, mit 1,3 % der Adressen | [r3-plz-2026-12-15.md](messprotokolle/r3-plz-2026-12-15.md) |

Die Messung des Matchings zeigt, dass Distanz, Bewertung und Erfahrung wie vorgesehen zusammenwirken und auch der langsamste Fall über das Sprachmodell mit 4,2 s klar im Zielbereich liegt.

Für den Freitext habe ich 525 Sätze auf Deutsch, in Mundart und auf Französisch geschrieben. Viele Menschen in Bern schreiben in Mundart; darum enthält mein Testsatz auch Mundart-Sätze :)

## Sicherheitsprüfung nach OWASP Top 10 (Ausgabe 2025)

Die Massnahmen je Kategorie und die zugehörigen Tests beschreibt [sicherheit.md](sicherheit.md). Dass die Tests einen Fehler auch finden, zeigt die [Gegenprobe](messprotokolle/r3-owasp-gegenprobe-2026-12-15.md): 38 von 38, mit drei absichtlichen Fehlern 34 von 38, danach wieder 38 von 38.

| Kategorie | Automatische Prüfung | Prüfung von aussen | Ergebnis |
|---|---|---|---|
| A01 Fehlerhafte Zugriffskontrolle | jeder Endpunkt mit und ohne Token, jede Rolle, fremde Daten, Mandantentrennung; in der Gegenprobe erkannt | manueller Test 1 bis 3: fremde Anfrage, ohne Anmeldung, fremde Rolle | bestanden |
| A02 Sicherheitsrelevante Fehlkonfiguration | Köpfe, Fehlerantworten, CORS, Content-Security-Policy, Ports; in der Gegenprobe erkannt | ZAP passiv ohne Befund; nmap: aus dem Netz nur 80 und 443 | bestanden |
| A03 Fehler in der Software-Lieferkette | feste Versionen, Sperrdateien, Images mit Version, Dependabot, Gitleaks | Paketprüfung am 15. und 16.12.2026: keine Schwachstelle; auf GitHub Dependabot alerts, Secret Protection und Push protection aktiv, keine offene Meldung | bestanden |
| A04 Kryptografische Fehler | Hash statt Passwort, Laufzeit und Prüfung des Tokens; in der Gegenprobe erkannt | nmap: alle Verfahren der Verschlüsselung mit Stufe A | bestanden |
| A05 Injektion | SQL und HTML in Eingaben, eigenes SQL nur an geprüften Stellen, kein HTML aus Daten in der Oberfläche | ZAP aktiv nach der Härtung ohne Befund; manueller Test 4: HTML im Chat als Text | bestanden |
| A06 Unsicheres Design | Status, Beträge und Besitz bestimmt die Schnittstelle, Notfall-Stopp mit `451` | – | bestanden |
| A07 Fehler bei der Authentifizierung | Anmeldeschutz, Cookie der Echtzeit, Token nur im Kopf, gelöschtes Konto | manueller Test 5 und 6: Sperre nach Fehlversuchen, nach dem Abmelden keine Daten | bestanden |
| A08 Fehler bei der Integrität von Software und Daten | Signatur des Tokens, Prüfung der Sprachdateien, Sicherung mit Wiederherstellungsprobe; USB-Kopie mit falschem Schlüssel oder verändert wird abgewiesen | USB-Kopie: Prüfsumme auf dem Stick bestätigt, Wiederherstellung aus der Kopie | bestanden |
| A09 Fehler bei Protokollierung und Alarmierung | Sicherheitsereignisse ohne Personendaten, Alarmregeln mit `promtool` | Ausfall-, Sicherungs- und USB-Alarm per Telegram mit Behebung | bestanden |
| A10 Fehlerhafter Umgang mit Ausnahmesituationen | ungültige, zu grosse und falsche Eingaben, Steuerzeichen, zentrale Fehlerbehandlung | ZAP aktiv ohne Serverfehler | bestanden |

| Prüfung von aussen | Ergebnis | Protokoll |
|---|---|---|
| ZAP passiv | Hoch 0, Mittel 0, Niedrig 0, Information 3 | [r3-zap-passiv-2026-12-16.md](messprotokolle/r3-zap-passiv-2026-12-16.md) |
| ZAP aktiv nach der Härtung | Hoch 0, Mittel 0, Niedrig 0, Information 4 | [r3-zap-aktiv-2026-12-16.md](messprotokolle/r3-zap-aktiv-2026-12-16.md) |
| Manueller Sicherheitstest | 6 von 6 Angriffen abgewehrt, aus dem Netz nur Ports 80 und 443, Verschlüsselung mit Stufe A | [r3-manueller-sicherheitstest-2026-12-16.md](messprotokolle/r3-manueller-sicherheitstest-2026-12-16.md) |

Vollständige ZAP-Berichte liegen nicht im Repository; die Protokolle enthalten die Befunde als Tabelle.

## E-Mail-Benachrichtigung

Am 17.12.2026 habe ich auf meinem Rechner mit Mailpit einen ganzen Einsatz durchgespielt: Anfrage an die helfende Person, Zusage, unterwegs und erledigt. Zu jedem Schritt kam genau eine E-Mail an die richtige Person, auf Deutsch und Französisch, mit dem Link zur Anfrage und ohne Namen, Adresse oder Telefonnummer.

![Anna Beispiel fragt Bruno Muster an: «angefragt, Antwort ausstehend»](bilder/email-anfrage-gesendet.png)

![E-Mail zur neuen Anfrage an die helfende Person](bilder/mailpit-anfrage.png)

![Bruno Muster hat zugesagt und sieht die Kontaktdaten der anfragenden Person](bilder/email-zusage-helfer.png)

![E-Mail zur Zusage an die anfragende Person](bilder/mailpit-zusage.png)

![Posteingang von Mailpit mit vier E-Mails](bilder/mailpit-posteingang.png)

## Befunde und Massnahmen

| Nr. | Datum | Befund | Massnahme | Stand |
|---|---|---|---|---|
| 1 | 26.11.2026 | Aus Release 2 (Befund 7): Fehlertexte der Schnittstelle erschienen in der französischen Oberfläche auf Deutsch | Die Oberfläche übersetzt die Fehler über ihre Kennung in die gewählte Sprache; Oberflächentest «Fehlermeldungen der Schnittstelle erscheinen in der französischen Oberfläche auf Französisch» | erledigt |
| 2 | 12.12.2026 | Verständniskette, erste Messung: 209 von 288 normalen Anliegen des Testsatzes richtig | zusätzliche Schlüsselwörter, neue Trainingsbeispiele, Antwortschema und Plausibilitätsprüfung für das Sprachmodell, erweiterte Notfallprüfung; danach 364 von 379 | erledigt |
| 3 | 14.12.2026 | Lasttest über die übliche Nutzung hinaus: mit zwei Instanzen zu viele Datenbankverbindungen | Datenbankverbindungen je Instanz auf 40 begrenzt (`POSTGRES_POOL_GROESSE`); danach alle Stufen ohne Fehler | erledigt |
| 4 | 14.12.2026 | Ausfalltest: Im Moment des Ausfalls wartete eine Anfrage 30,3 s | Verbindungsaufbau des Lastverteilers auf 2 s begrenzt (`dialTimeout`); danach höchstens 4,4 s | erledigt |
| 5 | 15.12.2026 | Paketprüfung: `Microsoft.Bcl.Cryptography` 10.0.2 mit bekannter Schwachstelle; am 16.12.2026 `vite` 8.3.6 im Entwicklungsserver | Version 10.0.16 festgelegt; `vite` 8.4.4 übernommen | erledigt |
| 6 | 16.12.2026 | ZAP aktiv: HTML-Code aus den Feldern einer Anfrage kam in einer JSON-Antwort zurück (niedriges Risiko, nicht ausnutzbar) | Freitext, Adresse und Zeitfenster nehmen keinen HTML-Code an, die Schnittstelle antwortet mit `400`; Nachprüfung ohne Befund | erledigt |
| 7 | 16.12.2026 | Ein Nullzeichen in der Anmeldung ergab `500` statt `400` | Texte mit Steuerzeichen ergeben `400` mit dem Feld | erledigt |
| 8 | 17.12.2026 | In der CI waren zwei Fälle der Wiederherstellung aus der USB-Kopie rot: Der Test läuft als root, das Skript im Container als postgres; der Testordner für den Stick war nur für root lesbar | Testordner mit `chmod 755` lesbar gemacht wie ein eingesteckter Stick; Skript unverändert, Wiederherstellung auf meinem Rechner bestätigt | erledigt |
| 9 | 18.12.2026 | Ein Schnittstellentest erhielt in der CI einmal `500`: Während die Vorschläge berechnet wurden, löschte ein gleichzeitiger Test sein Helferprofil | Der MatchingDienst verwirft in diesem Fall die Änderungen und berechnet die Vorschläge einmal neu, ohne das gelöschte Profil; danach alle Tests grün | erledigt |

## Ausführen

| Test | Befehl |
|---|---|
| Hygieneprüfung | `node --test "tests/hygiene/*.test.mjs"` |
| Testübersicht, Messung, Attrappe | `node --test "tests/ci/*.test.mjs"`, `node --test "tests/messprotokoll/*.test.mjs"`, `node --test "tests/attrappe/*.test.mjs"` |
| Einheitentests | im Ordner `backend`: `dotnet test --solution Soforthilfe.slnx` |
| Rauchtest | `API_URL=http://localhost:5000 bash tests/rauchtest/schnittstelle.sh` |
| Schnittstellentests | `node --test "tests/api/*.test.mjs"` mit `API_URL` und `TESTDATEN_PASSWORT`, für alle Fälle zusätzlich `SPRACHMODELL_ATTRAPPE` und `MAILSERVER_URL` mit laufenden Attrappen |
| Oberflächentests | in `tests/oberflaeche`: `npm ci`, `npx playwright install chromium`, `npx playwright test` mit `OBERFLAECHE_URL` und `TESTDATEN_PASSWORT` |
| Tests der Sicherung | `docker compose --profile plattform run --rm --no-deps -v "$PWD/tests/sicherung:/tests:ro" --entrypoint bash sicherung /tests/sicherung.test.sh` |
| Messung Matching mit Bewertungen und Sprachmodell | `node tests/messprotokoll/messen-r3.mjs` mit `API_URL` und `TESTDATEN_PASSWORT`, Plattform mit Sprachmodell ([messung-matching.md](messung-matching.md#messung-in-release-3-bewertungen-einsatzerfahrung-und-sprachmodell)) |
| Last- und Ausfalltest | [`tests/last/lasttest.ps1`](../tests/last/lasttest.ps1), [`tests/last/ausfalltest.ps1`](../tests/last/ausfalltest.ps1) |
| Gegenprobe und ZAP | [`tests/sicherheit/gegenprobe.ps1`](../tests/sicherheit/gegenprobe.ps1), [`tests/sicherheit/zap.ps1`](../tests/sicherheit/zap.ps1) |
