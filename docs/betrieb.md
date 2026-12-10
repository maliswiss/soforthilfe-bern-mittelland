# Betrieb

Diese Anleitung beschreibt, wie die Containerplattform betrieben, geprüft und bei Störungen wieder in Gang gebracht wird. Aufbau und Einrichtung der Plattform stehen in [containerplattform.md](containerplattform.md). Alle Befehle laufen im Ordner des Repositorys; die Werte kommen aus der lokalen `.env`.

## Starten und beenden

| Aufgabe | Befehl |
|---|---|
| Plattform starten oder nach einer Änderung neu bauen | `docker compose --profile plattform up -d --build` |
| Zustand aller Dienste | `docker compose --profile plattform ps` |
| Protokoll eines Dienstes, zum Beispiel `api-1` | `docker compose --profile plattform logs --tail 100 api-1` |
| Plattform beenden, Daten bleiben erhalten | `docker compose --profile plattform down` |

Alle Dienste haben `restart: unless-stopped`: Bricht ein Container ab, startet Docker ihn selbst neu.

## Zustand prüfen

| Prüfung | Aufruf | Erwartet |
|---|---|---|
| Schnittstelle über den Lastverteiler | `https://localhost/health/ready` | `Healthy` |
| Antwortende Instanz | `https://localhost/api/info` | abwechselnd `"instanz":"api-1"` und `"instanz":"api-2"` |
| Zustand der Instanzen | Übersicht von Traefik unter `http://localhost:8081`, Dienst `api@file` | beide Server mit Status `UP` |

Die Übersicht von Traefik ist nur auf dem eigenen Rechner erreichbar (`127.0.0.1`).

## Ausfall einer Instanz

Traefik nimmt eine Instanz, deren Zustandsprüfung fehlschlägt, selbst aus der Verteilung; die andere Instanz beantwortet alle Anfragen weiter ([Zustandsprüfung und Wiederholung](containerplattform.md#zustandsprüfung-und-wiederholung)). Für Nutzende bleibt die Plattform erreichbar. So wird die Instanz wieder in Betrieb genommen:

1. In der Übersicht von Traefik nachsehen, welche Instanz den Status `DOWN` hat.
2. Zustand und Protokoll ansehen: `docker compose --profile plattform ps` und `docker compose --profile plattform logs --tail 100 api-2`.
3. Meldet das Protokoll keine Datenbankstörung, die Instanz neu starten: `docker compose --profile plattform restart api-2`.
4. In der Übersicht prüfen, dass die Instanz wieder `UP` ist; Traefik verteilt danach wieder auf beide.

Sind beide Instanzen `DOWN`, antwortet Traefik mit `503 Service Unavailable`. Meist ist dann die Datenbank nicht erreichbar, weil `/health/ready` auch sie prüft: `docker compose --profile plattform ps datenbank` muss `healthy` zeigen, sonst zuerst die Datenbank wieder starten (`docker compose --profile plattform up -d datenbank`).
