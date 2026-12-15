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
  S--)H: Hinweis «neue-anfrage»
  H->>S: offene Anfragen lesen
  S-->>H: Kategorie, Freitext, PLZ und Ort, Distanz, Dringlichkeit, Zeitfenster
  H->>S: zusagen
  S-->>H: Einsatz mit Kontaktdaten der anfragenden Person
  S--)A: Hinweis «zugesagt»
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
| 8 | Kontaktdaten befristet | Nach dem Abschluss bleiben Kontaktdaten und Adresse 7 Tage sichtbar (`kontaktBis`), danach nicht mehr; die Adresse der Anfrage wird gelöscht ([orte-und-standort.md](orte-und-standort.md#schutz-der-standortdaten)) |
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

## Hinweise in Echtzeit

Jeder Schritt meldet sich bei der anderen Seite sofort, ohne dass die Oberfläche nachfragen muss. Die Schnittstelle sendet die Hinweise über eine WebSocket-Verbindung (SignalR) unter `/api/echtzeit`; die Oberfläche hört nur zu und kann über diese Verbindung nichts aufrufen.

| Art | Empfänger | Auslöser |
|---|---|---|
| `neue-anfrage` | angefragte helfende Person | Anfrage an einen Vorschlag, auch bei «alle gleichzeitig» |
| `abgesagt` | anfragende Person | Absage einer angefragten Person |
| `zugesagt` | anfragende Person | Zusage; die Kontaktdaten sind freigegeben |
| `nicht-mehr-offen` | übrige angefragte Helfende | eine andere Person hat zugesagt |
| `suche-erweitert` | anfragende Person | alle Angefragten haben abgesagt, die Suche wurde von selbst erweitert |
| `erinnerung` | anfragende Person | Antwortfrist ohne Zusage abgelaufen |
| `an-koordination` | anfragende Person und Koordination der Region | doppelte Antwortfrist ohne Zusage abgelaufen |
| `unterwegs` | anfragende Person | die zusagende Person ist unterwegs |
| `erledigt` | anfragende Person | die zusagende Person hat den Einsatz abgeschlossen |
| `abgebrochen` | zusagende Person | die anfragende Person hat abgebrochen; angefragte Personen ohne Antwort erhalten `nicht-mehr-offen` |
| `beanstandet` | zusagende Person und Koordination der Region | die anfragende Person hat den gemeldeten Auftragswert beanstandet |
| `bewertet` | zusagende Person | die anfragende Person hat den Einsatz bewertet |

Ein Hinweis enthält nur Art, Anfrage, Vorschlag und Zeitpunkt, keine Namen, Texte oder Kontaktdaten:

```
{ "art": "zugesagt", "anfrageId": "…", "vorschlagId": "…", "zeitpunkt": "…" }
```

Die Oberfläche übersetzt die Art in die Sprache der Person und lädt die Daten danach über die Schnittstelle, mit denselben Berechtigungen wie sonst.

| Nr. | Regel | Umsetzung |
|---|---|---|
| 1 | Nur mit Anmeldung | Verbindung nur mit gültigem Token; ohne Token `401`. Läuft das Token ab, schliesst die Schnittstelle die Verbindung |
| 2 | Nur die eigenen Hinweise | Jede Verbindung gehört zum Konto aus dem Token; die Koordination erhält zusätzlich die Hinweise an die Koordination ihrer Region |
| 3 | Kein Token in der Adresse | Beim Aufbau einer WebSocket-Verbindung kann der Browser keinen Kopf setzen. Die Oberfläche holt darum vorher mit dem Token im Kopf ein Cookie (`POST /api/echtzeit-anmeldung`): nur für `/api/echtzeit`, für JavaScript unlesbar, nur über HTTPS, nicht für fremde Seiten, eine Minute gültig. Adressen erscheinen so ohne Geheimnis in den Protokollen; ein Token in der Adresse gilt nirgends |
| 4 | Nur WebSocket | Jede Verbindung bleibt bei einer Instanz, ohne Zuordnung im Lastverteiler |
| 5 | Ergänzung, kein Ersatz | Gesendet wird erst nach dem Speichern. Ohne offene Verbindung geht der Hinweis verloren, der Stand bleibt über die Schnittstelle abrufbar; ein Fehler beim Senden bricht den Vorgang nicht ab |

Ablauf einer Verbindung im JSON-Protokoll von SignalR: Cookie über `POST /api/echtzeit-anmeldung`, Verbindung zu `wss://…/api/echtzeit`, Handschlag `{"protocol":"json","version":1}`, danach Nachrichten mit `"target": "hinweis"`. Die Oberfläche verwendet dafür den Client von SignalR.

## Status der Anfrage

Nach der Zusage meldet die zusagende Person «unterwegs» und schliesst den Einsatz mit «erledigt» ab; mit «erledigt» gilt der Auftrag als abgeschlossen, ohne weitere Bestätigung. Den Auftragswert meldet dabei die helfende Seite. Die anfragende Person kann ihre Anfrage bis zum Abschluss abbrechen.

```mermaid
stateDiagram-v2
  [*] --> Offen: erfasst
  Offen --> Vorgeschlagen: Vorschläge
  Vorgeschlagen --> Angenommen: erste Zusage
  Angenommen --> Unterwegs: helfende Person
  Angenommen --> Erledigt: helfende Person
  Unterwegs --> Erledigt: helfende Person
  Offen --> Abgebrochen: anfragende Person
  Vorgeschlagen --> Abgebrochen: anfragende Person
  Angenommen --> Abgebrochen: anfragende Person
  Unterwegs --> Abgebrochen: anfragende Person
```

| Nr. | Regel | Umsetzung |
|---|---|---|
| 1 | Jeder Wechsel im Verlauf | Tabelle `Statusverlauf` mit Status, Zeitpunkt und auslösender Seite (`0` Plattform, `1` anfragende Person, `2` helfende Person, `3` Koordination), in derselben Speicherung wie der Wechsel; weitere Vorschläge nach «Suche erweitern» ergeben keinen neuen Eintrag |
| 2 | «Unterwegs» nur durch die zusagende Person | nur nach ihrer Zusage; für alle anderen gilt der Einsatz als nicht vorhanden (`404`) |
| 3 | «Erledigt» mit Auftragswert | nur durch die zusagende Person, nach der Zusage und vor dem Abschluss; bei kostenpflichtigen Kategorien Auftragswert in Franken als Pflicht, 0 bis 100 000, auf Rappen gerundet, 0 ohne Verrechnung; bei kostenlosen Kategorien kein Auftragswert (gespeichert als 0); zählt als Einsatz im Helferprofil; danach kein weiterer Wechsel, der Chat ist nur noch lesbar |
| 4 | Abbruch bis zum Abschluss | Vorschläge ohne Antwort werden «nicht mehr aktuell», niemand kann mehr zusagen; nach dem Abbruch keine Kontaktdaten mehr |
| 5 | Gleichzeitige Wechsel | jeder Wechsel ist bedingt auf den gelesenen Status; der zweite erhält `409` |
| 6 | Verlauf ohne Personen | nur Status, Zeitpunkt und Seite; lesen dürfen die anfragende Person und die Koordination der Region |

Verlauf einer Anfrage:

```
[ { "status": 1, "zeitpunkt": "…", "ausloeser": 1 }, { "status": 2, "zeitpunkt": "…", "ausloeser": 0 },
  { "status": 3, "zeitpunkt": "…", "ausloeser": 2 }, { "status": 4, "zeitpunkt": "…", "ausloeser": 2 } ]
```

## Abschluss und Vermittlungsgebühr

Mit «erledigt» berechnet die Schnittstelle aus dem gemeldeten Auftragswert die Vermittlungsgebühr (Erlösmodell: Provision je bezahltem Einsatz). Die Gebühr betrifft nur die helfende Seite; die anfragende Person sieht den Auftragswert, nicht die Gebühr. Die Zahlungsabwicklung gehört nicht zur Plattform.

| Nr. | Regel | Umsetzung |
|---|---|---|
| 1 | Satz einstellbar | `Abrechnung:GebuehrensatzProzent`, ohne Eintrag 10 Prozent; über die Umgebung zum Beispiel `Abrechnung__GebuehrensatzProzent=10`; ein Satz unter 0 oder über 100 verhindert den Start |
| 2 | Nur kostenpflichtige Kategorien | kostenlose Kategorien ohne Gebühr und ohne Satz; ein Auftragswert von 0 ergibt eine Gebühr von 0 |
| 3 | Kaufmännisch auf Rappen gerundet | Satz mal Auftragswert: CHF 180.56 bei 10 Prozent ergibt CHF 18.06 |
| 4 | Satz zum Zeitpunkt des Abschlusses | Gebühr und Satz werden mit dem Abschluss gespeichert; ein später geänderter Satz gilt nur für neue Abschlüsse |
| 5 | Vorschau vor dem Abschluss | solange «erledigt» möglich ist, meldet der Einsatz bei kostenpflichtigen Kategorien den heute gültigen Satz |

Einsatz nach dem Abschluss (Auszug aus `GET /api/einsaetze`):

```
{ "anfrageId": "…", "status": 5, "bezahlpflichtig": true, "erledigtAm": "…", "auftragswert": 180.56,
  "vermittlungsgebuehr": 18.06, "gebuehrensatz": 10 }
```

## Beanstandung und Bewertung

Nach dem Abschluss meldet sich die anfragende Person zurück: Sie kann den gemeldeten Auftragswert beanstanden und den Einsatz bewerten. Der Einsatz bleibt dabei abgeschlossen; eine Beanstandung klärt die Koordination mit beiden Seiten. Die Bewertung fliesst über den Durchschnitt im Helferprofil in das [Smart-Matching](matching.md) ein.

| Nr. | Regel | Umsetzung |
|---|---|---|
| 1 | Nur die anfragende Person, nur nach dem Abschluss | eigene Anfrage im Status «erledigt»; fremde Anfragen gelten als nicht vorhanden (`404`) |
| 2 | Beanstandung des gemeldeten Auftragswerts | nur bei kostenpflichtigen Kategorien, höchstens einmal; Grund in eigenen Worten, 5 bis 500 Zeichen; gesetzt in einem bedingten Schritt, bei zwei gleichzeitigen gilt die erste |
| 3 | Gebühr bleibt bis zur Klärung | Auftragswert und Vermittlungsgebühr bleiben gespeichert; die Beanstandung ist mit Zeitpunkt und Grund an der Anfrage sichtbar, für die anfragende und die zusagende Person und die Koordination der Region; die Koordination markiert sie nach der Klärung als geklärt ([koordination.md](koordination.md#beanstandung-klären)) |
| 4 | Bewertung mit 1 bis 5 Sternen | höchstens eine je Anfrage, auch bei kostenlosen Kategorien; Anmerkung freiwillig, höchstens 500 Zeichen; der eindeutige Index auf der Anfrage verhindert eine zweite |
| 5 | Durchschnitt im Helferprofil | Bewertung und neuer Durchschnitt in derselben Transaktion; der Durchschnitt wird in einem Schritt aus den Werten der Zeile berechnet, so zählen auch gleichzeitige Bewertungen anderer Anfragen |
| 6 | Hinweis an die zusagende Person | `beanstandet` oder `bewertet` in Echtzeit, erst nach dem Speichern; `beanstandet` auch an die Koordination der Region |
| 7 | Protokoll ohne Grund und Anmerkung | nur der gemeldete Betrag oder die Sterne |

In der Oberfläche meldet die helfende Person den Abschluss in «Helfen» mit «Erledigt»: bei kostenpflichtigen Kategorien mit Auftragswert (auch mit Komma, zum Beispiel «180,50») und Vorschau der Vermittlungsgebühr, bei kostenlosen ohne Betrag. Die anfragende Person sieht auf der Seite ihrer Anfrage den gemeldeten Betrag, ohne die Gebühr, und kann ihn mit Grund beanstanden; darunter bewertet sie den Einsatz mit 1 bis 5 Sternen (Optionsfelder, mit der Tastatur bedienbar) und einer freiwilligen Anmerkung. Hinweise, Beanstandung und Bewertung erscheinen auf beiden Seiten ohne Neuladen.

Anfrage nach Beanstandung und Bewertung (Auszug aus `GET /api/anfragen/{id}`):

```
{ "status": 5, "auftragswert": 215.50, "beanstandetAm": "…", "beanstandungsgrund": "Vereinbart waren CHF 150.",
  "beanstandungGeklaertAm": null, "bewertungSterne": 4, "bewertungText": "Pünktlich und freundlich." }
```

## Endpunkte

| Methode | Pfad | Zugriff | Zweck |
|---|---|---|---|
| POST | `/api/anfragen/{id}/vorschlaege/{vorschlagId}/anfragen` | Hilfesuchende (eigene Anfrage) | vorgeschlagene Person anfragen; liefert die aktualisierten Vorschläge |
| POST | `/api/anfragen/{id}/vorschlaege/alle-anfragen` | Hilfesuchende (eigene Anfrage) | «Dringend: alle gleichzeitig»; liefert `angefragt` und `hinweis` |
| POST | `/api/anfragen/{id}/suche-erweitern` | Hilfesuchende (eigene Anfrage) | Suchradius verdoppeln, höchstens 50 km; liefert `suchradiusKm`, `neueVorschlaege` und `hinweis` |
| GET | `/api/vorschlaege/offen` | Helfende | Anfragen, zu denen die Person angefragt ist und noch nicht geantwortet hat, dringende zuerst |
| POST | `/api/vorschlaege/{id}/annehmen` | Helfende | zusagen; liefert den Einsatz mit den Kontaktdaten der anfragenden Person |
| POST | `/api/vorschlaege/{id}/ablehnen` | Helfende | absagen; Antwort `204` |
| GET | `/api/einsaetze` | Helfende | Anfragen, denen die Person zugesagt hat, mit den Kontaktdaten der anfragenden Person bis `kontaktBis`, nach dem Abschluss mit Auftragswert und Vermittlungsgebühr |
| POST | `/api/einsaetze/{anfrageId}/unterwegs` | Helfende (eigene Zusage) | «unterwegs» melden; Antwort `204` |
| POST | `/api/einsaetze/{anfrageId}/erledigt` | Helfende (eigene Zusage) | abschliessen mit `{ "auftragswert": 180.00 }`, bei kostenlosen Kategorien ohne Wert; berechnet die Vermittlungsgebühr; Antwort `204` |
| POST | `/api/anfragen/{id}/abbrechen` | Hilfesuchende (eigene Anfrage) | Anfrage abbrechen; Antwort `204` |
| POST | `/api/anfragen/{id}/beanstandung` | Hilfesuchende (eigene Anfrage) | gemeldeten Auftragswert beanstanden mit `{ "grund": "Vereinbart waren CHF 150." }`; Antwort `204` |
| POST | `/api/anfragen/{id}/bewertung` | Hilfesuchende (eigene Anfrage) | Einsatz bewerten mit `{ "sterne": 4, "text": "Pünktlich und freundlich." }`; Antwort `204` |
| GET | `/api/anfragen/{id}/verlauf` | Hilfesuchende (eigene Anfrage), Koordination, Mandantenadministration, Plattformbetrieb | Statusverlauf, älteste Einträge zuerst |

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

Nach der Zusage ergänzt die Schnittstelle den Vorschlag für die anfragende Person um `kontakt` mit `name`, `telefon`, `eMail` und `adresse`; vorher und für alle anderen ist `kontakt` leer. Die Oberfläche zeigt die Telefonnummer gegliedert, zum Beispiel «031 555 02 02», und verlinkt sie zum Anrufen auf dem Telefon (`tel:`). Die Anfrage selbst meldet den Zeitpunkt der Zusage in `angenommenAm`.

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
| `404` | Einsatz nicht gefunden. | «unterwegs» ohne eigene Zusage |
| `409` | Unterwegs ist nur nach der Zusage und vor dem Abschluss möglich. | «unterwegs» zum zweiten Mal oder nach einem Abbruch |
| `409` | Erledigt ist nur nach der Zusage und vor dem Abschluss möglich. | «erledigt» zum zweiten Mal oder nach einem Abbruch |
| `400` | Bitte erfassen Sie den Auftragswert in Franken. Wurde nichts verrechnet, tragen Sie 0 ein. | kostenpflichtige Kategorie ohne Auftragswert, Feld `auftragswert` |
| `400` | Der Auftragswert muss zwischen 0 und 100 000 Franken liegen. | Auftragswert ausserhalb des Bereichs |
| `400` | Für eine kostenlose Kategorie wird kein Auftragswert erfasst. | Auftragswert in einer kostenlosen Kategorie |
| `409` | Diese Anfrage kann nicht mehr abgebrochen werden. | Abbruch nach dem Abschluss oder zum zweiten Mal |
| `409` | Beanstanden lässt sich nur ein gemeldeter Auftragswert. | Beanstandung vor dem Abschluss oder in einer kostenlosen Kategorie |
| `409` | Dieser Auftragswert wurde bereits beanstandet. | zweite Beanstandung |
| `400` | Bitte beschreiben Sie in 5 bis 500 Zeichen, was am Betrag nicht stimmt. | Grund fehlt, zu kurz oder zu lang, Feld `grund` |
| `409` | Eine Bewertung ist erst nach dem Abschluss möglich. | Bewertung vor dem Abschluss |
| `409` | Diese Anfrage wurde bereits bewertet. | zweite Bewertung |
| `400` | Bitte vergeben Sie 1 bis 5 Sterne. | Sterne fehlen oder ausserhalb von 1 bis 5, Feld `sterne` |
| `400` | Die Anmerkung darf höchstens 500 Zeichen lang sein. | Anmerkung zu lang, Feld `text` |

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
| `Anfrage.Unterwegs` | ohne Detail |
| `Anfrage.Erledigt` | «Auftragswert CHF 180.56, Vermittlungsgebühr CHF 18.06 (10 %)» oder «kostenlose Kategorie»; Beträge immer mit Punkt, unabhängig von der Sprache des Servers |
| `Anfrage.Beanstandet` | «Auftragswert CHF 215.50», ohne Grund |
| `Anfrage.Bewertet` | «4 Sterne», ohne Anmerkung |
| `Anfrage.Abgebrochen` | «vor der Zusage» oder «nach der Zusage» |

## Tests

| Ebene | Ort | Inhalt |
|---|---|---|
| Einheitentests | [`VermittlungsregelnTests.cs`](../backend/tests/Soforthilfe.Tests/VermittlungsregelnTests.cs) | offene Anfrage, wer angefragt werden und wer antworten kann, Freigabe der Kontaktdaten |
| Einheitentests | [`SucheErweiternTests.cs`](../backend/tests/Soforthilfe.Tests/SucheErweiternTests.cs) | doppelter Radius bis 50 km, Radius einer Anfrage, automatische Erweiterung nach Absage aller Angefragten |
| Einheitentests | [`EskalationTests.cs`](../backend/tests/Soforthilfe.Tests/EskalationTests.cs) | Antwortfrist nach Dringlichkeit, Erinnerung, Koordination, jede Stufe einmal, ungültige Fristen |
| Einheitentests | [`AbschlussregelnTests.cs`](../backend/tests/Soforthilfe.Tests/AbschlussregelnTests.cs) | «erledigt» nach der Zusage, Auftragswert gerundet, Pflicht, Bereich, kostenlose Kategorien; Vermittlungsgebühr gerundet, Satz von 10 Prozent ohne Eintrag, ungültiger Satz |
| Einheitentests | [`RueckmeldungsregelnTests.cs`](../backend/tests/Soforthilfe.Tests/RueckmeldungsregelnTests.cs) | Beanstandung und Bewertung nur nach dem Abschluss, Beanstandung nur kostenpflichtig, Grund, Sterne, Anmerkung, neuer Durchschnitt |
| Einheitentests | [`StatusregelnTests.cs`](../backend/tests/Soforthilfe.Tests/StatusregelnTests.cs) | «unterwegs» nur nach der Zusage, Abbruch bis zum Abschluss, Verlauf ohne doppelte Einträge |
| Einheitentests | [`HinweisTests.cs`](../backend/tests/Soforthilfe.Tests/HinweisTests.cs) | feste, eindeutige Arten der Hinweise, keine Personendaten im Hinweis |
| Schnittstellentests | [`vermittlung.test.mjs`](../tests/api/vermittlung.test.mjs) | Zugriff, Anfragen, Zusage mit Kontaktdaten beider Seiten, Absage, gleichzeitige Zusagen, fremde Anfragen |
| Schnittstellentests | [`erweitern.test.mjs`](../tests/api/erweitern.test.mjs) | Suche erweitern bis 50 km mit Einsatzradius, alle gleichzeitig anfragen, automatische Erweiterung |
| Schnittstellentests | [`eskalation.test.mjs`](../tests/api/eskalation.test.mjs) | Erinnerung und Koordination nach kurzer Frist, je einmal protokolliert; keine Eskalation nach einer Zusage und ohne angefragte Person; nur mit `ANTWORTFRIST_SEKUNDEN`, sonst übersprungen |
| Schnittstellentests | [`echtzeit.test.mjs`](../tests/api/echtzeit.test.mjs) | Verbindung nur mit gültigem Cookie und nur über WebSocket, Merkmale des Cookies, kein Token in der Adresse; Hinweise zu Anfrage, Absage und Zusage nur an die Beteiligten; Erinnerung und Koordination nach kurzer Frist; Hinweise zu Unterwegs, Erledigt und Abbruch |
| Schnittstellentests | [`bewertung.test.mjs`](../tests/api/bewertung.test.mjs) | Zugriff; nichts vor dem Abschluss; Beanstandung einmal mit Grund, sichtbar für beide Seiten, mit Hinweis und Protokoll ohne Grund; Bewertung einmal mit 1 bis 5 Sternen, Durchschnitt im Profil und in neuen Vorschlägen; kostenlose Kategorie nur mit Bewertung |
| Schnittstellentests | [`status.test.mjs`](../tests/api/status.test.mjs) | Zugriff; Verlauf von offen bis unterwegs; «unterwegs» nur durch die zusagende Person; Abbruch vor und nach der Zusage; «erledigt» mit Auftragswert und Vermittlungsgebühr, Satz für die Vorschau, Gebühr nur für die helfende Seite, danach kein weiterer Wechsel; kostenlose Kategorie ohne Auftragswert und ohne Gebühr |
| Oberflächentests | [`vermittlung.spec.mjs`](../tests/oberflaeche/vermittlung.spec.mjs) | Betrieb anfragen, Anfrage und Hinweis bei der helfenden Person ohne Neuladen, Zusage, Hinweis und Kontaktdaten mit gegliederter Telefonnummer bei der anfragenden Person ohne Neuladen; Echtzeit ohne Token in der Adresse; «Ich bin unterwegs» mit Hinweis, neuem Stand und Eintrag im Verlauf |
| Oberflächentests | [`abschluss.spec.mjs`](../tests/oberflaeche/abschluss.spec.mjs) | «Erledigt» mit Auftragswert und Vorschau der Gebühr, Pflicht des Betrags; Betrag ohne Gebühr bei der anfragenden Person ohne Neuladen; Beanstandung mit zu kurzem und gültigem Grund; Bewertung mit Pflicht der Sterne, vier Sternen und Anmerkung; Hinweise, Beanstandung und Bewertung beim Betrieb ohne Neuladen |
