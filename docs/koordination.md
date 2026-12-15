# Koordination

Die Koordination betreut die Vermittlung in ihrer Region: Sie übernimmt Anfragen ohne Zusage, klärt beanstandete Beträge, prüft Nachweise und kann ein Helferprofil sperren. Ihr Arbeitsplatz ist die Seite «Koordination» (`/koordination`); sie sieht nur die eigene Region ([mandanten.md](mandanten.md)).

## Arbeitsplatz

| Bereich | Inhalt |
|---|---|
| Kennzahlen | Anfragen bei der Koordination, beanstandete Beträge, offene Anfragen ohne Zusage, laufende Einsätze, Nachweise in Prüfung |
| Handlungsbedarf | Anfragen, deren doppelte Antwortfrist ohne Zusage abgelaufen ist ([vermittlung.md](vermittlung.md#antwortfrist-und-eskalation)), und beanstandete Beträge, je mit den Kontakten für Rückfragen; «Als geklärt markieren» |
| Offene Anfragen ohne Zusage | die 50 dringendsten: Dringlichkeit, Kategorie, Ort, Zeitpunkt, wie viele Vorschläge angefragt sind; ohne Namen und Kontaktdaten |
| Offene Verifizierungen | Nachweise der Region mit Bemerkung, «Freigeben» und «Ablehnen» ([verifizierung.md](verifizierung.md)) |
| Helfende und Betriebe | alle Profile der Region mit Stand der Prüfung, Einsätzen und Suche; «Profil sperren» und «Sperre aufheben» |
| Protokoll | die neuesten Einträge der Region, auf Deutsch als technischer Nachweis |

Eine Übergabe an die Koordination (`an-koordination`) und eine Beanstandung (`beanstandet`) erscheinen als Hinweis in Echtzeit; der Arbeitsplatz lädt danach ohne Zutun neu.

## Kontaktdaten

| Fall | Was die Koordination sieht |
|---|---|
| Offene Anfrage ohne Zusage | Kategorie, Ort, Dringlichkeit, Beschreibung; keine Namen, keine Telefonnummern |
| Anfrage bei der Koordination | zusätzlich Name und Telefonnummer der anfragenden Person, damit die Koordination nachfragen kann |
| Beanstandeter Betrag | Name und Telefonnummer beider Seiten; bei Betrieben der Betriebsname |

Adressen, E-Mail-Adressen und Chat-Nachrichten sieht die Koordination nicht. Die Telefonnummer ist für Hilfesuchende freiwillig; ohne Nummer steht «keine Telefonnummer angegeben».

## Profil sperren

| Nr. | Regel | Umsetzung |
|---|---|---|
| 1 | Nur die Koordination der eigenen Region | Profile anderer Regionen gelten als nicht vorhanden (`404`) |
| 2 | Mit Grund und Rückfrage | Grund 5 bis 300 Zeichen; die Oberfläche fragt «Profil von … wirklich sperren?» |
| 3 | Gesperrt heisst | Stand der Prüfung «gesperrt»: in keinem Vorschlag, keine neuen Nachweise, keine offenen Anfragen und keine Zusage (`403` «Profil gesperrt») |
| 4 | Laufende Einsätze | dürfen normal abgeschlossen werden; «Erledigt», Auftragswert und Vermittlungsgebühr wie immer |
| 5 | Die Person sieht den Grund | in «Helfen» und im Helferprofil: «Ihr Profil ist gesperrt. Grund: … Bitte melden Sie sich bei der Koordination.» |
| 6 | Sperre aufheben | der Stand der Prüfung vor der Sperre gilt wieder, zum Beispiel «verifiziert» |
| 7 | Protokoll ohne Grund | `Profil.Gesperrt` und `Profil.Entsperrt` mit Kennung des Profils und der Rolle; der Grund steht nur im Profil, weil das Protokoll keine freien Texte enthält |

Am Profil gespeichert werden Grund, Zeitpunkt, das sperrende Konto und der Stand vor der Sperre ([datenmodell.md](datenmodell.md)).

## Beanstandung klären

Eine Beanstandung des Auftragswerts ([vermittlung.md](vermittlung.md#beanstandung-und-bewertung)) erscheint im Handlungsbedarf mit Betrag, Gebühr, Grund und beiden Kontakten. Nach dem Gespräch mit beiden Seiten markiert die Koordination sie als geklärt: Sie verschwindet aus dem Handlungsbedarf, Auftragswert und Gebühr bleiben gespeichert. Die anfragende und die helfende Person sehen bei ihrer Anfrage beziehungsweise ihrem Einsatz, wann die Koordination geklärt hat (`beanstandungGeklaertAm`). Gesetzt wird in einem bedingten Schritt, eine Beanstandung lässt sich nur einmal klären (danach `409`).

## Endpunkte

| Methode | Pfad | Antwort |
|---|---|---|
| GET | `/api/koordination/uebersicht` | Kennzahlen, offene Anfragen (höchstens 50) und offene Beanstandungen der Region |
| GET | `/api/koordination/helferprofile` | Profile der Region, gesperrte zuerst |
| POST | `/api/koordination/helferprofile/{id}/sperre` | Rumpf `{ "grund": "…" }`; `204`, ungültiger Grund `400` (Feld `grund`), bereits gesperrt `409` |
| DELETE | `/api/koordination/helferprofile/{id}/sperre` | `204`, nicht gesperrt `409` |
| POST | `/api/koordination/anfragen/{id}/beanstandung/geklaert` | `204`, keine offene Beanstandung `409` |

Alle Endpunkte nur für die Rolle Koordination: ohne Anmeldung `401`, andere Rollen `403`.

## Protokoll

| Aktion | Detail |
|---|---|
| `Profil.Gesperrt` | «durch die Koordination» |
| `Profil.Entsperrt` | «durch die Koordination, Stand danach: Verifiziert» |
| `Anfrage.BeanstandungGeklaert` | «durch die Koordination» |

## Tests

| Ebene | Ort | Inhalt |
|---|---|---|
| Einheitentests | [`SperrregelnTests.cs`](../backend/tests/Soforthilfe.Tests/SperrregelnTests.cs) | Grund der Sperre, Stand nach dem Aufheben |
| Schnittstellentests | [`koordination.test.mjs`](../tests/api/koordination.test.mjs) | Zugriff nur für die Koordination; offene Anfrage ohne Kontaktdaten; Sperre mit Grund, keine Vorschläge, Nachweise und Zusage, Protokoll ohne Grund, Aufheben; laufender Einsatz bleibt abschliessbar; Beanstandung mit beiden Kontakten, Hinweis an die Koordination, einmal geklärt, Klärung bei Anfrage und Einsatz sichtbar |
| Oberflächentests | [`koordination.spec.mjs`](../tests/oberflaeche/koordination.spec.mjs) | Beanstandung ohne Neuladen im Handlungsbedarf mit Anrufknöpfen, «Als geklärt markieren», danach sieht der Betrieb die Klärung in «Helfen»; Sperre mit Rückfrage und Pflicht des Grunds; der Betrieb sieht den Grund in «Helfen»; Helfende öffnen keine Seiten der Anfragenden; Sperre aufheben |
