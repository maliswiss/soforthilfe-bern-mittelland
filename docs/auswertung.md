# Auswertung

Die Auswertung zeigt auf Klick, wie viele Anfragen in einem Zeitraum erfasst, zugesagt, erledigt und abgebrochen wurden, welche Auftragswerte gemeldet sind und welche Vermittlungsgebühren angefallen sind. Sie ist ein eigener Menüpunkt «Auswertung» (`/auswertung`) für die Koordination und den Plattformbetrieb.

## Wer sieht was

| Rolle | Umfang |
|---|---|
| Koordination | eigene Region |
| Plattformbetrieb | alle Regionen mit einer Übersicht je Region, oder mit dem Filter «Region» eine einzelne |
| übrige Rollen | kein Zugriff (`403`) |

## Zeitraum

| Zeitraum | Umfang |
|---|---|
| Tag | der gewählte Tag |
| Woche | die sieben Tage bis und mit dem gewählten Tag |
| Monat | der Kalendermonat des gewählten Tags |

Die Tage gelten in Schweizer Zeit (Europe/Zurich), auch beim Wechsel zwischen Sommer- und Winterzeit. Ohne gewählten Tag gilt heute.

## Inhalt des Berichts

| Teil | Inhalt |
|---|---|
| Zusammenfassung | ganze Sätze: Verlauf im Zeitraum, Auftragswert und Gebühren, zurückgestellte Gebühren bei offenen Beanstandungen, Median bis zur Zusage, Stand jetzt |
| Zahlen | neue Anfragen, zugesagt, erledigt, abgebrochen, Auftragswert, Vermittlungsgebühren mit dem geltenden Satz |
| Nach Region | nur Plattformbetrieb ohne Filter: neue Anfragen, erledigt, Auftragswert und Gebühren je Region |
| Erledigte Einsätze nach Helfenden | Betrieb oder Name der helfenden Person, Anzahl, Auftragswert, Gebühr, Beanstandungen |
| Anfragen im Zeitraum | alle Anfragen, die im Zeitraum erfasst, zugesagt oder erledigt wurden: Kategorie, Ort, Status, Helfende, Auftragswert, Gebühr, Stand einer Beanstandung |

Gezählt wird jedes Ereignis im Zeitraum: Eine Anfrage, die am Montag erfasst und am Dienstag erledigt wurde, zählt im Bericht vom Montag als neu und im Bericht vom Dienstag als erledigt. Abbrüche kommen aus dem Statusverlauf. «Stand jetzt» zeigt die Anfragen ohne Zusage, davon bei der Koordination, und die offenen Beanstandungen beim Erstellen des Berichts.

Den Bericht kann man drucken (Kopfzeile, Navigation und Formular erscheinen nicht im Druck) und als CSV-Datei herunterladen: Semikolon als Trennzeichen, UTF-8 mit Byte-Order-Mark für die Umlaute, Spaltennamen in der Sprache der Oberfläche. Werte, die mit `=`, `+`, `-` oder `@` beginnen, erhalten ein Hochkomma, damit ein Tabellenprogramm sie nicht als Formel ausführt (CSV-Injection).

## Datenschutz

| Regel | Umsetzung |
|---|---|
| Keine Daten der anfragenden Personen | weder Name noch Adresse, Telefonnummer, E-Mail-Adresse, Beschreibung oder Grund einer Beanstandung |
| Helfende mit Namen | Betriebsname oder Name der helfenden Person, weil Auftragswert und Gebühr sie betreffen |
| Protokoll ohne Zahlen | `Auswertung.Erstellt` mit Zeitraum und gegebenenfalls gewählter Region, zum Beispiel «woche 2026-11-28 bis 2026-12-04» |

## Endpunkt

```
GET /api/auswertung?zeitraum=woche&datum=2026-12-04&region=biel-seeland
```

| Parameter | Werte |
|---|---|
| `zeitraum` | `tag` (Standard), `woche`, `monat`; sonst `400` mit Feld `zeitraum` |
| `datum` | Bezugstag `JJJJ-MM-TT`, ohne Angabe heute |
| `region` | nur für den Plattformbetrieb; unbekannte Region `400` mit Feld `region` |

Antwort (gekürzt):

```
{ "zeitraum": "woche", "von": "2026-11-28", "bis": "2026-12-04", "erstelltAm": "…", "region": null,
  "gebuehrensatz": 10,
  "kennzahlen": { "neueAnfragen": 4, "zugesagt": 2, "erledigt": 1, "abgebrochen": 0, "auftragsvolumen": 640.00,
    "vermittlungsgebuehren": 64.00, "gebuehrenBeanstandet": 0, "medianMinutenBisZusage": 3,
    "aktuellOffen": 2, "aktuellBeiKoordination": 0, "aktuellBeanstandet": 0 },
  "auftraege": [ { "anfrageId": "…", "region": "bern-mittelland", "kategorieCode": "transporthilfe", "status": 5,
    "helfende": "Transporte Kehrsatz", "auftragswert": 640.00, "vermittlungsgebuehr": 64.00, "beanstandet": false } ],
  "anbieter": [ … ], "regionen": [ … ] }
```

## Tests

| Ebene | Ort | Inhalt |
|---|---|---|
| Einheitentests | [`AuswertungTests.cs`](../backend/tests/Soforthilfe.Tests/AuswertungTests.cs) | Tag, Woche und Monat; unbekannter Zeitraum; Tagesbeginn in Schweizer Zeit im Winter und im Sommer; Median |
| Schnittstellentests | [`auswertung.test.mjs`](../tests/api/auswertung.test.mjs) | Zugriff je Rolle; Zeitraum und Region geprüft; erledigter Einsatz mit Auftragswert, Gebühr und Beanstandung im Bericht, ohne Daten der anfragenden Person; Plattformbetrieb mit Übersicht je Region und Filter; Protokoll |
| Oberflächentests | [`auswertung.spec.mjs`](../tests/oberflaeche/auswertung.spec.mjs) | Bericht der Woche mit Zusammenfassung, Zahlen und Tabellen; CSV mit Byte-Order-Mark und Kopfzeile; Plattformbetrieb mit allen Regionen und Filter auf Biel/Seeland |
