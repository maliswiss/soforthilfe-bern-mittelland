# Installationsanleitung

Diese Anleitung führt Schritt für Schritt von einem leeren Rechner zur laufenden Plattform unter `https://localhost`. Sie richtet sich an die Person, die die Plattform installiert und betreibt. Für die Bedienung gibt es das [Benutzerhandbuch](benutzerhandbuch.md), für den laufenden Betrieb das [Betriebshandbuch](betrieb.md).

Die Plattform läuft vollständig in Containern. Ausser Docker und Git braucht der Rechner keine weitere Software.

## 1. Anforderungen an die Umgebung

### Rechner

| Angabe | Empfehlung | Getestet mit |
|---|---|---|
| Betriebssystem | Windows 10 oder 11 mit Docker Desktop (WSL 2), Linux oder macOS | Windows 11, Docker Desktop |
| Prozessor | 4 Kerne | Intel Core i7-8650U, 8 logische Kerne |
| Arbeitsspeicher | 8 GB, mit Sprachmodell 16 GB | 32 GB |
| Freier Speicher | 15 GB: Container-Images, Sprachmodell (rund 2 GB), Datenbank und Sicherungen | – |
| Netz | Internet beim ersten Start, um die Images und das Sprachmodell zu laden; danach nur für E-Mail und Alarme nach aussen | – |

### Software

| Software | Version | Zweck |
|---|---|---|
| [Docker Desktop](https://www.docker.com/products/docker-desktop/) oder Docker Engine mit Compose | Docker 29 oder neuer, Compose v2 | alle Dienste der Plattform |
| [Git](https://git-scm.com/) | aktuelle Version | Repository holen und aktualisieren |

Unter Windows lassen sich beide mit `winget install Docker.DockerDesktop` und `winget install Git.Git` installieren. Docker Desktop muss gestartet sein, bevor die Plattform startet.

### Ports

| Port | Dienst | Erreichbar |
|---|---|---|
| 80, 443 | Lastverteiler: Oberfläche und Schnittstelle, 80 leitet auf HTTPS um | im Netz |
| 8081 | Übersicht des Lastverteilers | nur auf dem eigenen Rechner |
| 9090, 9093 | Prometheus, Alertmanager | nur auf dem eigenen Rechner |
| 8025 | Mailpit: angenommene E-Mails | nur auf dem eigenen Rechner |
| 11434 | Sprachmodell (Ollama) | nur auf dem eigenen Rechner |
| 5432 | Datenbank | nur auf dem eigenen Rechner |

Ist ein Port schon belegt, wählen Sie in der `.env` einen anderen (zum Beispiel `HTTPS_PORT=8443`).

## 2. Repository holen

```
git clone https://github.com/maliswiss/soforthilfe-bern-mittelland.git
cd soforthilfe-bern-mittelland
```

Alle weiteren Befehle laufen in diesem Ordner.

## 3. Einstellungen in der `.env`

Die Datei `.env` enthält alle Passwörter und Schlüssel. Sie bleibt auf dem Rechner und kommt nie ins Repository (`.gitignore`).

1. Vorlage kopieren:

   ```
   cp .env.example .env
   ```

   Unter Windows in PowerShell: `Copy-Item .env.example .env`

2. In der `.env` jeden Platzhalter in spitzen Klammern durch einen eigenen Wert ersetzen:

   | Eintrag | Pflicht | Wert |
   |---|---|---|
   | `POSTGRES_PASSWORD` | ja | Passwort der Datenbank, mindestens 20 Zeichen |
   | `JWT_KEY` | ja | Zufallswert mit mindestens 32 Zeichen; damit signiert die Schnittstelle die Anmeldungen |
   | `SICHERUNG_SCHLUESSEL` | für die Kopie auf den USB-Stick | Passwort mit mindestens 20 Zeichen; zusätzlich ausserhalb des Rechners aufbewahren |
   | `TESTDATEN_PASSWORT` | nur mit Testdaten | Passwort der fiktiven Testkonten, mindestens 10 Zeichen |
   | `TELEGRAM_BOT_TOKEN`, `TELEGRAM_CHAT_ID` | nein | Alarme per Telegram ([betrieb.md](betrieb.md#alarmierung-per-telegram)) |

3. Einen sicheren Zufallswert erzeugt unter Windows dieser Befehl (für `POSTGRES_PASSWORD`, `JWT_KEY` und `SICHERUNG_SCHLUESSEL` je einmal ausführen):

   ```powershell
   $b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)
   ```

   Unter Linux und macOS: `openssl rand -base64 48`

Alle übrigen Einträge haben passende Standardwerte. Ohne `POSTGRES_PASSWORD` oder `JWT_KEY` startet die Plattform nicht und nennt den fehlenden Eintrag.

## 4. Plattform starten

```
docker compose --profile plattform --profile ueberwachung --profile sprachmodell up -d --build
```

Beim ersten Start lädt Docker die Images und baut Schnittstelle und Oberfläche; das dauert einige Minuten. Die Datenbank erhält ihr Schema und das Ortschaftenverzeichnis von swisstopo beim ersten Start von selbst.

Danach das Sprachmodell einmal laden (rund 2 GB):

```
docker compose exec ollama ollama pull llama3.2:3b
```

| Profil | Dienste | Nötig |
|---|---|---|
| `plattform` | Lastverteiler, zwei Instanzen der Schnittstelle, Oberfläche, Datenbank, Sicherung, Mailpit | ja |
| `ueberwachung` | Prometheus und Alertmanager | empfohlen |
| `sprachmodell` | Ollama | empfohlen; ohne Sprachmodell ordnet die Plattform Freitexte mit Regeln und maschinellem Lernen ein |

## 5. Installation prüfen

1. Zustand aller Dienste:

   ```
   docker compose --profile plattform --profile ueberwachung --profile sprachmodell ps
   ```

   Alle Dienste stehen auf `running`, die Datenbank auf `healthy`.

2. Im Browser `https://localhost` öffnen. Der Browser warnt einmal vor dem Zertifikat, weil der Lastverteiler auf dem eigenen Rechner ein selbst erzeugtes Zertifikat verwendet. Unter «Erweitert» die Seite trotzdem öffnen. Danach erscheint die Startseite.

3. Weitere Prüfungen:

   | Aufruf | Erwartet |
   |---|---|
   | `https://localhost/health/ready` | `Healthy` |
   | `https://localhost/api/info` | Name, Version und Instanz, abwechselnd `api-1` und `api-2` |
   | `http://localhost:8081` | Übersicht des Lastverteilers, Dienst `api@file` mit zwei Servern `UP` |
   | `http://localhost:9090/targets` | alle Ziele `UP` |
   | `http://localhost:8025` | Mailpit, nach der ersten Benachrichtigung mit E-Mails |

## 6. Erstes Konto für den Plattformbetrieb

Die höchste Rolle «Plattformbetrieb» vergibt die Plattform bewusst nicht über die Oberfläche, damit sich niemand selbst hochstufen kann. Das erste Konto entsteht deshalb einmalig so:

1. Unter `https://localhost` ein Konto mit **Hilfe suchen** registrieren, zum Beispiel `betrieb@ihre-organisation.ch`.
2. Die Datenbank öffnen:

   ```
   docker compose exec datenbank psql -U soforthilfe -d soforthilfe
   ```

3. Diese Zeile eingeben (mit der eigenen E-Mail-Adresse) und mit `\q` beenden:

   ```sql
   UPDATE "Konten" SET "Rolle" = 4, "RegionId" = NULL WHERE "EMail" = 'betrieb@ihre-organisation.ch';
   ```

4. Ab- und wieder anmelden. Das Konto arbeitet jetzt als Plattformbetrieb über alle Regionen und vergibt alle weiteren Rollen in der Oberfläche unter **Konten und Rollen** ([Benutzerhandbuch](benutzerhandbuch.md#6-plattformbetrieb)).

## 7. Testdaten für Vorführung und Tests

Für eine Vorführung lädt die Plattform fiktive Personen, Profile und Anfragen in beiden Regionen ([testdaten.md](testdaten.md)):

1. In der `.env` `Testdaten__Laden=true` und `TESTDATEN_PASSWORT` setzen.
2. Plattform auf einer leeren Datenbank starten. Die Testdaten kommen nur, solange die Datenbank noch keine Konten enthält.

Für den Pilotbetrieb bleibt `Testdaten__Laden=false`.

## 8. Weitere Einrichtung

| Thema | Anleitung |
|---|---|
| Alarme per Telegram an den Betrieb | [betrieb.md, Alarmierung per Telegram](betrieb.md#alarmierung-per-telegram) |
| Verschlüsselte Sicherungskopie auf einen USB-Stick | [betrieb.md, Kopie auf den USB-Stick](betrieb.md#kopie-auf-den-usb-stick) |
| E-Mail über einen echten Mailserver statt Mailpit | [betrieb.md, E-Mail-Benachrichtigung](betrieb.md#e-mail-benachrichtigung) |
| Neue Region (Mandant) | [Neue Region einrichten](#neue-region-einrichten) |
| Eigene Adresse mit öffentlichem Zertifikat | [pilotbetrieb.md](pilotbetrieb.md#einrichtung) |

### Neue Region einrichten

Eine Region ist ein Mandant: eine Gemeinde, ein Verein oder eine Organisation mit eigener Koordination und eigenen Daten. Sie entsteht im laufenden Betrieb, ohne Neustart und ohne neue Installation.

1. Als Plattformbetrieb anmelden und **Regionen** öffnen.
2. Unter **Neue Region anlegen** die Kennung (zum Beispiel `thun`), den Namen (zum Beispiel `Soforthilfe Thun`) und die Gemeinden als BFS-Nummern eingeben und speichern. Die Region ist sofort aktiv. Eine Gemeinde gehört zu höchstens einer Region ([mandanten.md](mandanten.md#neue-region-einrichten)).
3. Die verantwortliche Person der Organisation registriert sich mit einer Postleitzahl der neuen Region; die Oberfläche ordnet das Konto dieser Region zu.
4. Unter **Konten und Rollen** gibt der Plattformbetrieb diesem Konto die Rolle **Mandantenadministration**. Sie vergibt danach selbst die Rolle **Koordination** in ihrer Region.
5. Prüfen: Eine Anfrage mit einer Postleitzahl der neuen Gemeinden wird angenommen und erscheint in der Auswertung der Region. Die Daten anderer Regionen bleiben unsichtbar.

Mit **Ausschalten** nimmt eine Region keine Registrierungen und Anmeldungen mehr an; ihre Daten bleiben erhalten. Die Mandanten-Lizenz für eine Region regelt das [Verrechnungsmodell](betrieb.md#verrechnungsmodell).

## 9. Aktualisieren, beenden, entfernen

| Aufgabe | Befehl |
|---|---|
| Neue Version holen und starten | `git pull`, danach den Befehl aus Schritt 4; vorher sichern ([betrieb.md](betrieb.md#wartung-und-updates)) |
| Plattform beenden, Daten bleiben erhalten | `docker compose --profile plattform --profile ueberwachung --profile sprachmodell down` |
| Plattform mit allen Daten entfernen | `docker compose --profile plattform --profile ueberwachung --profile sprachmodell down -v` |

`down -v` löscht die Datenbank, die Sicherungen im Volume und das Sprachmodell unwiderruflich. Vorher eine Kopie auf den USB-Stick erstellen, wenn die Daten noch gebraucht werden.

## 10. Häufige Probleme

| Meldung oder Beobachtung | Ursache und Lösung |
|---|---|
| `POSTGRES_PASSWORD in der .env setzen` oder `JWT_KEY in der .env setzen` | Eintrag fehlt in der `.env`; setzen und erneut starten |
| `port is already allocated` | Port belegt; in der `.env` einen anderen Port wählen, zum Beispiel `HTTPS_PORT=8443` |
| `Cannot connect to the Docker daemon` | Docker Desktop ist nicht gestartet |
| Seite lädt nicht, `https://localhost/health/ready` meldet einen Fehler | Protokoll lesen: `docker compose --profile plattform logs --tail 100 api-1`; meist ist die Datenbank noch nicht bereit, nach einer Minute erneut prüfen |
| Freitexte werden ohne Sprachmodell eingeordnet | Modell noch nicht geladen; Befehl `ollama pull` aus Schritt 4 ausführen |
| Keine E-Mails in Mailpit | In der `.env` dürfen keine alten Platzhalter wie `SMTP_HOST=<smtp-server>` stehen; Zeilen löschen und neu starten |

## 11. Entwicklungsumgebung

Wer am Code weiterarbeitet, braucht zusätzlich das .NET SDK 10, Node.js 22 (ab 22.12) und Gitleaks. Start der Schnittstelle und der Oberfläche ohne Container, die Tests und die Prüfung vor jedem Commit stehen im [README](../README.md#entwicklung); Architektur und Schichten in [architektur.md](architektur.md), alle Drittkomponenten mit Lizenz in [drittkomponenten.md](drittkomponenten.md).
