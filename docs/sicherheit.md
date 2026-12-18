# Sicherheit nach den OWASP Top 10

Die Plattform wird nach den [OWASP Top 10](https://owasp.org/Top10/2025/) in der Ausgabe 2025 geprüft. Je Kategorie steht hier, welche Massnahmen die Plattform umsetzt und welcher automatische Test sie prüft. Alle Tests laufen bei jedem Push in der CI im Job «Backend bauen und testen», gegen die laufende Schnittstelle und die Einstellungen im Repository.

Die Kennungen A01 bis A10 sind die Kategorien der OWASP Top 10, nicht die Anforderungen aus dem Anforderungskatalog.

| Test | Inhalt |
|---|---|
| [`owasp-a01-a05.test.mjs`](../tests/api/owasp-a01-a05.test.mjs) | Prüfungen zu A01 bis A05 |
| [`owasp-a06-a10.test.mjs`](../tests/api/owasp-a06-a10.test.mjs) | Prüfungen zu A06 bis A10 |

Weitere Schnittstellentests prüfen einzelne Regeln ausführlich; sie stehen in der Tabelle je Kategorie. Dass die Tests einen Fehler auch finden, zeigt die [Gegenprobe](messprotokolle/r3-owasp-gegenprobe-2026-12-15.md) mit drei absichtlich eingebauten Sicherheitsfehlern.

Zusätzlich prüfe ich die laufende Plattform von aussen: mit ZAP ([passive Prüfung](messprotokolle/r3-zap-passiv-2026-12-16.md), [aktive Prüfung](messprotokolle/r3-zap-aktiv-2026-12-16.md)) und von Hand im Browser und mit nmap ([manueller Sicherheitstest](messprotokolle/r3-manueller-sicherheitstest-2026-12-16.md)).

## A01 Fehlerhafte Zugriffskontrolle

| Massnahme | Automatische Prüfung |
|---|---|
| Jeder Endpunkt ist ausdrücklich öffentlich oder verlangt eine Anmeldung; die öffentlichen Endpunkte stehen in einer festen Liste | Alle Endpunkte werden aus den Controllern gelesen; ein neuer öffentlicher Endpunkt lässt den Test scheitern, bis er bewusst in die Liste aufgenommen ist |
| Ohne Token keine geschützten Daten | Jeder geschützte Endpunkt antwortet ohne Token mit `401` |
| Rollenprüfung je Endpunkt | Jeder Endpunkt mit Rollen wird mit allen anderen Rollen der Testdaten aufgerufen und antwortet mit `403` |
| Daten anderer Personen bleiben verborgen | Fremde Anfragen, ihr Verlauf, ihre Vorschläge und ihr Chat ergeben für andere Hilfesuchende und unbeteiligte Helfende `404`; die Anfrage bleibt unverändert |
| Rollen vergibt nur die Mandantenadministration oder der Plattformbetrieb | Eine Rolle im Text der Registrierung wird nicht übernommen; [`rollen.test.mjs`](../tests/api/rollen.test.mjs) |
| Mandantentrennung: jede Abfrage filtert über die Region aus dem Token | [`mandantentrennung.test.mjs`](../tests/api/mandantentrennung.test.mjs) |
| Kein Aufruf fremder Adressen durch den Server (SSRF) | Kein Eingabemodell nimmt eine Adresse (URL) entgegen; die Schnittstelle ruft das Sprachmodell nur über die Adresse aus der Umgebung auf |

## A02 Sicherheitsrelevante Fehlkonfiguration

| Massnahme | Automatische Prüfung |
|---|---|
| Antworten nennen weder Server noch Laufzeit | keine Köpfe `Server`, `X-Powered-By` und `X-AspNet-Version` |
| Fehler einheitlich als `application/problem+json`, ohne Stacktrace | Antworten auf unbekannte Pfade, ungültige Kennungen, falsche Methoden und Inhaltstypen |
| Keine Entwicklungs- und Verwaltungsoberflächen | Swagger, OpenAPI, `.env` und `appsettings.json` ergeben `404` |
| Keine Freigabe für fremde Ursprünge (CORS) | Aufrufe mit fremdem `Origin` erhalten keinen Kopf `Access-Control-Allow-Origin` |
| Lastverteiler: HTTP leitet auf HTTPS um, HSTS, `nosniff`, `X-Frame-Options`, Referrer-Policy; an die Schnittstelle gehen nur `/api` und `/health`, nicht `/metrics` | Prüfung von [`traefik.yml`](../deploy/traefik/traefik.yml) und [`dynamisch.yml`](../deploy/traefik/dynamisch.yml) |
| Oberfläche: Content-Security-Policy ohne `unsafe-inline` und `unsafe-eval`, `frame-ancestors 'none'`, nginx ohne Versionsangabe | Prüfung von [`nginx-sicherheit.conf`](../frontend/nginx-sicherheit.conf) und [`nginx.conf`](../frontend/nginx.conf); jeder Block bindet die Sicherheitsköpfe ein |
| Container ohne Administratorrechte; von aussen erreichbar sind nur HTTP und HTTPS des Lastverteilers | Prüfung der Dockerfiles und von [`docker-compose.yml`](../docker-compose.yml): alle übrigen Ports nur auf `127.0.0.1`, Schnittstelle und Oberfläche ohne eigene Ports |

## A03 Fehler in der Software-Lieferkette

| Massnahme | Automatische Prüfung |
|---|---|
| npm- und NuGet-Pakete mit fester Version; Installation genau nach Sperrdatei (`npm ci`) | keine Versionsbereiche in `package.json` und den Projektdateien, Sperrdateien vorhanden, kein `npm install` in der CI |
| Container-Images mit Versionsangabe | kein Image ohne Version oder mit `latest` |
| CI nur mit Aktionen von GitHub; Gitleaks mit Prüfsumme | Prüfung von [`ci.yml`](../.github/workflows/ci.yml) |
| Dependabot prüft NuGet, npm, GitHub Actions und Docker jede Woche | Prüfung von [`dependabot.yml`](../.github/dependabot.yml) |
| Geheimnisprüfung vor jedem Commit und über die ganze Historie | Pre-Commit-Schutz mit Gitleaks; Job «Geheimnisprüfung (Gitleaks)» in der CI |

### Paketprüfung

Geprüft am 15.12.2026 mit `npm audit` in der Oberfläche und den Oberflächentests und mit `dotnet list package --vulnerable --include-transitive` für alle Projekte der Schnittstelle.

| Quelle | Befund | Massnahme | Ergebnis |
|---|---|---|---|
| npm, Oberfläche | keine Schwachstelle; Dependabot schlägt neue Versionen von `vue`, `vue-router` und `@vitejs/plugin-vue` vor | `vue` 3.5.47, `vue-router` 5.7.0 und `@vitejs/plugin-vue` 6.1.1 übernommen, mit allen Tests | keine Schwachstelle |
| npm, Oberflächentests | keine Schwachstelle | – | keine Schwachstelle |
| NuGet | `Microsoft.Bcl.Cryptography` 10.0.2, mitgebracht von `Microsoft.IdentityModel.Tokens`, mit einer bekannten Schwachstelle (hoch, [GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg)) | Version 10.0.16 in der Projektdatei der Schnittstelle festgelegt | keine Schwachstelle |

Am 16.12.2026 habe ich die Pakete mit denselben Befehlen erneut geprüft und die neuen Versionen übernommen, mit allen Tests.

| Quelle | Befund | Massnahme | Ergebnis |
|---|---|---|---|
| npm, Oberfläche | `vite` 8.3.6 mit einer bekannten Schwachstelle im Entwicklungsserver (kritisch, [GHSA-p4f5-76q4-ffq7](https://github.com/advisories/GHSA-p4f5-76q4-ffq7)); sie betrifft nur `npm run dev` mit Zugriff aus dem Netz, nicht die ausgelieferte Plattform | `vite` 8.4.4 übernommen, dazu `vue-router` 5.7.2, `vue-i18n` 11.5.2, `pinia` 4.1.1, `tailwindcss` 4.3.5 und die Schriften | keine Schwachstelle |
| npm, Oberflächentests | keine Schwachstelle | – | keine Schwachstelle |
| NuGet | keine Schwachstelle; neue Versionen von Npgsql (10.0.4) und xUnit v3 (4.0.4) | übernommen | keine Schwachstelle |

## A04 Kryptografische Fehler

| Massnahme | Automatische Prüfung |
|---|---|
| Passwörter nur als Hash (PBKDF2 mit HMAC-SHA512, Salz je Passwort) | Registrierung, eigenes Konto, Auskunft und Kontenliste enthalten weder Passwort noch Hash |
| Tokens mit HS256 signiert, höchstens 60 Minuten gültig; Schlüssel mit mindestens 256 Bit aus der Umgebung | Kopf und Laufzeit des Tokens; ohne ausreichend langen Schlüssel startet die Schnittstelle nicht |
| Ablauf, Herausgeber und Zielgruppe werden geprüft | Abgelaufene Tokens und Tokens mit fremdem Herausgeber oder fremder Zielgruppe ergeben `401` |
| Schlüssel und Passwörter nur in der lokalen `.env` | `.env` steht in `.gitignore`, die Vorlage enthält nur Platzhalter; ohne Datenbankpasswort startet die Plattform nicht |
| Sicherungen nur für den Eigentümer lesbar (`600`); die Kopie für den USB-Stick mit AES-256 verschlüsselt | [`sicherung.test.sh`](../tests/sicherung/sicherung.test.sh): Rechte `600`, Kopie ohne Schlüssel nicht lesbar, falscher Schlüssel abgewiesen |
| Verbindungen von aussen nur über HTTPS | siehe A02, Lastverteiler |

## A05 Injektion

| Massnahme | Automatische Prüfung |
|---|---|
| Datenbankzugriffe über Entity Framework mit Parametern | SQL in Anmeldung, Protokollfilter, Auswertung und Ortssuche wirkt nicht; die Daten bleiben unverändert |
| Eigenes SQL nur an vier geprüften Stellen, mit Parametern oder festen Texten | Eine neue Stelle mit eigenem SQL lässt den Test scheitern, bis sie geprüft und aufgeführt ist |
| Freitext, Adresse und Zeitfenster einer Anfrage mit HTML-Code ergeben `400` mit dem Feld ([Härtung nach der aktiven ZAP-Prüfung](messprotokolle/r3-zap-aktiv-2026-12-16.md#härtung-und-nachprüfung)) | `<script>`, `<img …>`, schliessende Elemente und Kommentare ergeben `400`; Zeichen wie «< 5 m» bleiben erlaubt |
| Übrige Texte werden als Text gespeichert und unverändert zurückgegeben | Freitext mit SQL |
| Die Oberfläche setzt nie HTML aus Daten ein | kein `v-html`, `innerHTML`, `document.write` oder `eval` in der Oberfläche |
| Antworten des Sprachmodells gelten nur, wenn sie eine erlaubte Kategorie nennen | [`SprachmodellTests.cs`](../backend/tests/Soforthilfe.Tests/SprachmodellTests.cs): unbekannte, fehlende oder unlesbare Kennungen ergeben keine Kategorie |

## A06 Unsicheres Design

| Massnahme | Automatische Prüfung |
|---|---|
| Status, Beträge und Besitz einer Anfrage bestimmt die Schnittstelle | Mitgesendete Felder wie Status, Auftragswert oder Konto werden nicht übernommen |
| Regeln gelten in der Schnittstelle, nicht nur in der Oberfläche | ungültige Dringlichkeit und Postleitzahl ausserhalb der eigenen Region ergeben `400` |
| Notfall-Stopp auch ohne Oberfläche | Eine Anfrage mit Notfallhinweis ergibt `451` und wird nicht gespeichert; [`notfall.test.mjs`](../tests/api/notfall.test.mjs) |
| Kontaktdaten erst nach der Zusage, Grenzen für Beträge, Bewertungen und Suche | [`datenschutz.test.mjs`](../tests/api/datenschutz.test.mjs), [`status.test.mjs`](../tests/api/status.test.mjs), [`bewertung.test.mjs`](../tests/api/bewertung.test.mjs), [`erweitern.test.mjs`](../tests/api/erweitern.test.mjs) |

## A07 Fehler bei der Authentifizierung

| Massnahme | Automatische Prüfung |
|---|---|
| Anmeldeschutz: nach 5 Fehlversuchen 15 Minuten gesperrt; gleiche Antwort für unbekannte Adresse und falsches Passwort; Passwort mit mindestens 10 Zeichen | [`anmeldung.test.mjs`](../tests/api/anmeldung.test.mjs) |
| Cookie der Echtzeit: HttpOnly, Secure, SameSite=Strict, nur für `/api/echtzeit`, höchstens eine Minute | Attribute des Cookies |
| Ein gelöschtes Konto meldet sich nicht mehr an, auch nicht mit einem noch gültigen Token | Token und Anmeldung nach der Löschung ergeben `401` |
| Das Token gilt nur im Kopf `Authorization`, nie in der Adresse | `?access_token=` ergibt `401`; [`echtzeit.test.mjs`](../tests/api/echtzeit.test.mjs) |

## A08 Fehler bei der Integrität von Software und Daten

| Massnahme | Automatische Prüfung |
|---|---|
| Signatur jedes Tokens wird geprüft | Veränderte Rolle, Verfahren «none», entfernte und fremde Signatur ergeben `401` |
| Sprachdateien werden vor dem Import geprüft | [`sprachen.test.mjs`](../tests/api/sprachen.test.mjs) |
| Jede Sicherung wird mit einer Wiederherstellungsprobe geprüft; eine beschädigte Sicherung ersetzt die Datenbank nie | Prüfung von [`sicherung.sh`](../deploy/sicherung/sicherung.sh); [`sicherung.test.sh`](../tests/sicherung/sicherung.test.sh) |
| Abhängigkeiten nur nach Sperrdatei | siehe A03 |

## A09 Fehler bei Protokollierung und Alarmierung

| Massnahme | Automatische Prüfung |
|---|---|
| Sicherheitsereignisse im Protokoll, ohne Personendaten | Gesperrte Anmeldung, Rollenwechsel und Löschung stehen im Protokoll, ohne E-Mail-Adressen; [`datenschutz.test.mjs`](../tests/api/datenschutz.test.mjs), [`protokoll.test.mjs`](../tests/api/protokoll.test.mjs) |
| Alarme bei Ausfall, hoher Fehlerrate und fehlender Überwachung, per Telegram an den Betrieb, mit Behebung | Prüfung der Alarmregeln und der Weiterleitung; [`regeln.test.yml`](../deploy/prometheus/regeln.test.yml) mit `promtool` in der CI |
| Protokoll 365 Tage aufbewahrt | [`aufbewahrung.test.mjs`](../tests/api/aufbewahrung.test.mjs) |

## A10 Fehlerhafter Umgang mit Ausnahmesituationen

| Massnahme | Automatische Prüfung |
|---|---|
| Ungültige, leere, tief verschachtelte und zu lange Eingaben ergeben `400`, zu grosse `413`, ein falscher Inhaltstyp `415` | jeweils mit Problem-Dokument, Text und Kennung für die Oberfläche, nie ein Serverfehler |
| Texte mit Steuerzeichen wie dem Nullzeichen ergeben `400` mit dem Feld; Tabulator und Zeilenumbruch bleiben erlaubt ([Härtung nach der aktiven ZAP-Prüfung](messprotokolle/r3-zap-aktiv-2026-12-16.md#härtung-und-nachprüfung)) | Anmeldung, Freitext, Anfrage und Adresse mit Nullzeichen: `400` mit Feld und Kennung |
| Fehler beim Lesen der Eingaben nennen keine internen Typen und keine englischen Prüftexte | Antwort enthält nur Feld, Text und Kennung |
| Unbekannte Kennungen und Pfade ergeben `404`, falsche Methoden `405` | Antworten mit Kennung |
| Eine zentrale Fehlerbehandlung fängt unerwartete Fehler ab und antwortet nur mit einer Verfolgungsnummer | Prüfung von [`Program.cs`](../backend/src/Soforthilfe.Api/Program.cs) und [`ZentraleFehlerbehandlung.cs`](../backend/src/Soforthilfe.Api/Fehlerbehandlung/ZentraleFehlerbehandlung.cs) |
| Fällt das Sprachmodell aus, entscheidet die Kette ohne es weiter | [`SprachmodellTests.cs`](../backend/tests/Soforthilfe.Tests/SprachmodellTests.cs): Zeitlimit und Pause nach einem Fehler |
