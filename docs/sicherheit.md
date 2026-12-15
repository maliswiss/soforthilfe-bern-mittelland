# Sicherheit nach den OWASP Top 10

Die Plattform wird nach den [OWASP Top 10](https://owasp.org/Top10/2025/) in der Ausgabe 2025 geprüft. Je Kategorie steht hier, welche Massnahmen die Plattform umsetzt und welcher automatische Test sie prüft. Alle Tests laufen bei jedem Push in der CI im Job «Backend bauen und testen», gegen die laufende Schnittstelle und die Einstellungen im Repository.

Die Kennungen A01 bis A10 sind die Kategorien der OWASP Top 10, nicht die Anforderungen aus dem Anforderungskatalog.

| Test | Inhalt |
|---|---|
| [`owasp-a01-a05.test.mjs`](../tests/api/owasp-a01-a05.test.mjs) | Prüfungen zu A01 bis A05 |

Weitere Schnittstellentests prüfen einzelne Regeln ausführlich; sie stehen in der Tabelle je Kategorie.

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

## A04 Kryptografische Fehler

| Massnahme | Automatische Prüfung |
|---|---|
| Passwörter nur als Hash (PBKDF2 mit HMAC-SHA512, Salz je Passwort) | Registrierung, eigenes Konto, Auskunft und Kontenliste enthalten weder Passwort noch Hash |
| Tokens mit HS256 signiert, höchstens 60 Minuten gültig; Schlüssel mit mindestens 256 Bit aus der Umgebung | Kopf und Laufzeit des Tokens; ohne ausreichend langen Schlüssel startet die Schnittstelle nicht |
| Ablauf, Herausgeber und Zielgruppe werden geprüft | Abgelaufene Tokens und Tokens mit fremdem Herausgeber oder fremder Zielgruppe ergeben `401` |
| Schlüssel und Passwörter nur in der lokalen `.env` | `.env` steht in `.gitignore`, die Vorlage enthält nur Platzhalter; ohne Datenbankpasswort startet die Plattform nicht |
| Verbindungen von aussen nur über HTTPS | siehe A02, Lastverteiler |

## A05 Injektion

| Massnahme | Automatische Prüfung |
|---|---|
| Datenbankzugriffe über Entity Framework mit Parametern | SQL in Anmeldung, Protokollfilter, Auswertung und Ortssuche wirkt nicht; die Daten bleiben unverändert |
| Eigenes SQL nur an vier geprüften Stellen, mit Parametern oder festen Texten | Eine neue Stelle mit eigenem SQL lässt den Test scheitern, bis sie geprüft und aufgeführt ist |
| Freitexte werden als Text gespeichert und unverändert zurückgegeben | Freitext mit HTML und SQL |
| Die Oberfläche setzt nie HTML aus Daten ein | kein `v-html`, `innerHTML`, `document.write` oder `eval` in der Oberfläche |
| Antworten des Sprachmodells gelten nur, wenn sie eine erlaubte Kategorie nennen | [`SprachmodellTests.cs`](../backend/tests/Soforthilfe.Tests/SprachmodellTests.cs): unbekannte, fehlende oder unlesbare Kennungen ergeben keine Kategorie |
