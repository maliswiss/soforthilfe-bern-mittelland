# Drittkomponenten

Verwendete oder geplante Fremdkomponenten mit Zweck, Lizenz und Quelle. Die genauen Versionen stehen in den Paketdateien. Die Liste wird mit dem Code ergänzt und bei der Endkontrolle jedes Releases geprüft.

## Backend

| Komponente | Zweck | Lizenz | Quelle |
|---|---|---|---|
| ASP.NET Core (inklusive SignalR) | Web-API und Echtzeit | MIT | https://github.com/dotnet/aspnetcore |
| .NET | Laufzeit und Bibliotheken | MIT | https://github.com/dotnet/runtime |
| Entity Framework Core | Datenzugriff | MIT | https://github.com/dotnet/efcore |
| ASP.NET Core Authentication JwtBearer (mit Microsoft.IdentityModel) | Prüfung und Ausstellung der Tokens | MIT | https://github.com/dotnet/aspnetcore, https://github.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet |
| Npgsql und Npgsql EF Core Provider (inklusive NetTopologySuite-Erweiterung) | PostgreSQL-Treiber und PostGIS-Typen | PostgreSQL License | https://github.com/npgsql/efcore.pg |
| NetTopologySuite | Geometrien für PostGIS | BSD-3-Clause | https://github.com/NetTopologySuite/NetTopologySuite |
| Entity Framework Core Tools (dotnet-ef) | Migrationen erstellen und anwenden | MIT | https://github.com/dotnet/efcore |
| Microsoft.Bcl.Cryptography | Kryptografie für Microsoft.IdentityModel; Version festgelegt nach der Paketprüfung ([sicherheit.md](sicherheit.md#paketprüfung)) | MIT | https://github.com/dotnet/runtime |
| prometheus-net (prometheus-net.AspNetCore) | Betriebskennzahlen unter `/metrics` für Prometheus | MIT | https://github.com/prometheus-net/prometheus-net |

## Frontend

| Komponente | Zweck | Lizenz | Quelle |
|---|---|---|---|
| Vue 3 | Oberfläche | MIT | https://github.com/vuejs/core |
| Vue Router | Seiten und Navigation | MIT | https://github.com/vuejs/router |
| Vite | Build und Entwicklungsserver | MIT | https://github.com/vitejs/vite |
| Pinia | Zustand der Oberfläche (Konto, Entwurf der Anfrage) | MIT | https://github.com/vuejs/pinia |
| vue-i18n | Texte und Mehrsprachigkeit | MIT | https://github.com/intlify/vue-i18n |
| Fontsource Archivo, Source Sans 3 | Schriften, mit der Anwendung ausgeliefert | SIL Open Font License 1.1 | https://github.com/fontsource/font-files |
| Tailwind CSS | Gestaltung | MIT | https://github.com/tailwindlabs/tailwindcss |
| vite-plugin-pwa (mit Workbox) | Progressive Web App und Service Worker | MIT | https://github.com/vite-pwa/vite-plugin-pwa, https://github.com/GoogleChrome/workbox |
| @microsoft/signalr | Hinweise in Echtzeit über WebSocket | MIT | https://github.com/dotnet/aspnetcore |

## Bilder und Ikonen

| Inhalt | Verwendung | Lizenz | Quelle |
|---|---|---|---|
| 3dicons | 3D-Ikonen der Kategorien und der Startseite | CC0 1.0 | https://3dicons.co |
| Lucide (lucide-static) | Linienikonen, als Daten in `frontend/src/components/ikonen.js` mit dem Lizenztext | ISC | https://lucide.dev |
| Foto der Stadt Bern, Stephen H | Startseite | Unsplash-Lizenz | https://unsplash.com/photos/ixka97X8rg8 |
| Eigene Fotos, Logo und Ikone der Pannenhilfe, Mehmet Ali Gür | Hintergrund der Seiten, Abschnitt für Helfende, Logo und Symbole der App | eigene Werke, mit Nennung im Impressum | – |

Das Impressum nennt im Abschnitt «Quellen und Lizenzen» die Daten, Fotos und Ikonen; die Fusszeile verlinkt das Impressum auf jeder Seite.

## Betrieb

| Komponente | Zweck | Lizenz | Quelle |
|---|---|---|---|
| PostgreSQL | Datenbank | PostgreSQL License | https://www.postgresql.org |
| PostGIS | Räumliche Abfragen | GPL-2.0-or-later | https://postgis.net |
| Container-Image postgis/postgis | Datenbank mit PostGIS als Container | MIT (Image-Definition) | https://github.com/postgis/docker-postgis |
| Traefik | Lastverteiler | MIT | https://github.com/traefik/traefik |
| nginx (Container-Image nginx-unprivileged) | Auslieferung der Oberfläche ohne Administratorrechte | BSD-2-Clause | https://github.com/nginxinc/docker-nginx-unprivileged |
| Container-Images .NET (sdk, aspnet) | Build und Laufzeit der Schnittstelle | MIT | https://github.com/dotnet/dotnet-docker |
| Container-Image Node.js (node:22-alpine) | Build der Oberfläche | MIT | https://github.com/nodejs/docker-node |
| Docker Compose | Containerplattform | Apache-2.0 | https://github.com/docker/compose |
| Prometheus | Kennzahlen | Apache-2.0 | https://github.com/prometheus/prometheus |
| Alertmanager | Alarmierung | Apache-2.0 | https://github.com/prometheus/alertmanager |
| Telegram Bot API (Dienst, kein Code im Repository) | Alarme an den Betrieb, nur wenn Token und Chat-ID in der lokalen `.env` stehen | Nutzungsbedingungen der Telegram Bot API | https://core.telegram.org/bots/api |
| GnuPG (im Container-Image postgis/postgis enthalten) | Verschlüsselung der Sicherungskopie auf dem USB-Stick | GPL-3.0-or-later | https://gnupg.org |
| Mailpit (Container-Image `axllent/mailpit:v1.35.1`) | nimmt die E-Mail-Benachrichtigungen der Plattform lokal an und zeigt sie an; sendet nichts nach aussen | MIT | https://github.com/axllent/mailpit |
| Ollama (Container-Image `ollama/ollama:0.40.16`) | lokales Sprachmodell als letzte Stufe der Verständniskette | MIT | https://github.com/ollama/ollama |
| Llama 3.2 3B (Modell in Ollama, nicht im Repository) | Einordnung unsicherer Freitexte | Llama 3.2 Community License | https://www.llama.com/llama3_2/license/ |

PostGIS läuft als Erweiterung des Datenbankdienstes im eigenen Container und ist nicht in den Quelltext dieses Repositories eingebunden.

## Tests und Sicherheit

| Komponente | Zweck | Lizenz | Quelle |
|---|---|---|---|
| Node.js (node:test) | Schnittstellentests | MIT | https://github.com/nodejs/node |
| Playwright | Oberflächentests | Apache-2.0 | https://github.com/microsoft/playwright |
| xUnit v3 mit Microsoft Testing Platform | Einheitentests des Backends | Apache-2.0 | https://github.com/xunit/xunit |
| Gitleaks | Suche nach Geheimnissen | MIT | https://github.com/gitleaks/gitleaks |
| OWASP ZAP 2.17.1 | Passive und aktive Sicherheitsprüfung der laufenden Plattform, als Container `zaproxy/zap-stable:2.17.1`, nicht im Repository | Apache-2.0 | https://github.com/zaproxy/zaproxy |
| Nmap 7.80 | Prüfung der offenen Ports und der Verfahren der Verschlüsselung auf dem eigenen Rechner, mit winget installiert, nicht im Repository | Nmap-Lizenz (GPLv2 mit Ergänzungen) | https://nmap.org |
| k6 (Grafana Labs) | Lasttest und Ausfalltest auf dem eigenen Rechner, mit winget installiert, nicht im Repository | AGPL-3.0 | https://github.com/grafana/k6 |

## Daten

| Quelle | Zweck | Bedingung | Link |
|---|---|---|---|
| Amtliches Ortschaftenverzeichnis, swisstopo (Ausgabe 01.09.2026, CSV WGS84) | Orte, Postleitzahlen, Gemeinden und Punkte | freie Nutzung, Quellenangabe Pflicht: «© swisstopo» im Impressum | https://www.swisstopo.admin.ch/de/amtliches-ortschaftenverzeichnis, https://opendata.swiss/de/dataset/amtliches-ortschaftenverzeichnis-mit-postleitzahl-und-perimeter |

## Dienste

| Dienst | Zweck |
|---|---|
| Telegram Bot API | Alarmierung des Betriebs |
| GitHub (Actions, Dependabot) | CI und Abhängigkeitsprüfung |
