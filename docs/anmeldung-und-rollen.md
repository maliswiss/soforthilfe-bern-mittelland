# Anmeldung und Rollen

## Anmeldung

| Schnittstelle | Zweck |
|---|---|
| `POST /api/auth/registrierung` | Konto in der Region `mandant` anlegen, die die Oberfläche aus der Postleitzahl bestimmt; `kontoart` 0 Hilfe suchen, 1 Hilfe anbieten; liefert gleich ein Token |
| `POST /api/auth/anmeldung` | Anmeldung mit E-Mail-Adresse und Passwort in der Region des Kontos; liefert ein Token (JWT) |
| `GET /api/auth/ich` | Eigenes Konto, nur mit Token |

| Thema | Umsetzung |
|---|---|
| Telefonnummer | Freiwillig; nur Schweizer Nummern, gespeichert in der Form 0XXXXXXXXX; Mehrwertnummern (0900, 0901, 0906) werden abgewiesen, siehe [schnittstelle.md](schnittstelle.md) |
| Passwörter | Nur als Hash gespeichert: PBKDF2 mit HMAC-SHA512 und Salz je Passwort (Verfahren von ASP.NET Core Identity); mindestens 10 Zeichen |
| Token | JWT mit HS256, gültig 60 Minuten; Schlüssel, Herausgeber und Zielgruppe aus `JWT_KEY`, `JWT_ISSUER` und `JWT_AUDIENCE` |
| Inhalt des Tokens | Nur Kontokennung (`sub`), Rolle (`role`) und Region (`region`), keine Namen und keine Adressen |
| Schlüssel | Ohne `JWT_KEY` mit mindestens 32 Zeichen startet die Anwendung nicht |
| Fehlversuche | Gleiche Meldung für unbekannte Adresse, falsches Passwort und fremde Region; auch ohne Konto wird ein Hash geprüft, damit die Antwortzeit nichts verrät |
| Anmeldeschutz | Nach 5 Fehlversuchen mit derselben E-Mail-Adresse innerhalb von 15 Minuten ist die Anmeldung mit dieser Adresse bis zum Ablauf des Fensters gesperrt (`429`, Kopf `Retry-After`); gezählt wird je Adresse, nicht je IP-Adresse, weil hinter dem Lastverteiler alle Anfragen von derselben Adresse kommen; im Arbeitsspeicher steht nur ein Hash der Adresse, jede Instanz zählt für sich |
| Region | Angemeldet gilt die Region aus dem Token; ein abweichender Kopf `X-Region` wird mit `403` abgewiesen |
| Gelöschtes Konto | Jedes Token wird zusätzlich gegen das Konto geprüft; nach der Löschung gilt auch ein noch nicht abgelaufenes Token nicht mehr (`401`) |

## Rollen und Berechtigungen

| Schnittstelle | Hilfesuchende | Helfende | Koordination | Mandantenadministration | Plattformbetrieb |
|---|---|---|---|---|---|
| `GET /api/mandanten`, `GET /api/kategorien`, `GET /api/skills`, `GET /api/orte`, `POST /api/orte/umgebung`, `POST /api/anfragen/verstehen`, `POST /api/preise/richtpreis` | ja | ja | ja | ja | ja |
| `GET /api/auth/ich` | ja | ja | ja | ja | ja |
| `POST /api/anfragen`, `GET /api/anfragen/meine`, `POST /api/anfragen/{id}/kategorie` | ja | nein | nein | nein | nein |
| `GET`, `PUT /api/helferprofil`, `PUT /api/helferprofil/verfuegbarkeit` | nein | eigenes Profil | nein | nein | nein |
| `POST /api/verifizierungen`, `GET /api/verifizierungen/meine` | nein | eigene Nachweise | nein | nein | nein |
| `GET /api/verifizierungen/offen`, `POST /api/verifizierungen/{id}/entscheid` | nein | nein | eigene Region | nein | nein |
| `GET /api/koordination/uebersicht`, `GET /api/koordination/helferprofile`, Sperre, Beanstandung geklärt ([koordination.md](koordination.md)) | nein | nein | eigene Region | nein | nein |
| `GET /api/anfragen`, `GET /api/anfragen/{id}`, `GET /api/anfragen/{id}/vorschlaege` | eigene | nein | eigene Region | eigene Region | alle Regionen |
| `POST /api/anfragen/vorschau` | ja, mit Namen | ja, mit Namen | ja, mit Namen | ja, mit Namen | ja, Region der Postleitzahl |
| `GET /api/anfragen/{id}/kandidaten` | nein | nein | eigene Region | eigene Region | alle Regionen |
| `GET /api/auswertung` ([auswertung.md](auswertung.md)) | nein | nein | eigene Region | nein | alle Regionen oder eine gewählte |
| `GET /api/konten` | nein | nein | eigene Region | eigene Region | alle Regionen |
| `GET /api/protokoll` | nein | nein | eigene Region | eigene Region | alle Regionen und Einträge ohne Region |
| `PUT /api/konten/{id}/rolle` (nicht das eigene Konto) | nein | nein | nein | eigene Region | alle Regionen |
| `POST /api/mandanten`, `GET /api/mandanten/verwaltung`, `PUT /api/mandanten/{schluessel}/aktiv` | nein | nein | nein | nein | ja |
| `GET /api/sprachen`, `GET /api/sprachen/{code}/texte` | ja | ja | ja | ja | ja |
| `GET /api/konten/ich/daten`, `DELETE /api/konten/ich` | eigenes Konto | eigenes Konto | eigenes Konto | eigenes Konto | Auskunft; Löschung nicht über die Oberfläche (`409`) |
| `GET /api/sprachen/verwaltung`, `PUT`, `DELETE /api/sprachen/{code}`, `PUT /api/sprachen/{code}/aktiv` | nein | nein | nein | nein | ja |

| Regel | Umsetzung |
|---|---|
| Prüfung der Rolle | An der Schnittstelle mit `[Authorize(Roles = …)]`; ohne Token `401`, mit falscher Rolle `403` |
| Prüfung der Region | Im Datenzugriff (siehe [mandanten.md](mandanten.md)); Konten einer fremden Region gelten als nicht vorhanden (`404`) |
| Vergebbare Rollen | Hilfesuchende, Helfende, Koordination und Mandantenadministration; der Plattformbetrieb ist an keine Region gebunden und wird nicht über die Schnittstelle vergeben; die eigene Rolle lässt sich nicht ändern |
| Aufgaben der Rollen | Koordination: Alltag der Region (Nachweise, Anfragen ohne Zusage, Beanstandungen, Sperren); Mandantenadministration: Rollen der Region unter «Konten und Rollen»; Plattformbetrieb: Regionen, Sprachen und Rollen aller Regionen ([mandanten.md](mandanten.md#konten-und-rollen)) |
| Seiten nach Rolle | Die Oberfläche öffnet Seiten nur mit der passenden Rolle, sonst führt sie zur Startseite; die Seiten der Anfragenden nur für Hilfesuchende. Nach der Anmeldung landet jede Rolle auf ihrer Arbeitsseite: Meine Anfragen, Helfen, Koordination, Konten und Rollen oder Regionen |
| Plattformbetrieb | Arbeitet regionsübergreifend; ein Kopf `X-Region` wird dann nicht ausgewertet |
| Testkonten | Die fiktiven Testkonten erhalten nur ein Passwort, wenn `TESTDATEN_PASSWORT` in der Umgebung gesetzt ist |

## Auskunft und Löschung

Jede angemeldete Person sieht unter «Meine Daten» (`/meine-daten`, über den eigenen Namen in der Kopfzeile), was die Plattform zu ihrem Konto speichert, und kann es als JSON-Datei herunterladen. Sie kann ihr Konto dort selbst löschen.

| Thema | Umsetzung |
|---|---|
| Auskunft | `GET /api/konten/ich/daten`: Konto, Helferprofil mit Fähigkeiten und Preisen, Nachweise, eigene Anfragen mit Bewertung, Einsätze, eigene Chatnachrichten und erhaltene Bewertungen; Daten der Gegenseite stehen nicht darin. Das Protokoll enthält keine Personendaten und gehört nicht dazu |
| Bestätigung | `DELETE /api/konten/ich` mit dem eigenen Passwort; falsches Passwort `400` mit `"feld": "passwort"`; die Oberfläche verlangt zusätzlich ein Häkchen |
| Laufender Einsatz | Solange ein zugesagter Einsatz läuft (zugesagt oder unterwegs), auf welcher Seite auch immer, `409`; zuerst abschliessen oder abbrechen |
| Offene Anfragen | werden mit Vorschlägen, Verlauf und Chat ganz gelöscht |
| Abgeschlossene Anfragen | bleiben ohne Personendaten: Text, Adresse, Zeitfenster, Grund einer Beanstandung, Text der Bewertung und Chat werden gelöscht; Kategorie, Ort, Ablauf, Auftragswert und Vermittlungsgebühr bleiben für Abrechnung und Auswertung |
| Helferprofil | wird mit Nachweisen, Vorschlägen und erhaltenen Bewertungen gelöscht; abgeschlossene Einsätze behalten Betrag und Gebühr ohne Bezug zum Profil |
| Konto | Name, E-Mail-Adresse, Telefonnummer und Passwort werden entfernt; zurück bleibt eine leere Zeile mit dem Zeitpunkt der Löschung, damit die abgeschlossenen Anfragen anonym bestehen bleiben. Die E-Mail-Adresse ist danach wieder frei |
| Plattformbetrieb | wird nicht über die Oberfläche gelöscht (`409`), damit die Plattform verwaltbar bleibt |
| Protokoll | `Konto.Auskunft` und `Konto.Geloescht` mit der Kennung des Kontos und Anzahlen, ohne Inhalte |

| Test | Prüft |
|---|---|
| Einheitentests [`LoeschregelnTests.cs`](../backend/tests/Soforthilfe.Tests/LoeschregelnTests.cs) | laufende Einsätze verhindern das Löschen, offene Anfragen ganz löschen, abgeschlossene behalten, Adresse des gelöschten Kontos |
| Schnittstellentests [`auskunft.test.mjs`](../tests/api/auskunft.test.mjs) | nur angemeldet; Auskunft mit eigenen Angaben ohne die der Gegenseite, auf beiden Seiten; Protokoll ohne Inhalt; falsches Passwort, laufender Einsatz; danach altes Token `401`, keine Anmeldung, Adresse frei, Einsatz mit Betrag ohne Text und Kontakt, Chat gelöscht; Helfende löschen; Plattformbetrieb `409` |
| Oberflächentests [`meinedaten.spec.mjs`](../tests/oberflaeche/meinedaten.spec.mjs) | Weg über den eigenen Namen, Angaben auf der Seite, JSON-Datei, Bestätigung und Passwort, Hinweis nach dem Löschen, keine Anmeldung mehr |
