// Lasttest der Plattform mit k6 (https://k6.io).
//
// Jede virtuelle Person besucht die Plattform wie ein Mensch: Startseite, Kategorien und Regionen laden, die
// Postleitzahl ergänzen lassen, ein Anliegen frei beschreiben und unverbindliche Vorschläge ansehen. Sie wählt dabei
// zufällig die Sprache (Deutsch oder Französisch), die Region (Bern/Mittelland oder Biel/Seeland) und einen von
// 24 Alltagstexten in Deutsch, Mundart oder Französisch. Bei etwa jedem dritten Besuch ist sie zusätzlich mit einem
// Testkonto angemeldet und öffnet ihre Anfragen, Einsätze oder die Übersicht der Koordination.
//
// Die Texte werden über Regeln oder maschinelles Lernen eingeordnet; das Sprachmodell wird bewusst nicht belastet,
// sonst misst der Test vor allem dessen Rechenzeit.
//
// Aufruf (Beispiel mit 20 gleichzeitig Nutzenden während 60 Sekunden):
//   k6 run -e NUTZENDE=20 -e DAUER=60s -e PASSWORT=<Passwort der Testkonten> tests/last/lasttest.js
// Ohne PASSWORT läuft der Test nur mit den Seiten ohne Anmeldung. Mit -e PAUSE=0 entfällt die Denkpause von einer
// Sekunde zwischen den Schritten; so zeigt der Test die Belastungsgrenze statt des Verhaltens bei üblicher Nutzung.

import http from 'k6/http';
import { check, group, sleep } from 'k6';
import { Counter, Rate, Trend } from 'k6/metrics';

const basis = __ENV.BASIS || 'https://localhost';
const nutzende = Number(__ENV.NUTZENDE || 5);
const dauer = __ENV.DAUER || '60s';
const passwort = __ENV.PASSWORT || '';
const bezeichnung = __ENV.BEZEICHNUNG || `${nutzende} Nutzende`;
const ergebnisDatei = __ENV.ERGEBNIS || '';
const pause = __ENV.PAUSE === undefined ? 1 : Number(__ENV.PAUSE);

export const options = {
  scenarios: {
    besuche: { executor: 'constant-vus', vus: nutzende, duration: dauer },
  },
  // Das lokale Zertifikat des Lastverteilers ist selbst signiert.
  insecureSkipTLSVerify: true,
  // Zielwerte: höchstens 1 % Fehler und 95 % der Antworten in höchstens 1 Sekunde.
  thresholds: {
    http_req_failed: ['rate<0.01'],
    http_req_duration: ['p(95)<1000'],
    kategorie_richtig: ['rate>0.99'],
  },
  summaryTrendStats: ['avg', 'med', 'p(90)', 'p(95)', 'max'],
};

const kategorieRichtig = new Rate('kategorie_richtig');
const dauerVerstehen = new Trend('dauer_verstehen', true);
const dauerVorschau = new Trend('dauer_vorschau', true);
// Welche Instanz geantwortet hat (/api/info nennt ihren Namen); zeigt die Verteilung durch den Lastverteiler.
const instanzen = { 'api-1': new Counter('antworten_instanz_1'), 'api-2': new Counter('antworten_instanz_2') };

const regionen = {
  'bern-mittelland': ['3011', '3012', '3013', '3014', '3018', '3027', '3063', '3072', '3084', '3097', '3110', '3123'],
  'biel-seeland': ['2502', '2503', '2504', '2555', '2560', '3250'],
};

// Alltagstexte mit der erwarteten Kategorie
const texte = [
  ['Mein Schlüssel ist im Schloss abgebrochen', 'schluesseldienst'],
  ['Ich habe mich ausgesperrt, der Schlüssel steckt innen', 'schluesseldienst'],
  ['Der Wasserhahn in der Küche tropft stark', 'sanitaer-elektro'],
  ['Die Heizung bleibt kalt', 'sanitaer-elektro'],
  ['Mein Auto springt nicht an, die Batterie ist leer', 'pannenhilfe'],
  ['Ich brauche Hilfe beim Umzug von zwei Schränken', 'transporthilfe'],
  ['Mein Laptop startet nicht mehr', 'it-soforthilfe'],
  ['Ich kann keine E-Mails mehr senden', 'it-soforthilfe'],
  ['Nach dem Wasserschaden muss die Wohnung gereinigt werden', 'reinigung'],
  ['Können Sie mir Medikamente aus der Apotheke bringen?', 'lieferdienst'],
  ['Wer kann meine Einkäufe bei der Migros holen?', 'lieferdienst'],
  ['Ich suche jemanden, der mich zum Arzttermin begleitet', 'begleitung'],
  ['Wer giesst meine Pflanzen während den Ferien?', 'nachbarschaftshilfe'],
  ['Das Regal muss an die Wand montiert werden', 'kleine-reparatur'],
  ['Mi Schlüssu isch abbroche', 'schluesseldienst'],
  ['D Heizig isch chalt', 'sanitaer-elektro'],
  ['Mis Natel geit nümm', 'it-soforthilfe'],
  ["J'ai perdu mes clés et je ne peux plus entrer", 'schluesseldienst'],
  ['Le robinet de la cuisine fuit', 'sanitaer-elektro'],
  ['Ma voiture ne démarre plus', 'pannenhilfe'],
  ["J'ai besoin d'aide pour déménager un canapé", 'transporthilfe'],
  ['Mon ordinateur ne démarre plus', 'it-soforthilfe'],
  ["Pouvez-vous m'apporter des médicaments de la pharmacie?", 'lieferdienst'],
  ["J'ai besoin d'un accompagnement chez le médecin", 'begleitung'],
];

// Testkonten aus docs/testdaten.md und was sie nach der Anmeldung öffnen
const konten = [
  ['anna.beispiel@beispiel.invalid', '/api/anfragen/meine'],
  ['emil.exempel@beispiel.invalid', '/api/anfragen/meine'],
  ['bruno.muster@beispiel.invalid', '/api/einsaetze'],
  ['dora.probe@beispiel.invalid', '/api/koordination/uebersicht'],
];

function zufall(liste) {
  return liste[Math.floor(Math.random() * liste.length)];
}

function kopf(sprache, region, token) {
  const k = { 'Content-Type': 'application/json', 'Accept-Language': sprache };
  if (region) {
    k['X-Region'] = region;
  }
  if (token) {
    k.Authorization = `Bearer ${token}`;
  }
  return { headers: k };
}

// Einmal vor dem Test: Testkonten anmelden. Fehlversuche gibt es dabei nicht, die Sperre nach zehn Fehlversuchen
// greift also nicht.
export function setup() {
  const tokens = [];
  if (!passwort) {
    return { tokens };
  }
  for (const [eMail, pfad] of konten) {
    const antwort = http.post(`${basis}/api/auth/anmeldung`, JSON.stringify({ eMail, passwort }), kopf('de'));
    if (antwort.status === 200) {
      tokens.push({ token: antwort.json('token'), pfad });
    }
  }
  if (tokens.length < konten.length) {
    console.warn(`Nur ${tokens.length} von ${konten.length} Testkonten angemeldet; Passwort prüfen.`);
  }
  return { tokens };
}

export default function (daten) {
  const sprache = Math.random() < 0.5 ? 'de' : 'fr';
  const region = Math.random() < 0.7 ? 'bern-mittelland' : 'biel-seeland';
  const plz = zufall(regionen[region]);
  const [text, erwartet] = zufall(texte);

  group('Startseite', () => {
    const seite = http.get(`${basis}/`, { tags: { schritt: 'startseite' } });
    check(seite, { 'Startseite 200': (r) => r.status === 200 });
    const listen = http.batch([
      ['GET', `${basis}/api/mandanten`, null, { ...kopf(sprache), tags: { schritt: 'mandanten' } }],
      ['GET', `${basis}/api/kategorien`, null, { ...kopf(sprache, region), tags: { schritt: 'kategorien' } }],
    ]);
    check(listen[0], { 'Regionen 200': (r) => r.status === 200 });
    check(listen[1], { 'Kategorien 200': (r) => r.status === 200 });
    const info = http.get(`${basis}/api/info`, { tags: { schritt: 'info' } });
    if (check(info, { 'Info 200': (r) => r.status === 200 })) {
      const zaehler = instanzen[info.json('instanz')];
      if (zaehler) {
        zaehler.add(1);
      }
    }
  });
  if (pause > 0) {
    sleep(pause);
  }

  let kategorieId = null;
  group('Anliegen beschreiben', () => {
    const antwort = http.post(`${basis}/api/anfragen/verstehen`, JSON.stringify({ freitext: text }),
      { ...kopf(sprache, region), tags: { schritt: 'verstehen' } });
    dauerVerstehen.add(antwort.timings.duration);
    const ok = check(antwort, { 'Verstehen 200': (r) => r.status === 200 });
    const code = ok ? antwort.json('code') : null;
    kategorieRichtig.add(code === erwartet);
    kategorieId = ok ? antwort.json('kategorieId') : null;
  });
  if (pause > 0) {
    sleep(pause);
  }

  group('Vorschläge ansehen', () => {
    const orte = http.get(`${basis}/api/orte?plz=${plz}`, { ...kopf(sprache), tags: { schritt: 'orte' } });
    check(orte, { 'Orte 200': (r) => r.status === 200 });
    if (kategorieId) {
      const vorschau = http.post(`${basis}/api/anfragen/vorschau`, JSON.stringify({ kategorieId, plz }),
        { ...kopf(sprache, region), tags: { schritt: 'vorschau' } });
      dauerVorschau.add(vorschau.timings.duration);
      check(vorschau, { 'Vorschau 200': (r) => r.status === 200 });
    }
  });
  if (pause > 0) {
    sleep(pause);
  }

  if (daten.tokens.length > 0 && Math.random() < 0.33) {
    group('Angemeldet', () => {
      const { token, pfad } = zufall(daten.tokens);
      const antwort = http.get(`${basis}${pfad}`, { ...kopf(sprache, null, token), tags: { schritt: 'angemeldet' } });
      check(antwort, { 'Angemeldet 200': (r) => r.status === 200 });
    });
    if (pause > 0) {
      sleep(pause);
    }
  }
}

function zahl(wert, stellen = 0) {
  return wert === undefined || wert === null ? '-' : Number(wert).toFixed(stellen);
}

// Kurze Zusammenfassung auf Deutsch und eine Zeile als JSON für das Messprotokoll.
export function handleSummary(daten) {
  const m = daten.metrics;
  const dauerMs = m.http_req_duration ? m.http_req_duration.values : {};
  const zeile = {
    bezeichnung,
    nutzende,
    dauer,
    pauseSekunden: pause,
    anfragen: m.http_reqs ? m.http_reqs.values.count : 0,
    anfragenProSekunde: m.http_reqs ? Number(m.http_reqs.values.rate.toFixed(1)) : 0,
    fehlerProzent: m.http_req_failed ? Number((m.http_req_failed.values.rate * 100).toFixed(2)) : 0,
    medianMs: Math.round(dauerMs.med || 0),
    p95Ms: Math.round(dauerMs['p(95)'] || 0),
    maxMs: Math.round(dauerMs.max || 0),
    verstehenP95Ms: m.dauer_verstehen ? Math.round(m.dauer_verstehen.values['p(95)']) : null,
    vorschauP95Ms: m.dauer_vorschau ? Math.round(m.dauer_vorschau.values['p(95)']) : null,
    antwortenInstanz1: m.antworten_instanz_1 ? m.antworten_instanz_1.values.count : 0,
    antwortenInstanz2: m.antworten_instanz_2 ? m.antworten_instanz_2.values.count : 0,
    kategorieRichtigProzent: m.kategorie_richtig ? Number((m.kategorie_richtig.values.rate * 100).toFixed(1)) : null,
    zielwerteErfuellt: Object.values(m).every((metrik) =>
      !metrik.thresholds || Object.values(metrik.thresholds).every((schwelle) => schwelle.ok)),
  };

  const text = [
    '',
    `Lasttest: ${bezeichnung}, ${nutzende} gleichzeitig, ${dauer}, Denkpause ${pause} s`,
    `Anfragen: ${zeile.anfragen} (${zahl(zeile.anfragenProSekunde, 1)} pro Sekunde), Fehler: ${zahl(zeile.fehlerProzent, 2)} %`,
    `Antwortzeit: Median ${zeile.medianMs} ms, p95 ${zeile.p95Ms} ms, höchstens ${zeile.maxMs} ms`,
    `Freitext p95 ${zahl(zeile.verstehenP95Ms)} ms, Vorschau p95 ${zahl(zeile.vorschauP95Ms)} ms, Kategorie richtig ${zahl(zeile.kategorieRichtigProzent, 1)} %`,
    `Antworten von /api/info: api-1 ${zeile.antwortenInstanz1}, api-2 ${zeile.antwortenInstanz2}`,
    `Zielwerte (höchstens 1 % Fehler, p95 höchstens 1000 ms, Kategorie über 99 %): ${zeile.zielwerteErfuellt ? 'erfüllt' : 'NICHT erfüllt'}`,
    '',
  ].join('\n');

  const ausgabe = { stdout: text };
  if (ergebnisDatei) {
    ausgabe[ergebnisDatei] = JSON.stringify(zeile);
  }
  return ausgabe;
}
