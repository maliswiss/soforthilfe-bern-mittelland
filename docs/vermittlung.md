# Vermittlung

Die Vermittlung verbindet eine anfragende Person mit einer helfenden Person. Das Smart-Matching schlägt bis zu drei Helfende vor ([matching.md](matching.md)); benachrichtigt wird dabei niemand. Die anfragende Person entscheidet selbst, wen sie anfragt. Wer angefragt ist, sagt zu oder ab. Die erste Zusage gilt.

## Ablauf

```mermaid
sequenceDiagram
  participant A as Anfragende Person
  participant S as Schnittstelle
  participant H as Helfende Person
  A->>S: Vorschlag anfragen
  S-->>A: Vorschlag «angefragt»
  H->>S: offene Anfragen lesen
  S-->>H: Kategorie, Freitext, PLZ und Ort, Distanz, Dringlichkeit, Zeitfenster
  H->>S: zusagen
  S-->>H: Einsatz mit Kontaktdaten der anfragenden Person
  A->>S: Vorschläge lesen
  S-->>A: Vorschlag «zugesagt» mit Kontaktdaten der helfenden Person
```

## Stand eines Vorschlags

| Wert | Stand | Bedeutung |
|---|---|---|
| `0` | vorgeschlagen | vom Smart-Matching vorgeschlagen, noch nicht angefragt |
| `1` | angefragt | die anfragende Person hat angefragt, die Antwort steht aus |
| `2` | zugesagt | diese Person hat zugesagt; die Anfrage ist angenommen |
| `3` | abgesagt | diese Person kann nicht helfen |
| `4` | nicht mehr aktuell | eine andere Person hat zugesagt |

Gespeichert wird der Name des Stands, an der Schnittstelle gilt die Zahl. Vorschläge aus Release 2 gelten nach der Migration als «vorgeschlagen».

## Regeln

| Nr. | Regel | Umsetzung |
|---|---|---|
| 1 | Die anfragende Person wählt selbst | Angefragt wird nur auf ihren Wunsch, einzeln und nacheinander; dieselbe Person nur einmal |
| 2 | Die erste Zusage gilt | Die Zusage setzt die Anfrage in einem einzigen bedingten Schritt auf «angenommen»; nur wenn sie noch offen ist. Sagen zwei Personen gleichzeitig zu, gewinnt genau eine, die andere erhält `409` |
| 3 | Nach der Zusage ist die Vermittlung beendet | Alle übrigen Vorschläge der Anfrage werden «nicht mehr aktuell»; weitere Anfragen, Zusagen und Absagen sind nicht mehr möglich |
| 4 | Eine Absage bleibt bestehen | Die Absage wird gespeichert; dieselbe Anfrage geht nicht erneut an diese Person, auch nicht bei neuen Vorschlägen |
| 5 | Vor der Zusage nur das Nötige | Die angefragte Person sieht Kategorie, Freitext, Postleitzahl und Ort, Distanz, Dringlichkeit und Zeitfenster, aber weder Namen noch Adresse oder Kontaktdaten |
| 6 | Kontaktdaten erst nach der Zusage | Beide Seiten sehen Name, Telefon, E-Mail-Adresse und Adresse der anderen Seite. Bei Betrieben gilt der Betriebsname |
| 7 | Kontaktdaten nur für die Beteiligten | Die Koordination sieht den Stand der Vorschläge, aber keine Kontaktdaten. Nach einem Abbruch werden keine Kontaktdaten mehr ausgeliefert |
| 8 | Nachvollziehbar ohne Personendaten | Anfrage, Zusage und Absage stehen im Protokoll, nur mit Anfrage und festem Text |

## Endpunkte

| Methode | Pfad | Zugriff | Zweck |
|---|---|---|---|
| POST | `/api/anfragen/{id}/vorschlaege/{vorschlagId}/anfragen` | Hilfesuchende (eigene Anfrage) | vorgeschlagene Person anfragen; liefert die aktualisierten Vorschläge |
| GET | `/api/vorschlaege/offen` | Helfende | Anfragen, zu denen die Person angefragt ist und noch nicht geantwortet hat, dringende zuerst |
| POST | `/api/vorschlaege/{id}/annehmen` | Helfende | zusagen; liefert den Einsatz mit den Kontaktdaten der anfragenden Person |
| POST | `/api/vorschlaege/{id}/ablehnen` | Helfende | absagen; Antwort `204` |
| GET | `/api/einsaetze` | Helfende | Anfragen, denen die Person zugesagt hat, mit den Kontaktdaten der anfragenden Person |

Offene Anfrage einer helfenden Person:

```
{ "vorschlagId": "…", "anfrageId": "…", "kategorie": "Nachbarschaftshilfe", "kategorieCode": "nachbarschaftshilfe",
  "freitext": "Hilfe beim Tragen", "plz": "3314", "ort": "Schalunen", "distanzMeter": 0, "prioritaet": 1,
  "zeitfenster": "heute Abend", "bezahlpflichtig": false, "angefragtAm": "…", "erstelltAm": "…" }
```

Nach der Zusage ergänzt die Schnittstelle den Vorschlag für die anfragende Person um `kontakt` mit `name`, `telefon`, `eMail` und `adresse`; vorher und für alle anderen ist `kontakt` leer. Die Anfrage selbst meldet den Zeitpunkt der Zusage in `angenommenAm`.

## Fehler

| Status | Text | Wann |
|---|---|---|
| `404` | Anfrage oder Vorschlag nicht gefunden. | fremde Anfrage oder fremder Vorschlag |
| `404` | Es besteht noch kein Helferprofil. | Helfende ohne Profil |
| `409` | Diese Person wurde bereits angefragt oder hat schon geantwortet. | zweite Anfrage an dieselbe Person |
| `409` | Diese Anfrage wurde bereits vergeben oder abgeschlossen. | Anfrage nach einer Zusage oder nach dem Abschluss |
| `409` | Diese Anfrage wurde bereits von einer anderen Person übernommen. | Zusage, nachdem eine andere Person zugesagt hat |
| `409` | Dieser Vorschlag ist nicht mehr offen. | Antwort nach der eigenen Absage oder ohne Anfrage |

## Protokoll

| Aktion | Detail |
|---|---|
| `Vorschlag.Angefragt` | Rang des angefragten Vorschlags, zum Beispiel «Rang 1» |
| `Vorschlag.Angenommen` | «Kontaktdaten beider Seiten freigegeben» |
| `Vorschlag.Abgelehnt` | ohne Detail |

## Tests

| Ebene | Ort | Inhalt |
|---|---|---|
| Einheitentests | [`VermittlungsregelnTests.cs`](../backend/tests/Soforthilfe.Tests/VermittlungsregelnTests.cs) | offene Anfrage, wer angefragt werden und wer antworten kann, Freigabe der Kontaktdaten |
| Schnittstellentests | [`vermittlung.test.mjs`](../tests/api/vermittlung.test.mjs) | Zugriff, Anfragen, Zusage mit Kontaktdaten beider Seiten, Absage, gleichzeitige Zusagen, fremde Anfragen |
