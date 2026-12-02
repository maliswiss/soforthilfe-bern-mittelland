// Gemeinsame Hilfen der Oberflächentests. Alle Personen sind fiktiv, Adressen auf «.invalid».

import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { expect } from '@playwright/test';

export const TESTPASSWORT = process.env.TESTDATEN_PASSWORT ?? '';
export const OHNE_TESTPASSWORT = TESTPASSWORT === '';

export const neueAdresse = () => `oberflaeche.${Date.now()}.${Math.floor(Math.random() * 1e6)}@beispiel.invalid`;

/// Sammelt Fehler aus der Browserkonsole; erwartete Antworten der Schnittstelle (Standard 400 und 401) zählen nicht.
export function konsoleBeobachten(seite, erwartet = [400, 401]) {
  const fehler = [];
  const muster = new RegExp(`status of (${erwartet.join('|')})`);
  seite.on('pageerror', (e) => fehler.push(e.message));
  seite.on('console', (meldung) => {
    if (meldung.type() === 'error' && !muster.test(meldung.text())) {
      fehler.push(meldung.text());
    }
  });
  return fehler;
}

/// Startseite: Anliegen in eigenen Worten eingeben und «Hilfe finden» wählen.
export async function anliegenBeschreiben(seite, text) {
  await seite.goto('/');
  await seite.getByRole('tab', { name: 'Frei beschreiben' }).click();
  await seite.getByLabel('Beschreiben Sie Ihr Anliegen in eigenen Worten').fill(text);
  await seite.getByRole('button', { name: 'Hilfe finden' }).click();
}

/// Ohne Konto über die Vorschau: Postleitzahl eingeben, suchen, Konto erstellen und danach die Anfrage erfassen.
export async function ueberVorschauRegistrieren(seite, plz = '3011') {
  await seite.getByLabel('Postleitzahl').fill(plz);
  await seite.getByRole('button', { name: 'Helfende in der Nähe suchen' }).click();
  await seite.getByRole('link', { name: 'Konto erstellen und Angaben freischalten' }).click();
  await registrieren(seite);
  await seite.getByRole('link', { name: 'Anfrage erfassen' }).click();
}

/// Registrierung mit gültigen Angaben; danach ist die Person angemeldet. Die Postleitzahl bestimmt die Region,
/// den Ort ergänzt das Ortschaftenverzeichnis.
export async function registrieren(seite, { adresse = neueAdresse(), telefon = '031 123 45 67', plz = '3011', ort = 'Bern' } = {}) {
  await seite.getByLabel('Name', { exact: true }).fill('Oberfläche Testperson');
  await seite.getByLabel('E-Mail-Adresse').fill(adresse);
  await seite.getByLabel('Telefonnummer').fill(telefon);
  await seite.getByLabel('Postleitzahl').fill(plz);
  await expect(seite.getByLabel('Ort', { exact: true })).toHaveValue(ort);
  await seite.getByLabel('Passwort, mindestens zehn Zeichen').fill('oberflaeche-passwort-123');
  await seite.getByRole('button', { name: 'Konto erstellen' }).click();
  return adresse;
}

/// Anmeldung über das Formular; die Region ergibt sich aus dem Konto.
export async function anmelden(seite, adresse, passwort) {
  await seite.goto('/anmeldung');
  await seite.getByLabel('E-Mail-Adresse').fill(adresse);
  await seite.getByLabel('Passwort').fill(passwort);
  await seite.locator('form button[type=submit]').click();
}

export async function erwarteKeineFehler(fehler) {
  expect(fehler, fehler.join('\n')).toEqual([]);
}

// Vorbereitung über die Schnittstelle, für Tests mit zwei Seiten
export const TESTKENNWORT = 'oberflaeche-passwort-123';
export const mitToken = (token) => ({ headers: { Authorization: `Bearer ${token}` } });

/** Neues Konto in Bern-Mittelland; kontoart 0 hilfesuchend, 1 helfend. */
export async function kontoUeberSchnittstelle(request, kontoart, anzeigename, telefon) {
  const eMail = neueAdresse();
  const antwort = await request.post('/api/auth/registrierung', {
    data: { eMail, passwort: TESTKENNWORT, anzeigename, kontoart, telefon, mandant: 'bern-mittelland' }
  });
  expect(antwort.status()).toBe(200);
  return { eMail, token: (await antwort.json()).token };
}

/** Betrieb mit einer Fähigkeit, durch die Koordination aus den Testdaten verifiziert. */
export async function betriebUeberSchnittstelle(request, { betriebsname, skill, ort, preise, telefon, adresse }) {
  const helfer = await kontoUeberSchnittstelle(request, 1, 'Oberfläche Inhaberin', telefon);
  const skills = await (await request.get('/api/skills')).json();
  const skillIds = [skills.find((s) => s.code === skill).id];
  const profil = await request.put('/api/helferprofil', {
    ...mitToken(helfer.token),
    data: { typ: 1, betriebsname, ...ort, radiusKm: 10, skillIds, adresse, ...preise }
  });
  expect(profil.status()).toBe(200);

  const koordination = (await (await request.post('/api/auth/anmeldung', {
    data: { eMail: 'dora.probe@beispiel.invalid', passwort: TESTPASSWORT }
  })).json()).token;
  const nachweis = await (await request.post('/api/verifizierungen', { ...mitToken(helfer.token), data: { art: 3, nachweiswert: null } })).json();
  const entscheid = await request.post(`/api/verifizierungen/${nachweis.id}/entscheid`, {
    ...mitToken(koordination),
    data: { freigeben: true, bemerkung: null }
  });
  expect(entscheid.status()).toBe(200);
  resteMerken(helfer.eMail);
  return { ...helfer, skillIds };
}

/** Der Betrieb zieht nach Bern und ist danach wieder in Prüfung; andere Tests finden ihn nicht. */
export async function wegziehen(request, helfer, { betriebsname, preise }) {
  await request.put('/api/helferprofil', {
    ...mitToken(helfer.token),
    data: { typ: 1, betriebsname, plz: '3011', ort: 'Bern', radiusKm: 10, skillIds: helfer.skillIds, ...preise }
  });
}

// Reste früherer Läufe: Die fiktiven Betriebe stehen im temporären Ordner des Betriebssystems, nicht im Projekt. Der
// nächste Lauf zieht sie zuerst weg, auch nach einem abgebrochenen Lauf.
const resteOrdner = join(tmpdir(), 'soforthilfe-testreste');
const resteDatei = join(resteOrdner, 'oberflaeche.json');
const basis = process.env.OBERFLAECHE_URL ?? 'http://localhost:4173';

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

function resteMerken(eMail) {
  resteSchreiben([...resteLesen(), eMail]);
}

async function aufrufen(methode, pfad, token, daten) {
  const antwort = await fetch(`${basis}${pfad}`, {
    method: methode,
    headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) },
    body: daten ? JSON.stringify(daten) : undefined
  });
  return antwort.ok ? antwort.json() : null;
}

const alteReste = resteLesen();
for (const eMail of alteReste) {
  try {
    const token = (await aufrufen('POST', '/api/auth/anmeldung', null, { eMail, passwort: TESTKENNWORT, mandant: 'bern-mittelland' }))?.token;
    const profil = token ? await aufrufen('GET', '/api/helferprofil', token) : null;
    if (profil?.skills) {
      const { anfahrtChf, stundenansatzChf } = profil.preise ?? {};
      await aufrufen('PUT', '/api/helferprofil', token, {
        typ: profil.typ, betriebsname: profil.betriebsname, plz: '3011', ort: 'Bern', radiusKm: 10,
        skillIds: profil.skills.map((s) => s.id), anfahrtChf, stundenansatzChf
      });
    }
  } catch {
    // Vorschau oder Schnittstelle nicht erreichbar: Die Tests selbst melden den Fehler.
  }
}
if (alteReste.length > 0) {
  resteSchreiben([]);
}
