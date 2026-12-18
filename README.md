# Soforthilfe Bern/Mittelland

[![CI](https://github.com/maliswiss/soforthilfe-bern-mittelland/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/maliswiss/soforthilfe-bern-mittelland/actions/workflows/ci.yml)
[![Lizenz: MIT](https://img.shields.io/badge/Lizenz-MIT-blue.svg)](LICENSE)

Hyperlokale Vermittlungsplattform für zeitkritische Alltagshilfe in Bern und Mittelland. HF Informatik, gibb Bern.

Hilfesuchende beschreiben ihre Lage in eigenen Worten. Die Plattform erkennt den Bedarf, stoppt bei gesundheitlichen Notfällen mit dem Hinweis «144 anrufen» und schlägt verifizierte Helfende aus der Nähe vor.

**Ziel:** Hilfesuchende erhalten in kurzer Zeit einen passenden, begründeten Vorschlag. Gesundheitliche Notfälle werden nie vermittelt, Standort- und Personendaten bleiben geschützt.

## Inhalt

- [Funktionen](#funktionen)
- [Architektur](#architektur)
- [Verständniskette](#verständniskette)
- [Datenmodell](#datenmodell)
- [Technische Basis](#technische-basis)
- [Schnellstart](#schnellstart)
- [Entwicklung](#entwicklung)
- [Tests und Messergebnisse](#tests-und-messergebnisse)
- [Betrieb](#betrieb)
- [Abgrenzung](#abgrenzung)
- [Drittkomponenten und Lizenz](#drittkomponenten-und-lizenz)
- [Autor](#-autor)

**Handbücher:** [Installationsanleitung](docs/installation.md) · [Benutzerhandbuch](docs/benutzerhandbuch.md) · [Betriebshandbuch](docs/betrieb.md) · [Pilotbetrieb mit Abnahmeliste](docs/pilotbetrieb.md)

## Funktionen

| Funktion | Release | Stand |
|---|---|---|
| Mandantenfähigkeit: Regionen mit strikter Datentrennung | R1 | umgesetzt |
| Anmeldung mit JWT, Rollen und Berechtigungen | R1 | umgesetzt |
| Anfrage per Kategorie, Freitext oder beidem | R1 | umgesetzt |
| Ablehnung von Mehrwertnummern, Trennung kostenlos und kostenpflichtig | R1 | umgesetzt |
| Oberfläche: Startseite mit Kategorie oder Freitext, Registrierung, Anmeldung, Anfrage erfassen, eigene Anfragen | R1 | umgesetzt |
| Containerplattform mit Docker Compose und Traefik | R1 | umgesetzt |
| Notfall-Stopp mit Hinweis «144 anrufen» und Protokolleintrag ohne Personendaten | R2 | umgesetzt |
| Orte über das Ortschaftenverzeichnis von swisstopo, Region aus der Postleitzahl, Standortfreigabe | R2 | umgesetzt ([docs/orte-und-standort.md](docs/orte-und-standort.md)) |
| Helferprofile mit Verifizierung und Preisangaben | R2 | umgesetzt ([docs/helferprofil.md](docs/helferprofil.md), [docs/preise.md](docs/preise.md), [docs/verifizierung.md](docs/verifizierung.md)) |
| Verständniskette: Kategorie, Regeln, TF-IDF-Klassifikator, Sprachmodell, Dringlichkeit | R2 | umgesetzt ([docs/verstaendniskette.md](docs/verstaendniskette.md)) |
| Mehrsprachigkeit Deutsch und Französisch, Sprachimport ohne Deployment | R2 | umgesetzt ([docs/mehrsprachigkeit.md](docs/mehrsprachigkeit.md)) |
| Verwaltung von Regionen, Sprachen, Konten und Rollen durch Plattformbetrieb und Mandantenadministration | R3 | umgesetzt ([docs/mandanten.md](docs/mandanten.md#regionen-verwalten)) |
| Smart-Matching mit nachvollziehbarer Begründung | R2 | umgesetzt ([docs/matching.md](docs/matching.md), [docs/messung-matching.md](docs/messung-matching.md)) |
| Auswahl, Zusage, Eskalation, Status der Anfrage und Echtzeit-Hinweise | R3 | umgesetzt ([docs/vermittlung.md](docs/vermittlung.md)) |
| Chat je Anfrage | R3 | umgesetzt ([docs/chat.md](docs/chat.md)) |
| Abschluss, Vermittlungsgebühr, Bewertung und Auswertung | R3 | umgesetzt ([docs/vermittlung.md](docs/vermittlung.md#abschluss-und-vermittlungsgebühr), [docs/auswertung.md](docs/auswertung.md)) |
| Arbeitsplatz der Koordination: Handlungsbedarf, Beanstandungen klären, Profile sperren | R3 | umgesetzt ([docs/koordination.md](docs/koordination.md)) |
| Datenschutz: Datenschutzerklärung (de, fr), gestaffelte Preisgabe, Auskunft, Löschung, Aufbewahrungsfristen | R3 | umgesetzt ([Datenschutzkonzept](docs/datenschutz.md), [docs/anmeldung-und-rollen.md](docs/anmeldung-und-rollen.md#auskunft-und-löschung)) |
| Redundanz mit zwei API-Instanzen und Zustandsprüfung, tägliche Sicherung mit Wiederherstellungsprobe und verschlüsselter Kopie auf einen USB-Stick, Überwachung mit Prometheus und Alertmanager | R3 | umgesetzt ([docs/betrieb.md](docs/betrieb.md)) |
| Alarmierung per Telegram an den Betrieb | R3 | umgesetzt ([docs/betrieb.md](docs/betrieb.md#alarmierung-per-telegram)) |
| Betriebskennzahlen der Schnittstelle: Anfragen je Weg, Dauer der Einordnung, Notfall-Stopps, Zusagen, Eskalationen | R3 | umgesetzt ([docs/betrieb.md](docs/betrieb.md#kennzahlen-der-schnittstelle)) |
| E-Mail-Benachrichtigung zusätzlich zu den Echtzeit-Hinweisen (Anforderung A6) | R3 | umgesetzt ([docs/betrieb.md](docs/betrieb.md#e-mail-benachrichtigung)) |
| Sicherheitsprüfung nach OWASP Top 10 (Ausgabe 2025) | R3 | umgesetzt ([docs/sicherheit.md](docs/sicherheit.md)) |

Der Stand der einzelnen Aufgaben steht im [Kanban](https://github.com/users/maliswiss/projects/3).

## Architektur

Die Oberfläche ist eine Progressive Web App mit Vue 3 und ruft die Schnittstelle unter `/api` auf. In der Containerplattform nimmt Traefik alle Anfragen über HTTPS entgegen. Das Backend ist eine ASP.NET Core Web API in drei Schichten; jede Schicht ist ein eigenes Projekt und kennt nur die Schicht darunter.

![Architektur: Browser, Lastverteiler, Oberfläche und die drei Schichten des Backends bis zur Datenbank](docs/bilder/architektur.png)

Jede Region ist ein Mandant: Der Datenzugriff liest und schreibt nur Daten der Region der laufenden Anfrage. Details: [docs/mandanten.md](docs/mandanten.md).

Der vollständige Architektur- und Codeplan steht in [docs/architektur.md](docs/architektur.md).

## Verständniskette

Jede Anfrage durchläuft zuerst die Notfallprüfung, danach ordnen bis zu vier Stufen sie einer Kategorie zu. Die erste Stufe mit einem sicheren Ergebnis entscheidet; die Anfrage speichert den Weg, und das Protokoll hält ihn ohne Freitext fest.

![Verständniskette: Notfallprüfung, danach bis zu vier Stufen bis zur Kategorie](docs/bilder/verstaendniskette.png)

Die Dringlichkeit folgt aus Signalwörtern im Text und aus der Kategorie. Details, Schwellen und Messwerte des Kalibrierungssatzes: [docs/verstaendniskette.md](docs/verstaendniskette.md).

## Datenmodell

![Datenmodell: Region, Konto, Helferprofil, Anfrage, Kategorie und Skill mit ihren Beziehungen](docs/bilder/datenmodell.png)

Jede Region ist ein Mandant; Konten, Helferprofile, Verifizierungen und Anfragen gehören zu genau einer Region, nur der Plattformbetrieb arbeitet regionsübergreifend. Die Region Bern/Mittelland, zehn Kategorien und ihre Fähigkeiten kommen als Stammdaten mit den Migrationen; weitere Regionen entstehen im laufenden Betrieb. Kategorien sind entweder kostenlos oder kostenpflichtig. Eine Anfrage hält Postleitzahl und Ort getrennt von der genauen Adresse. Tabellen, Stammdaten und Entscheide: [docs/datenmodell.md](docs/datenmodell.md). Orte und Postleitzahlen kommen aus dem amtlichen Ortschaftenverzeichnis von swisstopo, das beim ersten Start eingelesen wird: [docs/orte-und-standort.md](docs/orte-und-standort.md).

## Technische Basis

| Bereich | Technik |
|---|---|
| Backend | ASP.NET Core 10 (.NET 10), C# |
| Datenbank | PostgreSQL 16 mit PostGIS als Container, Entity Framework Core mit Npgsql |
| Anmeldung | JWT (HS256), Passwort-Hash mit PBKDF2 aus ASP.NET Core Identity |
| Frontend | Vue 3 mit Vue Router, Pinia und vue-i18n, Vite, Tailwind CSS, Progressive Web App mit vite-plugin-pwa |
| Betrieb | Docker Compose mit Profilen, Traefik 3 als Lastverteiler, nginx für die Oberfläche |
| Repository-Schutz | Gitleaks, Hygieneprüfung mit Node.js 22 und node:test |
| Tests | Einheitentests mit xUnit, Schnittstellentests mit node:test, Rauchtest mit curl und jq, Oberflächentests mit Playwright (Chromium, Desktop und Mobiltelefon) |
| CI | GitHub Actions, Dependabot |

## Schnellstart

Die vollständige Anleitung mit Anforderungen an den Rechner, Einstellungen, Prüfung und häufigen Problemen steht in der [Installationsanleitung](docs/installation.md). Kurzfassung für die Entwicklung:

Voraussetzungen: Docker, .NET SDK 10, Node.js 22 (ab 22.12), Git und Gitleaks.

```
git clone https://github.com/maliswiss/soforthilfe-bern-mittelland.git
cd soforthilfe-bern-mittelland
git config core.hooksPath .githooks
cp .env.example .env    # danach die Platzhalter ersetzen, JWT_KEY mit mindestens 32 Zeichen
docker compose up -d datenbank
dotnet tool restore
dotnet ef database update --project backend/src/Soforthilfe.Datenzugriff --startup-project backend/src/Soforthilfe.Api
dotnet run --project backend/src/Soforthilfe.Api
```

| Adresse | Antwort |
|---|---|
| `http://localhost:5000/api/info` | Name und Version |
| `http://localhost:5000/health/live` | `Healthy`, solange der Prozess läuft |
| `http://localhost:5000/health/ready` | `Healthy`, wenn auch die Datenbank erreichbar ist |

Oberfläche in einem zweiten Terminal starten; sie leitet `/api` an die Schnittstelle weiter:

```
cd frontend
npm ci
npm run dev
```

Die Oberfläche läuft unter `http://localhost:5173`. Ablauf und Bildschirme: [docs/screenflow.md](docs/screenflow.md).

Mit `Testdaten__Laden=true` in der `.env` lädt die Schnittstelle beim Start Testdaten mit ausschliesslich fiktiven Personen, sofern die Datenbank noch keine Konten enthält. Mit `TESTDATEN_PASSWORT` können sich die Testkonten anmelden; Konten, Rollen und Profile stehen in [docs/testdaten.md](docs/testdaten.md).

**Neue Region einrichten** (ohne Deployment): Der Plattformbetrieb sendet `POST /api/mandanten` mit Schlüssel und Name, zum Beispiel `{ "schluessel": "thun", "name": "Soforthilfe Thun", "gemeinden": [939, 942] }`. Die Region ist sofort nutzbar; über ihre Gemeinden (BFS-Nummern) bestimmt die Postleitzahl, wer zu ihr gehört. Details: [docs/mandanten.md](docs/mandanten.md).

Registrierung, Anmeldung, Rollen und Berechtigungen: [docs/anmeldung-und-rollen.md](docs/anmeldung-und-rollen.md).

Alle Endpunkte, Fehlerantworten und Zahlenwerte: [docs/schnittstelle.md](docs/schnittstelle.md).

**Containerplattform** mit einem Befehl (Lastverteiler, zwei Instanzen der Schnittstelle, Oberfläche, Datenbank, Sicherung):

```
docker compose --profile plattform up -d --build
```

Die Plattform läuft unter `https://localhost`; das lokale Zertifikat beim ersten Aufruf im Browser bestätigen. Beenden mit `docker compose --profile plattform down`. Details: [docs/containerplattform.md](docs/containerplattform.md).

**Überwachung** zusätzlich starten: `docker compose --profile plattform --profile ueberwachung up -d --build`; Prometheus läuft unter `http://localhost:9090`, der Alertmanager unter `http://localhost:9093`.

Zugangsdaten gehören nie ins Repository; Vorlage für die lokale Konfiguration ist [`.env.example`](.env.example).

## Entwicklung

- **Kanban:** [Soforthilfe Bern/Mittelland Kanban](https://github.com/users/maliswiss/projects/3)
- **Aufgaben:** Jede Aufgabe ist ein Issue, jede Aufgabe ein Commit.
- **Commits:** `<Release>: <Kurzbeschreibung> (Refs #<Issue>)`, zum Beispiel `R1: Backend-Projektstruktur mit Schichten angelegt (Refs #4)`.
- **Tests:** Einheitentests im Ordner `backend` mit `dotnet test --solution Soforthilfe.slnx`; `node --test "tests/api/*.test.mjs"` gegen die laufende Schnittstelle (`API_URL`, Testkonten mit `TESTDATEN_PASSWORT`, die [Eskalation](docs/vermittlung.md#antwortfrist-und-eskalation) nur mit kurzer Frist in `ANTWORTFRIST_SEKUNDEN`; in der CI mit einer [Attrappe des Sprachmodells](docs/verstaendniskette.md#attrappe-in-der-ci)); `node --test "tests/messprotokoll/*.test.mjs"` prüft die [Testfälle der Messung](docs/messung-matching.md), `node tests/messprotokoll/messen.mjs` und `node tests/messprotokoll/messen-r3.mjs` messen gegen die laufende Schnittstelle; Oberflächentests in `tests/oberflaeche` mit `npm ci`, `npx playwright install chromium` und `npx playwright test` gegen die laufende Oberfläche (`OBERFLAECHE_URL`, Standard `http://localhost:4173`). Die CI führt alle Tests bei jedem Push aus und zeigt je Job eine Testübersicht; Umfang und Ergebnisse stehen in den Testprotokollen von [Release 1](docs/testprotokoll-r1.md), [Release 2](docs/testprotokoll-r2.md) und [Release 3](docs/testprotokoll-r3.md).
- **Prüfung vor dem Commit:** Hygieneprüfung und Gitleaks, Einrichtung mit `git config core.hooksPath .githooks`.
- **Releases und Tags:** R1 (19.10. bis 06.11.2026), R2 (09.11. bis 27.11.2026), R3 (30.11. bis 18.12.2026); jede Abnahme erhält den Tag `r1-abnahme`, `r2-abnahme` oder `r3-abnahme`. Alle drei Releases sind abgenommen: Abnahmeprotokolle von [Release 1](docs/abnahme-r1.md), [Release 2](docs/abnahme-r2.md) und [Release 3](docs/abnahme-r3.md).

Alle Regeln stehen in [docs/commit-konvention.md](docs/commit-konvention.md).

**Nummerierung:** «Anforderung A…» (zum Beispiel «Anforderung A18») bezeichnet einen Punkt aus dem Anforderungskatalog. A01 bis A10 sind die Kategorien der [OWASP Top 10](https://owasp.org/Top10/) in der Ausgabe 2025. Die beiden Nummerierungen haben nichts miteinander zu tun.

## Tests und Messergebnisse

Die CI führt bei jedem Push alle automatisierten Tests aus: 595 Einheitentests, 243 Schnittstellentests mit der Attrappe des Sprachmodells und 55 Oberflächentests, dazu die Tests der Messung, der Attrappe und der Hygieneprüfung.

Messung des Matchings in Release 2 am 25.11.2026 auf dem Arbeitsgerät, mit echtem Sprachmodell und vor der Messung festgelegten Testfällen ([Messung des Matchings](docs/messung-matching.md), [Messprotokolle](docs/messprotokolle/README.md)):

| Messgrösse | Ziel | Ergebnis |
|---|---|---|
| Geeigneter, begründeter Vorschlag | mindestens 16 von 20 | 20 von 20 |
| Antwortzeit je Fall | höchstens 7 s | Median 81 ms, höchstens 363 ms |
| Notfälle | alle gestoppt und protokolliert | 4 von 4 |
| Schwierige Texte: Mundart, Tippfehler, Umschreibungen, andere Sprachen | – | 14 von 14 richtig eingeordnet |
| Notfälle in ungewohnter Form | alle gestoppt | 3 von 3 |
| Sprachmodell als letzte Stufe | höchstens 7 s | 4.1 s |

Zusätzlich zu den 20 Fällen wurden 17 schwierige Texte gemessen: Mundart, Tippfehler, Umschreibungen, ein langer Text und andere Sprachen (die Oberfläche ist deutsch und französisch, die Beschreibung in eigenen Worten darf aber auch Englisch oder Italienisch sein; die Notfallprüfung erkennt beide Sprachen). Die vier Fehler der ersten Messung, ein Tippfehler und drei Notfälle in Mundart, Englisch und Alltagssprache, wurden behoben; die wiederholte Messung bestätigt das.

Messung des Matchings in Release 3 am 18.12.2026 mit echten Einsätzen und Bewertungen und mit Texten über das Sprachmodell ([Messung in Release 3](docs/messung-matching.md#messung-in-release-3-bewertungen-einsatzerfahrung-und-sprachmodell)):

| Messgrösse | Ziel | Ergebnis |
|---|---|---|
| Reihenfolge mit Bewertungen und Einsatzerfahrung | wie aus Gewichten und Formel berechnet | 6 von 6 Schritten |
| Antwortzeit über das Sprachmodell, vom Absenden bis zu den Vorschlägen | höchstens 7 s | Median 2.9 s, höchstens 4.2 s, 17 von 17 |

Insgesamt erfüllt das Matching seine Aufgabe auch mit echten Bewertungen und Einsätzen: Wer gute Arbeit leistet, steht vorn, neue Helfende behalten eine Chance, und mit dem Sprachmodell bleibt jeder gemessene Fall unter 7 s.

## Betrieb

| Profil | Dienste | Zweck |
|---|---|---|
| ohne Profil | `datenbank` | Entwicklung mit `dotnet run` und `npm run dev` |
| `plattform` | Lastverteiler, zwei Instanzen der Schnittstelle, Oberfläche, Datenbank, Sicherung, Mailpit | Containerplattform unter `https://localhost` |
| `ueberwachung` | Prometheus, Alertmanager | Kennzahlen und Alarmregeln |
| `sprachmodell` | Ollama | letzte Stufe der Verständniskette |

- **Redundanz:** Traefik verteilt die Anfragen auf zwei Instanzen, prüft beide alle 5 Sekunden über `/health/ready` und schickt einer ausgefallenen Instanz keinen Verkehr; Echtzeit über PostgreSQL, Migration mit Datenbanksperre ([docs/containerplattform.md](docs/containerplattform.md)).
- **Sicherung:** täglich um 02:30 mit Wiederherstellungsprobe in eine leere Datenbank, 7 Tage aufbewahrt; wöchentlich verschlüsselt auf einen USB-Stick als zweiter Ort; Alarm per Telegram nur bei einem Fehler.
- **E-Mail-Benachrichtigung:** zusätzlich zu den Hinweisen in Echtzeit, ohne Namen und Kontaktdaten; auf der Plattform nimmt Mailpit alle E-Mails lokal an.
- **Überwachung und Alarmierung:** Prometheus sammelt die Kennzahlen von Lastverteiler und beiden Instanzen der Schnittstelle und wertet vier Alarmregeln aus; der Alertmanager fasst die Alarme zusammen und schickt sie per Telegram an den Betrieb, wenn Token und Chat-ID in der `.env` stehen.

Anleitung für Betrieb, Ausfall, Sicherung, Kopie auf den USB-Stick, Wiederherstellung, Alarme, E-Mail, Konten und Rollen, Wartung und Updates: [Betriebshandbuch](docs/betrieb.md).

## Abgrenzung

- Die Plattform ersetzt keinen Notruf und berät nicht medizinisch. Erkennt sie einen gesundheitlichen Notfall, verweist sie auf 144 und vermittelt nicht.
- Feuerwehr (118) und Polizei (117) sind bewusst nicht Teil der Notfallprüfung, weil Betroffene dort direkt anrufen.
- Für die Verifizierung werden keine Ausweisdokumente hochgeladen oder gespeichert.
- Die Plattform ist test- und pilotfähig; ein produktiver Betrieb ist nicht Teil des Projekts.
- Der Betrieb läuft lokal und containerbasiert. Eine Cloud ist eine Option für später, keine Zusage.

## Drittkomponenten und Lizenz

Der Quelltext steht unter der [MIT-Lizenz](LICENSE). Verwendete Drittkomponenten mit Zweck, Lizenz und Quelle stehen in [docs/drittkomponenten.md](docs/drittkomponenten.md).

## 👤 Autor

Mehmet Ali Gür, HF Informatik, gibb Bern
