# Datenschutzkonzept

Die Plattform bearbeitet nur die Daten, die sie für die Vermittlung braucht, zeigt sie nur den Personen, die sie für ihre Aufgabe brauchen, und bewahrt sie nur so lange auf, wie sie gebraucht werden. Grundlage ist das Datenschutzgesetz (DSG, in Kraft seit 1. September 2023). Dieses Dokument beschreibt Datenkategorien, Zwecke, Zugriff, Fristen, Rechte und technische Schutzmassnahmen. Für Nutzende fasst die [Datenschutzerklärung](#datenschutzerklärung) dasselbe auf Deutsch und Französisch zusammen.

## Grundsätze

| Grundsatz | Umsetzung |
|---|---|
| Datensparsamkeit | Telefonnummer und Adresse sind für Hilfesuchende freiwillig; keine Ausweisdokumente für die Verifizierung ([verifizierung.md](verifizierung.md)); der Standort im Browser wird in Postleitzahl und Ort umgewandelt und nicht gespeichert ([orte-und-standort.md](orte-und-standort.md)) |
| Zweckbindung | jede Datenkategorie hat einen Zweck (Tabelle unten); keine Werbung, kein Verkauf, keine Weitergabe an Dritte |
| Gestaffelte Preisgabe | ohne Anmeldung keine Namen, vor der Zusage keine Adresse und keine Kontaktdaten, nach der Zusage nur für die beiden Beteiligten ([orte-und-standort.md](orte-und-standort.md#schutz-der-standortdaten), [vermittlung.md](vermittlung.md)) |
| Befristung | Fristen je Datenart, automatische Bereinigung jede Stunde ([Aufbewahrungsfristen](#aufbewahrungsfristen)) |
| Bearbeitung im eigenen Betrieb | Verständniskette mit Regeln, eigenem Lernverfahren und lokalem Sprachmodell; das Ortschaftenverzeichnis liegt als Datei bei; kein Aufruf externer Dienste mit Personendaten ([verstaendniskette.md](verstaendniskette.md)); Alarme an den Betrieb per Telegram enthalten nur Name und Text der Alarmregel ([betrieb.md](betrieb.md#alarmierung-per-telegram)) |
| Trennung | Rollen und Regionen trennen die Daten in der Datenbank selbst ([anmeldung-und-rollen.md](anmeldung-und-rollen.md), [mandanten.md](mandanten.md)) |
| Transparenz | Datenschutzerklärung in der Oberfläche, Auskunft und Löschung durch die Person selbst |

## Datenkategorien

| Kategorie | Daten | Herkunft | Zweck |
|---|---|---|---|
| Konto | Name, E-Mail-Adresse, Rolle, Region, Passwort als Hash; Telefonnummer (für Hilfesuchende freiwillig) | Registrierung | Anmeldung, Kontakt nach der Zusage, Benachrichtigung per E-Mail |
| Anfrage | Kategorie oder Freitext, Postleitzahl und Ort, Dringlichkeit, Weg der Einordnung; freiwillig genaue Adresse und Zeitfenster | Erfassung durch die hilfesuchende Person | Vermittlung, Einsatz vor Ort |
| Helferprofil | Name oder Betriebsname, Beschreibung, Postleitzahl und Ort mit Punkt der Postleitzahl, Fähigkeiten, Einsatzradius, Preisangaben, Einsatzbereitschaft; bei Betrieben auf Wunsch die Adresse | helfende Person | Vorschläge und Preisangaben |
| Nachweise | UID-Nummer, Handelsregister, bestätigte Telefonnummer oder E-Mail-Adresse, Referenz; Entscheid der Koordination | helfende Person, Koordination | Verifizierung |
| Vorschläge | Rang, Punktzahl, Teilpunkte und Begründung, Zeitpunkte der Anfrage und Antwort | Matching | nachvollziehbare Vorschläge, Ablauf der Vermittlung |
| Chat | Nachrichten zwischen den beiden Beteiligten einer Anfrage | Beteiligte | Absprache zum Einsatz ([chat.md](chat.md)) |
| Abschluss | Auftragswert, Vermittlungsgebühr, Grund einer Beanstandung, Bewertung mit Sternen und Text | Beteiligte | Abrechnung, Klärung, Reihenfolge der Vorschläge |
| Sperre | Grund und Zeitpunkt der Sperre eines Helferprofils | Koordination | Schutz vor Missbrauch ([koordination.md](koordination.md)) |
| Protokoll | Vorgang, Objekt, Kennung und fester Text, ohne Namen, Adressen und Eingaben | Plattform | Nachvollziehbarkeit, Sicherheit |
| Auswertung | Anzahl, Beträge und Gebühren je Kategorie und Region, ohne Daten der anfragenden Personen | Plattform | Bericht der Koordination und des Plattformbetriebs ([auswertung.md](auswertung.md)) |

## Zugriff

Die Matrix je Schnittstelle steht in [anmeldung-und-rollen.md](anmeldung-und-rollen.md); hier je Datenart. Jede Rolle der Region sieht nur Daten ihrer Region; der Plattformbetrieb ist an keine Region gebunden.

| Daten | Sichtbar für | Nicht sichtbar für |
|---|---|---|
| Anfrage vor der Zusage | anfragende Person; angefragte Helfende nur Postleitzahl, Ort, Kategorie, Text, Zeitfenster und Dringlichkeit; Koordination, Mandantenadministration und Plattformbetrieb ohne Adresse | nicht angefragte Helfende |
| Genaue Adresse der Anfrage | anfragende Person; die zusagende Person bis 7 Tage nach dem Abschluss | Koordination, Mandantenadministration, Plattformbetrieb, alle übrigen Helfenden |
| Kontaktdaten beider Seiten | die beiden Beteiligten nach der Zusage bis 7 Tage nach dem Abschluss; die Koordination der Region Name und Telefonnummer nur, wenn sie einen Fall klären muss: bei einer an sie weitergeleiteten Anfrage und bei einer Beanstandung | alle übrigen; E-Mail-Adresse und Adresse auch nicht für die Koordination |
| Vorschläge und Vorschau | angemeldet mit Name, Begründung, Bewertung, Distanz und Preisen; ohne Anmeldung ohne Namen, nur Art (Betrieb oder Privatperson), Begründung und Preise | Telefonnummern vor der Zusage, für alle |
| Chat | die beiden Beteiligten | Koordination, Mandantenadministration, Plattformbetrieb |
| Konten der Region | Koordination, Mandantenadministration; Plattformbetrieb für alle Regionen | Hilfesuchende, Helfende |
| Helferprofile und Nachweise | die helfende Person; die Koordination der Region für Freigabe und Sperre | übrige Rollen |
| Auftragswert und Gebühr | die Beteiligten; Koordination der Region und Plattformbetrieb in der Auswertung | Helfende anderer Einsätze |
| Protokoll | Koordination und Mandantenadministration der Region, Plattformbetrieb | Hilfesuchende, Helfende |

## Aufbewahrungsfristen

| Daten | Frist | Danach |
|---|---|---|
| Genaue Adresse der Anfrage und Kontaktdaten der Gegenseite | 7 Tage nach dem Abschluss; nach Abbruch oder Notfall-Stopp sofort | Kontaktdaten nicht mehr sichtbar, Adresse gelöscht; Postleitzahl und Ort bleiben |
| Text, Zeitfenster und Grund einer Beanstandung, Chat und Vorschläge | 90 Tage nach dem Abschluss, bei Abbruch oder Notfall-Stopp nach der Erfassung | gelöscht; Kategorie, Ort, Ablauf und Beträge bleiben |
| Abgelehnte Nachweise | 90 Tage nach dem Entscheid | gelöscht; offene und freigegebene Nachweise bleiben, solange das Helferprofil besteht |
| Protokoll sicherheitsrelevanter Vorgänge | 365 Tage | gelöscht; das Protokoll enthält keine Personendaten |
| Beendete Anfrage mit Auftragswert und Vermittlungsgebühr, ohne Personendaten | 10 Jahre nach dem Abschluss | die Anfrage wird mit Verlauf und Bewertung gelöscht |
| Konto, Helferprofil, Nachweise und Bewertungen | solange das Konto besteht | Löschung auf eigenen Wunsch ([anmeldung-und-rollen.md](anmeldung-und-rollen.md#auskunft-und-löschung)) |
| Tägliche Sicherung der ganzen Datenbank | 7 Tage | die Sicherung wird gelöscht; gelöschte oder bereinigte Daten verschwinden damit spätestens 7 Tage später auch aus den Sicherungen ([betrieb.md](betrieb.md#sicherung)) |

| Entscheid | Begründung |
|---|---|
| 7 Tage für Adresse und Kontaktdaten | genug für Rückfragen nach dem Einsatz; danach braucht niemand mehr die genaue Adresse |
| 90 Tage für Texte und Chat | Zeit für Beanstandungen und ihre Klärung durch die Koordination |
| 365 Tage für das Protokoll | genug, um Vorfälle nachzuvollziehen (OWASP A09, Protokollierung und Alarmierung); das Protokoll enthält keine Personendaten |
| 10 Jahre für Auftragswert und Gebühr | wie Geschäftsbücher und Buchungsbelege (Art. 958f OR); nur Beträge, Kategorie, Ort und Ablauf, ohne Bezug zu einer Person |
| 7 Tage für Sicherungen | genug, um nach einer Störung einen Stand der letzten Woche wiederherzustellen; die Sicherungen bleiben auf dem eigenen Rechner und sind nur für ihren Eigentümer lesbar |
| Zeile leeren statt löschen | die Anfrage bleibt für Verlauf und Auswertung erhalten, ohne die Inhalte, deren Frist abgelaufen ist |

Die Seite Datenschutz der Oberfläche (`/datenschutz`) liest die Fristen über `GET /api/aufbewahrung/fristen` und nennt damit immer die eingestellten Werte.

## Bereinigung

Die Bereinigung läuft im Hintergrund jede Stunde, der erste Durchgang eine Stunde nach dem Start, damit Start, Migrationen und Testdaten ungestört bleiben. Der Plattformbetrieb kann sie mit `POST /api/aufbewahrung/bereinigung` sofort starten; die Antwort nennt die Anzahl je Datenart.

| Schritt | Umsetzung |
|---|---|
| Je Region | gelöscht wird in der Region der Daten, damit der Datenzugriff jede Zeile der Region zuordnet ([mandanten.md](mandanten.md)); Protokolleinträge ohne Region löscht ein eigener Schritt über alle Regionen |
| Bedingt | jede Löschung ist ein bedingter Befehl in der Datenbank; laufen zwei Instanzen gleichzeitig, löscht jede nur, was noch übrig ist |
| Protokoll | `Bereinigung.Ausgefuehrt` je Region mit Anzahlen, zum Beispiel «Adressen: 1, Inhalte: 1, Nachrichten: 1», nie mit Inhalten; ohne Löschung kein Eintrag |
| Fehler | ein Fehler beendet die Bereinigung nicht; der nächste Durchgang versucht es erneut |

## Einstellungen

| Einstellung | Standard | Wirkung |
|---|---|---|
| `Aufbewahrung__AdresseTage` | 7 | Adresse und Kontaktdaten nach dem Abschluss; mindestens 1 |
| `Aufbewahrung__InhaltTage` | 90 | Text, Chat und Vorschläge beendeter Anfragen; mindestens so lange wie die Adresse |
| `Aufbewahrung__NachweisTage` | 90 | abgelehnte Nachweise |
| `Aufbewahrung__ProtokollTage` | 365 | Protokoll |
| `Aufbewahrung__AbrechnungJahre` | 10 | beendete Anfragen ohne Personendaten |
| `Aufbewahrung__PruefintervallMinuten` | 60 | Takt der Bereinigung |

Ungültige Werte verhindern den Start der Schnittstelle. Die Texte der Oberfläche zur Adresse nennen 7 Tage; wird diese Frist geändert, sind sie in den Sprachdateien anzupassen.

## Rechte der betroffenen Personen

| Recht | Umsetzung |
|---|---|
| Information | Datenschutzerklärung unter `/datenschutz`, auf Deutsch und Französisch |
| Auskunft und Herausgabe | Seite «Meine Daten» und `GET /api/konten/ich/daten` mit allen eigenen Angaben als JSON zum Herunterladen, nie mit Angaben der Gegenseite ([anmeldung-und-rollen.md](anmeldung-und-rollen.md#auskunft-und-löschung)) |
| Berichtigung | Helferprofil durch die Person selbst; übrige Angaben über den Support |
| Löschung | Konto selbst löschen nach Bestätigung mit dem Passwort; offene Anfragen werden gelöscht, abgeschlossene bleiben ohne Personendaten; ein laufender Einsatz verhindert die Löschung |
| Fragen und Einwände | Support-Adresse in der Datenschutzerklärung; Hinweis auf den EDÖB |

## Technische und organisatorische Massnahmen

| Massnahme | Umsetzung |
|---|---|
| Verschlüsselte Verbindung | nur HTTPS über Traefik, Umleitung von HTTP, HSTS ([containerplattform.md](containerplattform.md)) |
| Sicherheitsköpfe | `Content-Security-Policy` nur für den eigenen Ursprung, `Permissions-Policy` mit Standort nur für die eigene Seite |
| Passwörter | Hash mit dem `PasswordHasher` von ASP.NET Core; gleiche Meldung bei unbekannter Adresse und falschem Passwort; Anmeldeschutz nach 5 Fehlversuchen |
| Sitzung | JWT 60 Minuten gültig; ein gelöschtes Konto wird bei jeder Anfrage abgewiesen; für die Echtzeit ein Cookie mit `HttpOnly`, `Secure`, `SameSite=Strict`, 1 Minute gültig |
| Trennung der Regionen | globale Abfragefilter in der Datenbank; eine fremde Anfrage gilt als nicht vorhanden ([mandanten.md](mandanten.md)) |
| Protokoll ohne Personendaten | nur Vorgang, Kennung und feste Texte oder Anzahlen, nie Eingaben wie Text, Grund oder Bewertung |
| Kennzahlen ohne Personendaten | Prometheus zählt nur Vorgänge mit festen Merkmalen (Weg, Dringlichkeit, Quelle); `/metrics` nur im internen Netz ([betrieb.md](betrieb.md#kennzahlen-der-schnittstelle)) |
| Befristung | automatische Bereinigung jede Stunde ([Bereinigung](#bereinigung)) |
| Geheimnisse | Gitleaks in der CI und vor jedem Commit, Push-Schutz von GitHub; Zugangsdaten nur in der `.env`, nie im Repository |
| Testdaten | nur erfundene Personen mit Adressen auf `beispiel.invalid`, von der CI geprüft ([testdaten.md](testdaten.md)) |
| Prüfung | automatische Tests bei jedem Push ([Tests](#tests)) |

## Datenschutzerklärung

Die Seite `/datenschutz` ([`DatenschutzView.vue`](../frontend/src/views/DatenschutzView.vue)) enthält die Grundsätze in Kürze, die verantwortliche Stelle, Daten, Zwecke, Empfänger, Speicherung im Browser, die Fristen aus `GET /api/aufbewahrung/fristen`, die Rechte und die Schutzmassnahmen. Die Texte stehen unter `datenschutz` in den Sprachdateien ([mehrsprachigkeit.md](mehrsprachigkeit.md)); die Angaben zur Betreiberin kommen aus dem Impressum und sind Platzhalter, solange die Plattform nicht im Betrieb ist. Ändert sich eine Bearbeitung, werden dieses Konzept und die Erklärung im selben Commit nachgeführt.

## Tests

Jeder Kontrollpunkt des Konzepts ist mit automatischen Tests belegt, die bei jedem Push in der CI laufen.

| Kontrollpunkt | Tests |
|---|---|
| Ohne Anmeldung keine Namen und Kontaktdaten; öffentliche Schnittstellen ohne Personendaten | [`vorschau.test.mjs`](../tests/api/vorschau.test.mjs), [`datenschutz.test.mjs`](../tests/api/datenschutz.test.mjs) |
| Vor der Zusage keine Adresse, keinen Namen und keine Kontaktdaten der anfragenden Person | [`vermittlung.test.mjs`](../tests/api/vermittlung.test.mjs), [`standortschutz.test.mjs`](../tests/api/standortschutz.test.mjs) |
| Nach der Zusage Kontaktdaten nur für die beiden Beteiligten, nach dem Abschluss noch 7 Tage, nach einem Abbruch keine | [`vermittlung.test.mjs`](../tests/api/vermittlung.test.mjs), [`standortschutz.test.mjs`](../tests/api/standortschutz.test.mjs), [`standortschutz.spec.mjs`](../tests/oberflaeche/standortschutz.spec.mjs) |
| Genaue Adresse nur für die anfragende Person und die zusagende Person, nicht für Koordination, Mandantenadministration und Plattformbetrieb | [`datenschutz.test.mjs`](../tests/api/datenschutz.test.mjs), [`standortschutz.test.mjs`](../tests/api/standortschutz.test.mjs) |
| Trennung der Regionen | [`mandantentrennung.test.mjs`](../tests/api/mandantentrennung.test.mjs), [`rollen.test.mjs`](../tests/api/rollen.test.mjs) |
| Auskunft mit allen eigenen Angaben, ohne Angaben der Gegenseite | [`auskunft.test.mjs`](../tests/api/auskunft.test.mjs), [`meinedaten.spec.mjs`](../tests/oberflaeche/meinedaten.spec.mjs) |
| Löschung nach Bestätigung; abgeschlossene Einsätze ohne Personendaten; altes Token ungültig | [`auskunft.test.mjs`](../tests/api/auskunft.test.mjs), [`LoeschregelnTests.cs`](../backend/tests/Soforthilfe.Tests/LoeschregelnTests.cs), [`meinedaten.spec.mjs`](../tests/oberflaeche/meinedaten.spec.mjs) |
| Fristen und Bereinigung | [`AufbewahrungsregelnTests.cs`](../backend/tests/Soforthilfe.Tests/AufbewahrungsregelnTests.cs), [`aufbewahrung.test.mjs`](../tests/api/aufbewahrung.test.mjs), [`standortschutz.test.mjs`](../tests/api/standortschutz.test.mjs) |
| Protokoll ohne Personendaten über einen ganzen Ablauf, vom Erfassen bis zur Löschung | [`datenschutz.test.mjs`](../tests/api/datenschutz.test.mjs), [`protokoll.test.mjs`](../tests/api/protokoll.test.mjs) |
| Zwischen den Instanzen der Schnittstelle nur Kennungen, keine Namen und keine Texte; fremde Inhalte verworfen | [`EchtzeitkanalTests.cs`](../backend/tests/Soforthilfe.Tests/EchtzeitkanalTests.cs), [`instanzen.test.mjs`](../tests/api/instanzen.test.mjs) |
| Kennzahlen ohne E-Mail-Adressen, Freitext, Orte und Kennungen, nur Merkmale mit festen Werten | [`kennzahlen.test.mjs`](../tests/api/kennzahlen.test.mjs) |
| Datenschutzerklärung auf Deutsch und Französisch mit Fristen aus der Schnittstelle | [`datenschutz.spec.mjs`](../tests/oberflaeche/datenschutz.spec.mjs), [`standortschutz.spec.mjs`](../tests/oberflaeche/standortschutz.spec.mjs) |

| Test | Prüft |
|---|---|
| Einheitentests [`AufbewahrungsregelnTests.cs`](../backend/tests/Soforthilfe.Tests/AufbewahrungsregelnTests.cs) | jede Frist an ihrer Grenze, nur beendete Anfragen, Bezugszeitpunkt ohne Abschluss, nur abgelehnte Nachweise, Standardwerte, ungültige Einstellungen, Text für das Protokoll |
| Schnittstellentests [`aufbewahrung.test.mjs`](../tests/api/aufbewahrung.test.mjs) | Fristen öffentlich; abgeschlossene Anfrage der Testdaten ohne Text, Zeitfenster, Adresse und Chat, Ort und Kategorie bleiben; abgelehnter Nachweis gelöscht, offener bleibt; kein Protokolleintrag älter als ein Jahr; Protokoll nur mit Anzahlen; ein zweiter Durchgang findet nichts Neues |
| Schnittstellentests [`standortschutz.test.mjs`](../tests/api/standortschutz.test.mjs) | Bereinigung nur für den Plattformbetrieb, Adresse nach Abschluss und Abbruch |
| Schnittstellentests [`datenschutz.test.mjs`](../tests/api/datenschutz.test.mjs) | öffentliche Schnittstellen und Vorschau ohne Namen, E-Mail-Adressen, Telefonnummern und Adressen; Anfrage für Koordination, Mandantenadministration und Plattformbetrieb ohne Adresse, einzeln und in der Liste; Chat, Abschluss, Beanstandung, Bewertung, Sperre, Auskunft und Löschung hinterlassen im Protokoll keine Namen, Kontaktdaten oder Eingaben |
| Oberflächentests [`standortschutz.spec.mjs`](../tests/oberflaeche/standortschutz.spec.mjs) | Fristen auf der Seite Datenschutz |
| Oberflächentests [`datenschutz.spec.mjs`](../tests/oberflaeche/datenschutz.spec.mjs) | alle Abschnitte der Datenschutzerklärung auf Deutsch und Französisch, Fristen in der gewählten Sprache, Verweise zum Impressum und zu «Meine Daten» |
