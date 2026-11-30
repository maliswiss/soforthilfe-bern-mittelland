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

## Suche erweitern

Findet sich niemand, erweitert die anfragende Person die Suche. Der Suchradius verdoppelt sich, höchstens bis 50 km, zum Beispiel bei tiefer Dringlichkeit 5, 10, 20, 40 und 50 km. Der Einsatzradius der Helfenden gilt weiterhin: Wer nur 10 km weit fährt, kommt auch bei 50 km Suchradius nicht für eine Anfrage in 20 km Entfernung in Frage. Neue Vorschläge kommen mit den nächsten Rängen hinten dazu; bestehende Vorschläge bleiben, wer abgesagt hat, wird nicht erneut vorgeschlagen.

Haben alle Angefragten abgesagt und ist niemand mehr anzufragen, erweitert die Schnittstelle die Suche von selbst um eine Stufe. Die anfragende Person sieht danach die neuen Vorschläge und den neuen Radius in `suchradiusKm` der Anfrage.

## Dringend: alle gleichzeitig

Bei dringenden Anliegen fragt die anfragende Person alle Vorschläge auf einmal an, die noch nicht angefragt sind. Alle erhalten die Anfrage zum selben Zeitpunkt. Wer zuerst zusagt, erhält den Einsatz; für alle übrigen ist die Anfrage danach nicht mehr aktuell (Regel 3).

## Antwortfrist und Eskalation

Sagt niemand zu, bleibt die Anfrage an die angefragten Personen offen; die Vermittlung eskaliert in zwei Stufen. Gezählt wird ab der ersten Anfrage an eine helfende Person.

| Dringlichkeit | Antwortfrist | Erinnerung | Koordination |
|---|---|---|---|
| hoch | 5 Minuten | nach 5 Minuten | nach 10 Minuten |
| mittel | 20 Minuten | nach 20 Minuten | nach 40 Minuten |
| tief | 60 Minuten | nach 60 Minuten | nach 120 Minuten |

Nach der Frist erhält die anfragende Person eine Erinnerung: weitere Personen anfragen oder die Suche erweitern. Nach der doppelten Frist geht die Anfrage an die Koordination der Region. Die Anfrage meldet beide Stufen in `erinnertAm` und `anKoordinationAm`; die Koordination sieht sie in der Liste der Anfragen ihrer Region. Eine Zusage bleibt auch danach möglich und beendet die Eskalation.

Die Prüfung läuft im Hintergrund der Schnittstelle, standardmässig alle 30 Sekunden. Sie sucht über alle Regionen und ändert jede Anfrage in ihrer eigenen Region. Jede Stufe wird nur gesetzt, wenn sie noch fehlt und niemand zugesagt hat; so gilt sie genau einmal, auch wenn mehrere Instanzen der Schnittstelle gleichzeitig prüfen.

Fristen und Takt lassen sich im Abschnitt `Vermittlung` von `appsettings.json` oder über die Umgebung einstellen, zum Beispiel `Vermittlung__AntwortfristSekunden__Hoch=300` oder `Vermittlung__PruefintervallSekunden=30`. Werte von null oder kleiner verhindern den Start. Die CI verkürzt die Frist für tiefe Dringlichkeit auf 2 Sekunden und prüft jede Sekunde, damit der Schnittstellentest die Eskalation in Sekunden durchläuft.

## Endpunkte

| Methode | Pfad | Zugriff | Zweck |
|---|---|---|---|
| POST | `/api/anfragen/{id}/vorschlaege/{vorschlagId}/anfragen` | Hilfesuchende (eigene Anfrage) | vorgeschlagene Person anfragen; liefert die aktualisierten Vorschläge |
| POST | `/api/anfragen/{id}/vorschlaege/alle-anfragen` | Hilfesuchende (eigene Anfrage) | «Dringend: alle gleichzeitig»; liefert `angefragt` und `hinweis` |
| POST | `/api/anfragen/{id}/suche-erweitern` | Hilfesuchende (eigene Anfrage) | Suchradius verdoppeln, höchstens 50 km; liefert `suchradiusKm`, `neueVorschlaege` und `hinweis` |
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

Antwort von «Suche erweitern»:

```
{ "suchradiusKm": 20, "neueVorschlaege": 1, "hinweis": "Suche auf 20 km erweitert." }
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
| `409` | Es gibt keine Vorschläge, die noch nicht angefragt sind. Erweitern Sie die Suche. | «alle gleichzeitig», wenn alle schon angefragt sind |
| `409` | Die Suche ist bereits auf 50 km erweitert. | «Suche erweitern» an der Grenze |

## Protokoll

| Aktion | Detail |
|---|---|
| `Vorschlag.Angefragt` | Rang des angefragten Vorschlags, zum Beispiel «Rang 1» |
| `Vorschlag.Angenommen` | «Kontaktdaten beider Seiten freigegeben» |
| `Vorschlag.Abgelehnt` | ohne Detail |
| `Anfrage.SucheErweitert` | Radius vorher und nachher und Anzahl neuer Vorschläge, zum Beispiel «5 km auf 10 km, 1 neuer Vorschlag»; von selbst mit dem Zusatz «automatisch nach Absage aller Angefragten» |
| `Anfrage.AlleAngefragt` | Anzahl, zum Beispiel «3 Personen angefragt» |
| `Anfrage.Erinnerung` | «Antwortfrist ohne Zusage abgelaufen» |
| `Anfrage.AnKoordination` | «Doppelte Antwortfrist ohne Zusage abgelaufen» |

## Tests

| Ebene | Ort | Inhalt |
|---|---|---|
| Einheitentests | [`VermittlungsregelnTests.cs`](../backend/tests/Soforthilfe.Tests/VermittlungsregelnTests.cs) | offene Anfrage, wer angefragt werden und wer antworten kann, Freigabe der Kontaktdaten |
| Einheitentests | [`SucheErweiternTests.cs`](../backend/tests/Soforthilfe.Tests/SucheErweiternTests.cs) | doppelter Radius bis 50 km, Radius einer Anfrage, automatische Erweiterung nach Absage aller Angefragten |
| Einheitentests | [`EskalationTests.cs`](../backend/tests/Soforthilfe.Tests/EskalationTests.cs) | Antwortfrist nach Dringlichkeit, Erinnerung, Koordination, jede Stufe einmal, ungültige Fristen |
| Schnittstellentests | [`vermittlung.test.mjs`](../tests/api/vermittlung.test.mjs) | Zugriff, Anfragen, Zusage mit Kontaktdaten beider Seiten, Absage, gleichzeitige Zusagen, fremde Anfragen |
| Schnittstellentests | [`erweitern.test.mjs`](../tests/api/erweitern.test.mjs) | Suche erweitern bis 50 km mit Einsatzradius, alle gleichzeitig anfragen, automatische Erweiterung |
| Schnittstellentests | [`eskalation.test.mjs`](../tests/api/eskalation.test.mjs) | Erinnerung und Koordination nach kurzer Frist, je einmal protokolliert; keine Eskalation nach einer Zusage und ohne angefragte Person; nur mit `ANTWORTFRIST_SEKUNDEN`, sonst übersprungen |
