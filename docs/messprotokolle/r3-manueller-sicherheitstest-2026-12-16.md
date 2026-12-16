# Manueller Sicherheitstest (Release 3)

Durchgeführt am 16.12.2026 auf meinem Rechner: im Browser gegen die laufende Plattform unter `https://localhost` und mit nmap.

## Zusammenfassung

Die automatischen Tests und ZAP prüfen viele Fälle in kurzer Zeit. Die wichtigsten Angriffe habe ich zusätzlich von Hand ausprobiert, so wie eine neugierige oder böswillige Person es im Browser tun würde: fremde Daten öffnen, ohne Anmeldung zugreifen, eine fremde Rolle nutzen, Code in den Chat schreiben, Passwörter durchprobieren und nach dem Abmelden zurückgehen. Mit nmap habe ich ausserdem geprüft, welche Ports offen sind und welche Verschlüsselung der Lastverteiler anbietet.

Das Ergebnis: Die Plattform hat alle sechs Angriffe abgewehrt. Aus dem Netz sind nur HTTP und HTTPS erreichbar; die Dienste für den Betrieb antworten nur auf dem eigenen Rechner. Der Lastverteiler bietet nur Verschlüsselungsverfahren der besten Stufe A an.

## Angriffe im Browser

| Nr. | Versuch | Erwartet | Ergebnis |
|---|---|---|---|
| 1 | Emil Exempel (Hilfesuchende, Biel/Seeland) öffnet die Adresse einer Anfrage von Anna Beispiel (Bern/Mittelland) | kein Zugriff und kein Hinweis, dass die Anfrage existiert | «Nicht gefunden.» |
| 2 | Eine geschützte Adresse der Schnittstelle ohne Anmeldung aufrufen | `401` | `401` mit «Bitte melden Sie sich an.», ohne interne Angaben |
| 3 | Emil ruft mit seinem Token die Übersicht der Koordination auf (`/api/koordination/uebersicht`) und öffnet `/koordination` im Browser | `403`, keine Seite der Koordination | `403`; der Browser leitet auf die Startseite weiter |
| 4 | Die helfende Person sendet im Chat HTML-Code: `<img src=x onerror=console.log('XSS-PROBE')>` | Der Code erscheint als Text und wird nicht ausgeführt | als Text angezeigt; kein Bild, keine Ausgabe in der Konsole |
| 5 | Für ein Testkonto wiederholt ein falsches Passwort eingeben | Sperre der Anmeldung | «Zu viele Fehlversuche. Bitte versuchen Sie es in 15 Minuten erneut.» |
| 6 | Abmelden und im Browser zurückgehen | keine Daten ohne Anmeldung | Anmeldeseite `/anmeldung?weiter=/anfragen`, keine Daten sichtbar |

Zu Nr. 1: Die Plattform antwortet bei einer fremden Anfrage gleich wie bei einer Anfrage, die es nicht gibt. So erfährt niemand, ob eine Kennung existiert.

Zu Nr. 4: Würde der Code ausgeführt, schriebe der Browser «XSS-PROBE» in die Konsole. Ein Angreifer könnte an dieser Stelle zum Beispiel versuchen, das Token zu stehlen. Die Oberfläche zeigt den Code nur als Text.

Zu Nr. 5: Die Plattform sperrt eine Adresse nach 5 Fehlversuchen innerhalb von 15 Minuten ([anmeldung-und-rollen.md](../anmeldung-und-rollen.md)). Jede der zwei Instanzen zählt für sich ([containerplattform.md](../containerplattform.md)); die Sperre greift darum spätestens nach zehn Fehlversuchen.

![Nr. 1: fremde Anfrage](../bilder/manuell-fremde-anfrage.png)

![Nr. 2: Schnittstelle ohne Anmeldung](../bilder/manuell-ohne-anmeldung.png)

![Nr. 4: HTML-Code im Chat als Text](../bilder/manuell-chat-als-text.png)

![Nr. 5: Sperre nach Fehlversuchen](../bilder/manuell-anmeldeschutz.png)

![Nr. 6: nach dem Abmelden zurück](../bilder/manuell-abmelden-zurueck.png)

## Ports und Verschlüsselung mit nmap

| Befehl | Zweck |
|---|---|
| `nmap -sT -p 80,443,5433,8080,8081,9090,9093,11434 127.0.0.1` | Ports auf dem eigenen Rechner |
| derselbe Befehl mit der WLAN-Adresse des Rechners | Ports aus dem Netz |
| `nmap --script ssl-enum-ciphers -p 443 127.0.0.1` | Verfahren der Verschlüsselung |

| Port | Dienst | Eigener Rechner | Aus dem Netz |
|---|---|---|---|
| 80 | Lastverteiler, leitet auf HTTPS um | offen | offen |
| 443 | Lastverteiler mit HTTPS | offen | offen |
| 8081 | Übersicht des Lastverteilers | offen | nicht erreichbar |
| 9090 | Prometheus | offen | nicht erreichbar |
| 9093 | Alertmanager | offen | nicht erreichbar |
| 11434 | Sprachmodell (Ollama) | offen | nicht erreichbar |
| 8080 | Port von Schnittstelle und Oberfläche im Containernetz | nicht erreichbar | nicht erreichbar |

Die Dienste für den Betrieb sind in [`docker-compose.yml`](../../docker-compose.yml) nur an `127.0.0.1` gebunden. Schnittstelle und Oberfläche haben keinen eigenen Port; sie sind nur über den Lastverteiler erreichbar.

Der Lastverteiler bietet fünf Verfahren an, alle mit Schlüsseltausch über ECDHE (Vorwärtsgeheimnis) und alle mit der Bewertung A. Die Reihenfolge bestimmt der Server, Kompression ist aus. Veraltete Versionen wie SSL 3.0, TLS 1.0 und TLS 1.1 bietet er nicht an.

![Ports auf dem eigenen Rechner](../bilder/nmap-lokal.png)

![Ports aus dem Netz](../bilder/nmap-netz.png)

![Verfahren der Verschlüsselung](../bilder/nmap-tls.png)

## Befunde und Massnahmen

Keine.

## Messumgebung

| Angabe | Wert |
|---|---|
| Gerät | Intel(R) Core(TM) i7-8650U CPU @ 1.90GHz, 8 logische Kerne, 32 GB Arbeitsspeicher |
| Plattform | Docker 29.8.0, Profile `plattform`, `ueberwachung` und `sprachmodell`, Zugang über den Lastverteiler `https://localhost` |
| Browser | Google Chrome |
| Werkzeug | Nmap 7.80; das Skript `ssl-enum-ciphers` dieser Version prüft SSL 3.0 bis TLS 1.2 |
| Stand des Codes | aad567b |

## Daten

Verwendet habe ich nur fiktive Konten: die Testdaten aus [testdaten.md](../testdaten.md) und ein eigenes Testkonto unter `beispiel.invalid`. Die Bilder zeigen kein Passwort und kein Token.
