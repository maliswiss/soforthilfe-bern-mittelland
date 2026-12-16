# Passive Sicherheitsprüfung mit ZAP (Release 3)

Durchgeführt am 16.12.2026 um 04:11 Uhr mit [`tests/sicherheit/zap.ps1`](../../tests/sicherheit/zap.ps1) auf meinem Rechner, gegen die laufende Plattform über den Lastverteiler.

## Zusammenfassung

Die Sicherheit der Plattform prüfe ich auf zwei Wegen.

Zuerst mit meinen eigenen Sicherheitstests nach den OWASP Top 10: 38 automatische Tests prüfen jede der zehn Kategorien von A01 bis A10, zum Beispiel Zugriffsrechte, Sicherheitsköpfe, Tokens und Fehlerbehandlung. Sie laufen bei jedem Push in der CI und bestehen alle. Dass sie einen Fehler auch finden, zeigt die [Gegenprobe](r3-owasp-gegenprobe-2026-12-15.md): Mit drei absichtlich eingebauten Sicherheitsfehlern schlugen genau die betroffenen Tests fehl, danach bestanden wieder alle 38. Welche Massnahme welcher Test prüft, steht in [sicherheit.md](../sicherheit.md).

Zusätzlich wollte ich zeigen, dass die laufende Plattform auch einem unabhängigen Werkzeug standhält, das sie von aussen betrachtet. Dafür habe ich ZAP verwendet, den bekannten Sicherheitsscanner von OWASP. Bei der passiven Prüfung ruft ZAP die Plattform auf und wertet jede Antwort mit seinen Regeln aus, ohne selbst anzugreifen. Damit ZAP auch die geschützten Endpunkte sieht, habe ich vorher ein eigenes Prüfkonto angelegt und angemeldet. ZAP hat so insgesamt 45 Endpunkte von Oberfläche und Schnittstelle erreicht, auch eigene Anfragen, Nachrichten und «Meine Daten».

Das Ergebnis von ZAP: kein Befund mit hohem, mittlerem oder niedrigem Risiko. Alle Regeln zu Sicherheitsköpfen, HTTPS, Fehlermeldungen und Versionsangaben blieben ohne Meldung. ZAP meldet nur drei Hinweise der Stufe Information; sie beschreiben die Plattform und sind keine Schwachstellen. Damit bestätigt ZAP von aussen, was meine Tests im Code prüfen.

## Ergebnis

| Risiko | Anzahl |
|---|---|
| Hoch | 0 |
| Mittel | 0 |
| Niedrig | 0 |
| Information | 3 |

![Ausgabe der passiven Prüfung](../bilder/zap-passiv.png)

## Geprüfte Regeln ohne Befund

Diese Regeln von ZAP hätten eine Meldung ergeben, wenn die Plattform an einer Stelle ungeschützt wäre. Keine von ihnen hat angeschlagen.

| Regel | Was ZAP prüft | Umsetzung in der Plattform |
|---|---|---|
| 10038 | Content-Security-Policy vorhanden | nginx setzt die Richtlinie mit `default-src 'self'` für jede Seite ([`nginx-sicherheit.conf`](../../frontend/nginx-sicherheit.conf)) |
| 10055 | Content-Security-Policy ohne unsichere Angaben | keine `unsafe-inline` und `unsafe-eval` für Skripte, `object-src 'none'` |
| 10017 | Skripte nur von der eigenen Adresse | alle Skripte kommen von der Plattform selbst (`script-src 'self'`) |
| 10035 | Strict-Transport-Security (HSTS) | Traefik setzt HSTS für ein Jahr mit Subdomains ([`dynamisch.yml`](../../deploy/traefik/dynamisch.yml)) |
| 10020 | Schutz vor Einbetten in fremde Seiten | `X-Frame-Options: DENY` und `frame-ancestors 'none'` |
| 10021 | `X-Content-Type-Options` | `nosniff` an Oberfläche und Schnittstelle |
| 10063 | Permissions-Policy | Standort nur für die eigene Seite, Kamera und Mikrofon gesperrt |
| 10036, 10037 | Versionsangaben im Kopf `Server` und `X-Powered-By` | nginx mit `server_tokens off`, die Schnittstelle ohne Kopf `Server` |
| 90022 | Fehlermeldungen mit internen Angaben | jede Fehlerantwort ist ein Problem-Dokument ohne Stacktrace |
| 10024 | Vertrauliche Angaben in der Adresse | Token und Passwort stehen nur im Kopf oder im Inhalt einer Anfrage, nie in der URL |

## Hinweise der Stufe Information

| Hinweis | Regel | Stellen | Einordnung |
|---|---|---|---|
| Authentication Request Identified | 10111 | 2 | ZAP erkennt `POST /api/auth/anmeldung` als Anmeldung. Das ist eine Angabe für den Scan, keine Schwachstelle. |
| Modern Web Application | 10109 | 3 | ZAP erkennt, dass die Oberfläche mit JavaScript aufgebaut wird. Die Endpunkte der Schnittstelle gibt der Plan darum mit 21 Startanfragen vor. |
| Re-examine Cache-control Directives | 10015 | 4 | Betrifft `/api/info`, `/api/orte`, `/api/skills` und `/api/sprachen`. Diese Endpunkte sind ohne Anmeldung abrufbar und liefern öffentliche Daten ohne Personenbezug: Version, Orte, Fähigkeiten und Sprachen. |

Jeder Hinweis mit einem Beispiel: [r3-zap-passiv-2026-12-16-04-11.csv](r3-zap-passiv-2026-12-16-04-11.csv).

## Umfang

Die 21 Startanfragen decken jede Art von Eingabe ab: Pfad, Abfrage und JSON-Inhalt.

| Bereich | Endpunkte |
|---|---|
| Öffentlich | Info, Kategorien, Fähigkeiten, Sprachen, Regionen, Ort zur Postleitzahl und zum Standort, Richtpreis |
| Anliegen | Freitext verstehen, Vorschau, Anfrage erfassen |
| Mit Anmeldung | eigene Anfragen, Anfrage, Verlauf, Vorschläge, Nachrichten lesen und senden, eigenes Konto, «Meine Daten» |
| Konto | Anmeldung, Registrierung |

Danach hat der Spider die Oberfläche durchsucht. Insgesamt hat ZAP 45 Endpunkte erreicht, 82 % mit `GET` und 17 % mit `POST`. 71 % der Antworten hatten den Status 2xx, 28 % den Status 4xx, zum Beispiel bei der absichtlich falschen Anmeldung.

## Befunde und Massnahmen

Keine.

## Ablauf

1. [`zap-plan.mjs`](../../tests/sicherheit/zap-plan.mjs) registriert ein neues Prüfkonto `zap.<Kennung>@beispiel.invalid` mit zufälligem Passwort, erstellt eine Anfrage und schreibt den Plan für ZAP.
2. ZAP läuft als Container im Netz der Plattform und ruft `https://lastverteiler` auf. Das Token des Prüfkontos steht in jeder Anfrage an die Schnittstelle.
3. Der Plan schickt die 21 Startanfragen, danach durchsucht der Spider die Oberfläche. Die passiven Regeln werten alle Antworten aus.
4. Das Skript legt den Bericht (HTML, JSON) und die Zusammenfassung (CSV) ab und löscht danach den Plan mit dem Token.

## Messumgebung

| Angabe | Wert |
|---|---|
| Gerät | Intel(R) Core(TM) i7-8650U CPU @ 1.90GHz, 8 logische Kerne, 32 GB Arbeitsspeicher |
| Plattform | Docker 29.8.0, Profile `plattform`, `ueberwachung` und `sprachmodell`, Zugang über den Lastverteiler |
| Werkzeug | ZAP 2.17.1 im Container `zaproxy/zap-stable:2.17.1`, gesteuert über das Automation Framework, alle passiven Regeln mit den Standardwerten |
| Stand des Codes | aad567b |

## Daten

Das Prüfkonto ist fiktiv und liegt unter `beispiel.invalid`. Protokoll und Tabelle enthalten kein Passwort und kein Token.
