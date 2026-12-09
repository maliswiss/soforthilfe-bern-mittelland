# Containerplattform

Die ganze Plattform startet lokal mit einem Befehl über Docker Compose. Der Lastverteiler Traefik nimmt alle Anfragen über HTTPS entgegen und leitet sie an die Oberfläche oder an eine der zwei Instanzen der Schnittstelle weiter.

```mermaid
flowchart LR
  Browser["Browser"] -- "HTTPS :443" --> Traefik["lastverteiler<br/>Traefik"]
  Traefik -- "/" --> Frontend["frontend<br/>nginx, Vue 3"]
  Traefik -- "/api, /health" --> Api1["api-1<br/>ASP.NET Core"]
  Traefik -- "/api, /health" --> Api2["api-2<br/>ASP.NET Core"]
  Api1 --> Db[("datenbank<br/>PostgreSQL mit PostGIS")]
  Api2 --> Db
```

## Dienste

| Dienst | Image | Aufgabe | Erreichbar |
|---|---|---|---|
| `datenbank` | `postgis/postgis:16-3.4` | PostgreSQL mit PostGIS | `127.0.0.1:${POSTGRES_PORT}` |
| `api-1` | `soforthilfe-api:lokal` aus `backend/Dockerfile` | Schnittstelle, migriert das Schema beim Start | nur im Containernetz, Port 8080 |
| `api-2` | dasselbe Image | zweite Instanz der Schnittstelle | nur im Containernetz, Port 8080 |
| `frontend` | `soforthilfe-frontend:lokal` aus `frontend/Dockerfile` | Oberfläche als statische Dateien über nginx | nur im Containernetz, Port 8080 |
| `lastverteiler` | `traefik:v3.7` | HTTPS, Weiterleitung von HTTP auf HTTPS, Routen | Ports 80 und 443, Übersicht `127.0.0.1:8081` |

## Profile

| Aufruf | Startet | Zweck |
|---|---|---|
| `docker compose up -d datenbank` | `datenbank` | Entwicklung: Schnittstelle mit `dotnet run`, Oberfläche mit `npm run dev` |
| `docker compose --profile plattform up -d --build` | alle Dienste | Containerplattform unter `https://localhost` |
| `docker compose --profile plattform down` | | Plattform beenden, die Daten bleiben im Volume `datenbank` |

## Zwei Instanzen

Die Schnittstelle läuft als `api-1` und `api-2` aus demselben Image und mit derselben Einstellung (Vorlage `&schnittstelle` in [`docker-compose.yml`](../docker-compose.yml)); sie unterscheiden sich nur im Namen `INSTANZ`. Traefik verteilt die Anfragen abwechselnd (Round Robin) auf beide ([`deploy/traefik/dynamisch.yml`](../deploy/traefik/dynamisch.yml)). `GET /api/info` nennt die antwortende Instanz:

```json
{ "name": "Soforthilfe Bern/Mittelland", "version": "…", "instanz": "api-2" }
```

Beide Instanzen sind zustandslos: Das Token trägt die Anmeldung, alle Daten liegen in der Datenbank. Darum kann jede Anfrage an jede Instanz gehen, ohne feste Zuordnung (Sticky Session). Die Echtzeitverbindung läuft nur über WebSocket ohne Aushandlung und bleibt bei der Instanz, bei der sie aufgebaut wurde. Hinweise und Chat in Echtzeit erreichen bis zur Verteilung über PostgreSQL nur Verbindungen derselben Instanz. Bis zur Datenbanksperre beim Start migriert und lädt nur `api-1`.

Der Anmeldeschutz zählt Fehlversuche je Instanz im Arbeitsspeicher ([anmeldung-und-rollen.md](anmeldung-und-rollen.md)); mit zwei Instanzen sind darum höchstens doppelt so viele Fehlversuche möglich, bevor beide sperren.

## Konfiguration

Alle Werte kommen aus der lokalen `.env` (Vorlage [`.env.example`](../.env.example)). Ohne `POSTGRES_PASSWORD` und `JWT_KEY` startet die Plattform nicht. Innerhalb des Containernetzes erreicht die Schnittstelle die Datenbank unter `datenbank:5432`, unabhängig vom lokalen `POSTGRES_PORT`. Die Schnittstelle läuft im Container in der Umgebung `Production` und liest keine `.env`-Datei.

## Zertifikat

Lokal verwendet Traefik ein selbst erzeugtes Zertifikat, das beim Start im Container entsteht. Der Browser warnt einmal; danach ist die Seite über HTTPS erreichbar. Im Repository liegt weder ein Zertifikat noch ein Schlüssel.

## Sicherheit

| Massnahme | Umsetzung |
|---|---|
| Nur HTTPS | Traefik leitet Port 80 auf 443 um, HSTS über den Kopf `Strict-Transport-Security` |
| Sicherheitsköpfe | `Content-Security-Policy` nur für den eigenen Ursprung, `X-Frame-Options`, `X-Content-Type-Options`, `Referrer-Policy`, `Permissions-Policy` ([`frontend/nginx-sicherheit.conf`](../frontend/nginx-sicherheit.conf), [`deploy/traefik/dynamisch.yml`](../deploy/traefik/dynamisch.yml)) |
| Ohne Administratorrechte | Schnittstelle und nginx laufen im Container als gewöhnlicher Benutzer |
| Kleine Images | Laufzeit-Images ohne SDK und ohne Build-Werkzeuge |
| Keine Geheimnisse im Image | `.dockerignore` schliesst `.env`, Build-Ausgaben und Entwicklungseinstellungen aus |
| Datenbank nur lokal | Port der Datenbank nur auf `127.0.0.1` |

## Prüfung in der CI

Der Job «Containerplattform starten» baut alle Images, startet die Plattform mit einem Befehl und prüft über `https://localhost` die Zustandsprüfung, die Schnittstelle, die Oberfläche mit ihren Sicherheitsköpfen und die Umleitung von HTTP auf HTTPS. Danach ruft er `/api/info` wiederholt auf, bis beide Instanzen `api-1` und `api-2` geantwortet haben.
