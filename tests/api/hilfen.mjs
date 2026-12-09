// Gemeinsame Hilfen für die Schnittstellentests.
// Die Tests laufen gegen eine laufende Instanz: API_URL (Standard http://localhost:5000).
// Testkonten aus den Testdaten brauchen TESTDATEN_PASSWORT; ohne diesen Wert werden die betroffenen Tests übersprungen.

import { randomBytes, randomUUID } from 'node:crypto';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { basename, join } from 'node:path';

export const BASIS = process.env.API_URL ?? 'http://localhost:5000';
export const TESTPASSWORT = process.env.TESTDATEN_PASSWORT;
export const OHNE_TESTPASSWORT = TESTPASSWORT ? false : 'TESTDATEN_PASSWORT ist nicht gesetzt';

/**
 * Ruft die Schnittstelle auf und liefert Status und (falls vorhanden) den JSON-Inhalt.
 * @param {string} methode HTTP-Methode
 * @param {string} pfad Pfad ab /api
 * @param {{ token?: string, region?: string, daten?: unknown }} [optionen]
 */
export async function aufruf(methode, pfad, { token, region, daten } = {}) {
  const koepfe = { Accept: 'application/json' };
  if (token) koepfe.Authorization = `Bearer ${token}`;
  if (region) koepfe['X-Region'] = region;
  if (daten !== undefined) koepfe['Content-Type'] = 'application/json';

  const antwort = await fetch(`${BASIS}${pfad}`, {
    method: methode,
    headers: koepfe,
    body: daten === undefined ? undefined : JSON.stringify(daten),
  });

  const text = await antwort.text();
  let inhalt = null;
  if (text) {
    try {
      inhalt = JSON.parse(text);
    } catch {
      inhalt = text;
    }
  }
  return { status: antwort.status, inhalt };
}

// Zufällige, sicher fiktive Adresse und zufälliges Passwort je Test.
export const neueAdresse = (vorsilbe = 'test') => `${vorsilbe}.${randomUUID()}@beispiel.invalid`;
export const neuesPasswort = () => randomBytes(18).toString('base64url');

// Regionen der Testdaten: die Pilotregion aus den Stammdaten und eine zweite Region für die Datentrennung.
export const BERN = 'bern-mittelland';
export const BIEL = 'biel-seeland';

// Kontoart bei der Registrierung: 0 Hilfe suchen, 1 Hilfe anbieten.
export const HILFESUCHENDE = 0;
export const HELFENDE = 1;

/**
 * Registriert ein neues Konto; die Antwort meldet es gleich an.
 * @returns {Promise<{ adresse: string, passwort: string, token: string, konto: any }>}
 */
export async function neuesKonto(mandant = BERN, kontoart = HILFESUCHENDE, zusatz = {}) {
  const adresse = neueAdresse();
  const passwort = neuesPasswort();
  const registrierung = await aufruf('POST', '/api/auth/registrierung', {
    daten: { eMail: adresse, passwort, anzeigename: 'Test Person', kontoart, mandant, ...zusatz },
  });
  if (registrierung.status !== 200) {
    throw new Error(`Registrierung fehlgeschlagen: ${registrierung.status}`);
  }
  return { adresse, passwort, token: registrierung.inhalt.token, konto: registrierung.inhalt.benutzer };
}

/** Meldet ein Konto in der angegebenen Region an und liefert das Token. */
export async function anmelden(adresse, passwort, mandant = BERN) {
  const antwort = await aufruf('POST', '/api/auth/anmeldung', { daten: { eMail: adresse, passwort, mandant } });
  if (antwort.status !== 200) {
    throw new Error(`Anmeldung fehlgeschlagen: ${antwort.status}`);
  }
  return antwort.inhalt.token;
}

// Testkonten der Region Biel/Seeland; alle übrigen gehören zu Bern/Mittelland oder zum Plattformbetrieb.
const KONTEN_BIEL = ['emil.exempel', 'fritz.platzhalter', 'greta.muster'];

/** Meldet ein fiktives Testkonto aus den Testdaten in seiner Region an. */
export const testkonto = (adresse) =>
  anmelden(adresse, TESTPASSWORT, KONTEN_BIEL.some((name) => adresse.startsWith(`${name}@`)) ? BIEL : BERN);

/** Liest den Inhalt (Payload) eines Tokens, ohne die Signatur zu prüfen. */
export function tokenInhalt(token) {
  return JSON.parse(Buffer.from(token.split('.')[1], 'base64url').toString('utf8'));
}

/**
 * Helfende Person mit gespeichertem Profil in Bern/Mittelland, auf Wunsch von der Koordination verifiziert
 * (Nachweis «E-Mail-Adresse des Kontos»). Braucht für die Freigabe TESTDATEN_PASSWORT. Telefon (Konto) und
 * Adresse (Profil) sind freiwillig.
 * @returns {Promise<{ token: string, profil: any, eMail: string }>}
 */
export async function helferprofil({ plz, ort, radiusKm = 10, skills, preise = {}, verifiziert = true, koordination, typ = 0, betriebsname = null, telefon = null, adresse = null }) {
  const konto = await neuesKonto(BERN, HELFENDE, telefon ? { telefon } : {});
  const alle = (await aufruf('GET', '/api/skills')).inhalt;
  const skillIds = skills.map((code) => alle.find((s) => s.code === code).id);
  const gespeichert = await aufruf('PUT', '/api/helferprofil', {
    token: konto.token,
    daten: { typ, betriebsname, plz, ort, radiusKm, skillIds, adresse, ...preise },
  });
  if (gespeichert.status !== 200) {
    throw new Error(`Helferprofil nicht gespeichert: ${gespeichert.status}`);
  }

  if (verifiziert) {
    const nachweis = await aufruf('POST', '/api/verifizierungen', { token: konto.token, daten: { art: 3, nachweiswert: null } });
    const entscheid = await aufruf('POST', `/api/verifizierungen/${nachweis.inhalt.id}/entscheid`, {
      token: koordination ?? await testkonto('dora.probe@beispiel.invalid'),
      daten: { freigeben: true, bemerkung: null },
    });
    if (entscheid.status !== 200) {
      throw new Error(`Freigabe fehlgeschlagen: ${entscheid.status}`);
    }
  }

  resteMerken({ eMail: konto.adresse, passwort: konto.passwort });
  return { token: konto.token, profil: gespeichert.inhalt, eMail: konto.adresse, passwort: konto.passwort };
}

/**
 * Zieht ein Helferprofil nach Bern; mit der neuen Postleitzahl ist es wieder in Prüfung und erscheint in keinem
 * Vorschlag. Preise und Fähigkeiten bleiben.
 */
export async function wegziehen(token) {
  const profil = (await aufruf('GET', '/api/helferprofil', { token })).inhalt;
  if (!profil?.skills) {
    return;
  }

  const { anfahrtChf, stundenansatzChf, nachtzuschlagProzent, wochenendzuschlagProzent, mwstPflichtig } = profil.preise ?? {};
  await aufruf('PUT', '/api/helferprofil', {
    token,
    daten: {
      typ: profil.typ, betriebsname: profil.betriebsname, plz: '3011', ort: 'Bern', radiusKm: 10,
      skillIds: profil.skills.map((s) => s.id),
      anfahrtChf, stundenansatzChf, nachtzuschlagProzent, wochenendzuschlagProzent, mwstPflichtig: mwstPflichtig ?? false,
    },
  });
}

// Reste früherer Läufe: Jede Testdatei merkt sich ihre fiktiven Helferkonten im temporären Ordner des Betriebssystems,
// nicht im Projekt. Der nächste Lauf derselben Datei zieht sie zuerst weg, auch nach einem abgebrochenen Lauf; sonst
// könnten alte, verifizierte Profile am selben Ort die neuen aus den drei besten Vorschlägen verdrängen.
const resteOrdner = join(tmpdir(), 'soforthilfe-testreste');
const resteDatei = join(resteOrdner, `${basename(process.argv[1] ?? 'lauf')}.json`);

function resteLesen() {
  try {
    return JSON.parse(readFileSync(resteDatei, 'utf8'));
  } catch {
    return [];
  }
}

function resteSchreiben(liste) {
  mkdirSync(resteOrdner, { recursive: true });
  writeFileSync(resteDatei, JSON.stringify(liste));
}

function resteMerken(eintrag) {
  resteSchreiben([...resteLesen(), eintrag]);
}

const alteReste = resteLesen();
for (const { eMail, passwort } of alteReste) {
  try {
    await wegziehen(await anmelden(eMail, passwort));
  } catch {
    // Schnittstelle nicht erreichbar oder Konto nicht mehr vorhanden: Die Tests selbst melden einen Fehler.
  }
}
if (alteReste.length > 0) {
  resteSchreiben([]);
}

// Echtzeit über WebSocket (SignalR, JSON-Protokoll): ein kleiner Empfänger ohne zusätzliche Pakete, Node bringt
// WebSocket mit. Gesammelt werden Hinweise («hinweis») und Chat-Nachrichten («nachricht»).
const TRENNER = '\x1e';

async function bisGefunden(liste, bedingung, ms) {
  const ende = Date.now() + ms;
  while (Date.now() < ende) {
    const gefunden = liste.find(bedingung);
    if (gefunden) return gefunden;
    await new Promise((weiter) => setTimeout(weiter, 50));
  }
  return null;
}

/**
 * Cookie für die Echtzeit, wie es der Browser erhält: Aufruf mit dem Token im Kopf Authorization.
 * @returns {Promise<{ status: number, setzen: string, cookie: string }>}
 */
export async function echtzeitAnmelden(token, basis = BASIS) {
  const antwort = await fetch(`${basis}/api/echtzeit-anmeldung`, {
    method: 'POST',
    headers: token ? { Authorization: `Bearer ${token}` } : {},
  });
  const setzen = antwort.headers.get('set-cookie') ?? '';
  return { status: antwort.status, setzen, cookie: setzen.split(';')[0] };
}

/**
 * Verbindet sich wie der Browser: zuerst das Cookie holen, dann die WebSocket-Verbindung ohne Token in der Adresse.
 * Mit «adresse» oder «cookie» lassen sich andere Wege prüfen, mit «basis» eine andere Instanz der Schnittstelle.
 * Lehnt ab, wenn die Schnittstelle die Verbindung abweist.
 * @returns {Promise<{ hinweise: any[], nachrichten: any[], erwarte: Function, erwarteNachricht: Function, schliessen: () => void }>}
 */
export async function verbinden(token, { adresse = '/api/echtzeit', cookie, basis = BASIS } = {}) {
  const kopf = cookie ?? (token ? (await echtzeitAnmelden(token, basis)).cookie : undefined);
  const ws = new WebSocket(`${basis.replace(/^http/, 'ws')}${adresse}`, kopf ? { headers: { Cookie: kopf } } : undefined);
  const hinweise = [];
  const nachrichten = [];

  return new Promise((bereit, abgewiesen) => {
    const verbindung = {
      hinweise,
      nachrichten,
      erwarte: (bedingung, ms = 10_000) => bisGefunden(hinweise, bedingung, ms),
      erwarteNachricht: (bedingung, ms = 10_000) => bisGefunden(nachrichten, bedingung, ms),
      schliessen: () => ws.close(),
    };

    ws.addEventListener('error', () => abgewiesen(new Error('Verbindung abgewiesen')));
    ws.addEventListener('open', () => ws.send(JSON.stringify({ protocol: 'json', version: 1 }) + TRENNER));
    ws.addEventListener('message', (ereignis) => {
      for (const teil of String(ereignis.data).split(TRENNER).filter(Boolean)) {
        const nachricht = JSON.parse(teil);
        if (nachricht.type === undefined) {
          // Antwort auf den Handschlag: leer, wenn alles in Ordnung ist.
          if (nachricht.error) abgewiesen(new Error(nachricht.error));
          else bereit(verbindung);
        } else if (nachricht.type === 1 && nachricht.target === 'hinweis') {
          hinweise.push(nachricht.arguments[0]);
        } else if (nachricht.type === 1 && nachricht.target === 'nachricht') {
          nachrichten.push(nachricht.arguments[0]);
        }
      }
    });
  });
}

/** Wie verbinden; die Verbindung schliesst am Ende des Tests. */
export async function verbunden(t, token, basis = BASIS) {
  const verbindung = await verbinden(token, { basis });
  t.after(() => verbindung.schliessen());
  return verbindung;
}
