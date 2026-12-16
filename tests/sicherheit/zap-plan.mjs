// Erstellt den Plan für OWASP ZAP (Automation Framework) und meldet dafür ein neues Testkonto an.
//
// Ablauf:
//   1. Neues Konto «Hilfe suchen» in Bern/Mittelland mit zufälliger Adresse und zufälligem Passwort registrieren.
//   2. Eine Anfrage erfassen, damit die Pfade mit Kennung (/api/anfragen/{id}/…) echte Antworten liefern.
//   3. plan.yaml schreiben: Anmeldung über den Kopf Authorization, Startanfragen an die Schnittstelle, Spider über die
//      Oberfläche, passive Prüfung und bei ZAP_ART=aktiv zusätzlich die aktive Prüfung, danach Bericht als HTML und JSON.
// Das Token steht nur in plan.yaml im Arbeitsordner; zap.ps1 löscht den Plan nach der Prüfung.
//
// Umgebung:
//   ZAP_ART            passiv oder aktiv
//   ZAP_ZIEL_AUSSEN    Adresse für dieses Skript, zum Beispiel https://localhost
//   ZAP_ZIEL_INNEN     Adresse für ZAP, zum Beispiel https://lastverteiler (Container im Netz der Plattform)
//   ZAP_ORDNER         Ordner für plan.yaml
//   ZAP_BERICHTORDNER  Ordner der Berichte aus Sicht von ZAP (Standard /zap/wrk)
//   ZAP_BERICHT        Dateiname der Berichte ohne Endung
//   ZAP_OHNE_AJAX      1 = ohne Ajax-Spider (nur für Umgebungen ohne Browser)

import { randomBytes, randomUUID } from 'node:crypto';
import { writeFileSync } from 'node:fs';
import { join } from 'node:path';

const art = process.env.ZAP_ART === 'aktiv' ? 'aktiv' : 'passiv';
const aussen = (process.env.ZAP_ZIEL_AUSSEN ?? 'https://localhost').replace(/\/$/, '');
const innen = (process.env.ZAP_ZIEL_INNEN ?? 'https://lastverteiler').replace(/\/$/, '');
const ordner = process.env.ZAP_ORDNER ?? '.';
const berichtordner = process.env.ZAP_BERICHTORDNER ?? '/zap/wrk';
const bericht = process.env.ZAP_BERICHT ?? `zap-${art}`;

async function aufruf(methode, pfad, { token, daten } = {}) {
  const koepfe = { Accept: 'application/json' };
  if (token) koepfe.Authorization = `Bearer ${token}`;
  if (daten !== undefined) koepfe['Content-Type'] = 'application/json';
  const antwort = await fetch(`${aussen}${pfad}`, {
    method: methode, headers: koepfe, body: daten === undefined ? undefined : JSON.stringify(daten),
  });
  const text = await antwort.text();
  return { status: antwort.status, inhalt: text ? JSON.parse(text) : null };
}

// 1. Neues Testkonto, nur für diese Prüfung
const adresse = `zap.${randomUUID()}@beispiel.invalid`;
const registrierung = await aufruf('POST', '/api/auth/registrierung', {
  daten: {
    eMail: adresse, passwort: randomBytes(18).toString('base64url'), anzeigename: 'ZAP Prüfkonto',
    kontoart: 0, mandant: 'bern-mittelland',
  },
});
if (registrierung.status !== 200) throw new Error(`Registrierung fehlgeschlagen: ${registrierung.status}`);
const token = registrierung.inhalt.token;

// 2. Eine Anfrage als Ausgangspunkt für die Pfade mit Kennung
const kategorien = (await aufruf('GET', '/api/kategorien')).inhalt;
const nachbarschaft = kategorien.find((k) => k.code === 'nachbarschaftshilfe') ?? kategorien[0];
const erfasst = await aufruf('POST', '/api/anfragen', {
  token, daten: { freitext: 'Bitte Hilfe beim Einkauf am Nachmittag.', plz: '3011', ort: 'Bern' },
});
if (erfasst.status !== 201) throw new Error(`Anfrage fehlgeschlagen: ${erfasst.status}`);
const id = erfasst.inhalt.id;

// 3. Startanfragen: jede Art von Eingabe (Pfad, Abfrage, JSON) kommt mindestens einmal vor
const json = ['Content-Type: application/json', 'Accept: application/json'];
const lesen = ['Accept: application/json'];
const get = (name, pfad) => ({ name, url: `${innen}${pfad}`, method: 'GET', headers: lesen });
// ZAP sendet den Inhalt der Startanfragen als ISO-8859-1; Umlaute stehen darum als \u-Folge im JSON.
const alsAscii = (daten) => JSON.stringify(daten).replace(/[\u0080-\uffff]/g, (z) => `\\u${z.charCodeAt(0).toString(16).padStart(4, '0')}`);
const post = (name, pfad, daten) => ({ name, url: `${innen}${pfad}`, method: 'POST', headers: json, data: alsAscii(daten) });

const anfragen = [
  get('Info', '/api/info'),
  get('Kategorien', '/api/kategorien?bezahlpflichtig=true'),
  get('Fähigkeiten', '/api/skills'),
  get('Sprachen', '/api/sprachen'),
  get('Regionen', '/api/mandanten'),
  get('Ort zur Postleitzahl', '/api/orte?plz=3011'),
  post('Ort zum Standort', '/api/orte/umgebung', { breitengrad: 46.9466, laengengrad: 7.444 }),
  post('Richtpreis', '/api/preise/richtpreis', {
    anfahrtChf: 40, stundenansatzChf: 95, nachtzuschlagProzent: 50, wochenendzuschlagProzent: 25, mwstPflichtig: true,
    zeitpunkte: ['2026-12-16T10:00:00+01:00'],
  }),
  post('Freitext verstehen', '/api/anfragen/verstehen', { freitext: 'Der Wasserhahn in der Küche tropft.' }),
  post('Vorschau', '/api/anfragen/vorschau', { kategorieId: nachbarschaft.id, plz: '3011' }),
  post('Anfrage erfassen', '/api/anfragen', {
    kategorieId: nachbarschaft.id, freitext: 'Einkauf für morgen', plz: '3012', ort: 'Bern',
    adresse: 'Beispielweg 1', zeitfenster: 'morgen zwischen 10 und 12 Uhr',
  }),
  get('Eigene Anfragen', '/api/anfragen/meine'),
  get('Anfrage', `/api/anfragen/${id}`),
  get('Verlauf', `/api/anfragen/${id}/verlauf`),
  get('Vorschläge', `/api/anfragen/${id}/vorschlaege`),
  get('Nachrichten', `/api/anfragen/${id}/nachrichten`),
  post('Nachricht senden', `/api/anfragen/${id}/nachrichten`, { text: 'Guten Tag' }),
  get('Eigenes Konto', '/api/auth/ich'),
  get('Meine Daten', '/api/konten/ich/daten'),
  post('Anmeldung', '/api/auth/anmeldung', { eMail: adresse, passwort: 'falsches-passwort', mandant: 'bern-mittelland' }),
  post('Registrierung', '/api/auth/registrierung', {
    eMail: `zap.${randomUUID()}@beispiel.invalid`, passwort: randomBytes(18).toString('base64url'),
    anzeigename: 'ZAP Prüfkonto', kontoart: 0, mandant: 'bern-mittelland',
  }),
];

const kontext = 'soforthilfe';
const jobs = [
  {
    // Jede Anfrage an die Schnittstelle trägt das Token des Prüfkontos
    type: 'replacer',
    parameters: { deleteAllRules: true },
    rules: [{
      description: 'Anmeldung Prüfkonto', url: `${innen}/api/.*`, matchType: 'req_header', matchString: 'Authorization',
      matchRegex: false, replacementString: `Bearer ${token}`, tokenProcessing: false,
    }],
  },
  { type: 'requestor', requests: anfragen },
  { type: 'spider', parameters: { context: kontext, url: `${innen}/`, maxDuration: 2 } },
];
if (process.env.ZAP_OHNE_AJAX !== '1') {
  jobs.push({ type: 'spiderAjax', parameters: { context: kontext, url: `${innen}/`, maxDuration: 3, browserId: 'firefox-headless' } });
}
jobs.push({ type: 'passiveScan-wait', parameters: { maxDuration: 10 } });
if (art === 'aktiv') {
  jobs.push({
    type: 'activeScan',
    parameters: { context: kontext, maxRuleDurationInMins: 5, maxScanDurationInMins: 40, threadPerHost: 4 },
    policyDefinition: { defaultStrength: 'high', defaultThreshold: 'medium' },
  });
}
for (const [template, endung] of [['traditional-html', 'html'], ['traditional-json', 'json']]) {
  jobs.push({
    type: 'report',
    parameters: {
      template, reportDir: berichtordner, reportFile: `${bericht}.${endung}`,
      reportTitle: `Soforthilfe Bern/Mittelland – ${art === 'aktiv' ? 'aktive' : 'passive'} ZAP-Prüfung`,
    },
  });
}

const plan = {
  env: {
    contexts: [{ name: kontext, urls: [`${innen}/`], includePaths: [`${innen}/.*`] }],
    parameters: { failOnError: true, failOnWarning: false, progressToStdout: true },
  },
  jobs,
};

// JSON ist gültiges YAML; ZAP liest die Datei als YAML.
writeFileSync(join(ordner, 'plan.yaml'), JSON.stringify(plan, null, 2));
console.log(`Plan für die ${art === 'aktiv' ? 'aktive' : 'passive'} Prüfung erstellt: ${anfragen.length} Startanfragen, Prüfkonto angemeldet.`);
