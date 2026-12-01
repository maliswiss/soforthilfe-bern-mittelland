// Schnittstellentests: Status der Anfrage nach der Zusage und Statusverlauf. Die Anfragen liegen in 3087
// Niedermuhlern, Kategorie Schlüsseldienst, die sonst kein Test mit Helfenden verwendet; die Profile ziehen am Ende
// weg und sind dann wieder in Prüfung.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { aufruf, neuesKonto, testkonto, helferprofil, HELFENDE, OHNE_TESTPASSWORT } from './hilfen.mjs';

const ort = { plz: '3087', ort: 'Niedermuhlern' };
const preise = { anfahrtChf: 40, stundenansatzChf: 100 };
const koordination = () => testkonto('dora.probe@beispiel.invalid');

// Status der Anfrage und auslösende Seite an der Schnittstelle
const OFFEN = 1;
const VORGESCHLAGEN = 2;
const ANGENOMMEN = 3;
const UNTERWEGS = 4;
const ABGEBROCHEN = 6;
const PLATTFORM = 0;
const ANFRAGENDE = 1;
const HELFENDE_SEITE = 2;

const verlauf = (token, id) => aufruf('GET', `/api/anfragen/${id}/verlauf`, { token });
const unterwegs = (token, id) => aufruf('POST', `/api/einsaetze/${id}/unterwegs`, { token });
const abbrechen = (token, id) => aufruf('POST', `/api/anfragen/${id}/abbrechen`, { token });
const stufen = (liste) => liste.map((e) => [e.status, e.ausloeser]);

async function helfende(t, anzahl) {
  const dora = await koordination();
  const liste = [];
  for (let i = 0; i < anzahl; i++) {
    liste.push(await helferprofil({ ...ort, radiusKm: 10, skills: ['schluesseldienst'], preise, koordination: dora, telefon: '0315550505' }));
  }
  t.after(() => Promise.all(liste.map(async (helfer) => {
    const profil = (await aufruf('GET', '/api/helferprofil', { token: helfer.token })).inhalt;
    await aufruf('PUT', '/api/helferprofil', {
      token: helfer.token,
      daten: { typ: 0, plz: '3011', ort: 'Bern', radiusKm: 10, skillIds: profil.skills.map((s) => s.id), ...preise },
    });
  })));
  return liste;
}

async function zugesagt(helfer, weitere = []) {
  const suchende = await neuesKonto();
  const kategorieId = (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === 'schluesseldienst').id;
  const erfasst = await aufruf('POST', '/api/anfragen', { token: suchende.token, daten: { kategorieId, prioritaet: 1, ...ort, adresse: 'Testweg 3' } });
  assert.equal(erfasst.status, 201);
  const id = erfasst.inhalt.id;
  const vorschlaege = (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token: suchende.token })).inhalt;
  const von = (h) => vorschlaege.find((v) => v.helferprofilId === h.profil.id);
  for (const h of [helfer, ...weitere]) {
    assert.equal((await aufruf('POST', `/api/anfragen/${id}/vorschlaege/${von(h).id}/anfragen`, { token: suchende.token })).status, 200);
  }
  return { suchende, id, von };
}

test('Verlauf und Unterwegs nur für die Beteiligten', async () => {
  const unbekannt = '00000000-0000-0000-0000-000000000001';
  assert.equal((await verlauf(undefined, unbekannt)).status, 401);
  const suchende = await neuesKonto();
  assert.equal((await verlauf(suchende.token, unbekannt)).status, 404);
  assert.equal((await abbrechen(suchende.token, unbekannt)).status, 404);
  assert.equal((await unterwegs(suchende.token, unbekannt)).status, 403);
  const helfer = await neuesKonto(undefined, HELFENDE);
  assert.equal((await unterwegs(helfer.token, unbekannt)).status, 404);
  assert.equal((await abbrechen(helfer.token, unbekannt)).status, 403);
});

test('Verlauf von offen bis unterwegs; unterwegs meldet nur, wer zugesagt hat', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const [helfer, andere] = await helfende(t, 2);
  const { suchende, id, von } = await zugesagt(helfer);

  const vorher = await verlauf(suchende.token, id);
  assert.equal(vorher.status, 200);
  assert.deepEqual(stufen(vorher.inhalt), [[OFFEN, ANFRAGENDE], [VORGESCHLAGEN, PLATTFORM]]);
  assert.equal((await unterwegs(helfer.token, id)).status, 404, 'vor der Zusage kein Einsatz');

  assert.equal((await aufruf('POST', `/api/vorschlaege/${von(helfer).id}/annehmen`, { token: helfer.token })).status, 200);
  assert.equal((await unterwegs(andere.token, id)).status, 404, 'fremder Einsatz');
  assert.equal((await unterwegs(helfer.token, id)).status, 204);
  const doppelt = await unterwegs(helfer.token, id);
  assert.equal(doppelt.status, 409);
  assert.equal(doppelt.inhalt.fehler, 'Unterwegs ist nur nach der Zusage und vor dem Abschluss möglich.');

  assert.equal((await aufruf('GET', `/api/anfragen/${id}`, { token: suchende.token })).inhalt.status, UNTERWEGS);
  const einsatz = (await aufruf('GET', '/api/einsaetze', { token: helfer.token })).inhalt.find((e) => e.anfrageId === id);
  assert.equal(einsatz.status, UNTERWEGS);
  assert.ok(einsatz.kontakt, 'Kontaktdaten bleiben unterwegs sichtbar');

  // Nur Status, Zeitpunkt und auslösende Seite; aufsteigend nach Zeitpunkt
  const nachher = (await verlauf(suchende.token, id)).inhalt;
  assert.deepEqual(stufen(nachher), [[OFFEN, ANFRAGENDE], [VORGESCHLAGEN, PLATTFORM], [ANGENOMMEN, HELFENDE_SEITE], [UNTERWEGS, HELFENDE_SEITE]]);
  assert.ok(nachher.every((e) => Object.keys(e).sort().join() === 'ausloeser,status,zeitpunkt'));
  const zeiten = nachher.map((e) => Date.parse(e.zeitpunkt));
  assert.deepEqual(zeiten, [...zeiten].sort((a, b) => a - b));

  // Die Koordination der Region liest den Verlauf, fremde Hilfesuchende nicht
  const dora = await koordination();
  assert.equal((await verlauf(dora, id)).inhalt.length, 4);
  assert.equal((await verlauf((await neuesKonto()).token, id)).status, 404);
  const protokoll = (await aufruf('GET', '/api/protokoll?aktion=Anfrage.Unterwegs&anzahl=500', { token: dora })).inhalt;
  assert.equal(protokoll.filter((e) => e.objektId === id).length, 1);
});

test('Abbruch vor der Zusage: niemand kann mehr zusagen', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const [helfer] = await helfende(t, 1);
  const { suchende, id, von } = await zugesagt(helfer);

  assert.equal((await abbrechen(suchende.token, id)).status, 204);
  assert.equal((await aufruf('GET', `/api/anfragen/${id}`, { token: suchende.token })).inhalt.status, ABGEBROCHEN);
  assert.ok(!(await aufruf('GET', '/api/vorschlaege/offen', { token: helfer.token })).inhalt.some((o) => o.anfrageId === id));
  assert.equal((await aufruf('POST', `/api/vorschlaege/${von(helfer).id}/annehmen`, { token: helfer.token })).status, 409);

  const nochmals = await abbrechen(suchende.token, id);
  assert.equal(nochmals.status, 409);
  assert.equal(nochmals.inhalt.fehler, 'Diese Anfrage kann nicht mehr abgebrochen werden.');
  assert.deepEqual(stufen((await verlauf(suchende.token, id)).inhalt).at(-1), [ABGEBROCHEN, ANFRAGENDE]);

  const dora = await koordination();
  const eintrag = (await aufruf('GET', '/api/protokoll?aktion=Anfrage.Abgebrochen&anzahl=500', { token: dora })).inhalt
    .find((e) => e.objektId === id);
  assert.equal(eintrag?.detail, 'vor der Zusage');
});

test('Abbruch nach der Zusage: keine Kontaktdaten mehr, kein Unterwegs', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const [helfer] = await helfende(t, 1);
  const { suchende, id, von } = await zugesagt(helfer);
  assert.equal((await aufruf('POST', `/api/vorschlaege/${von(helfer).id}/annehmen`, { token: helfer.token })).status, 200);

  assert.equal((await abbrechen(suchende.token, id)).status, 204);
  const einsatz = (await aufruf('GET', '/api/einsaetze', { token: helfer.token })).inhalt.find((e) => e.anfrageId === id);
  assert.equal(einsatz.status, ABGEBROCHEN);
  assert.equal(einsatz.kontakt, null);
  assert.equal((await unterwegs(helfer.token, id)).status, 409);
  const vorschlag = (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token: suchende.token })).inhalt
    .find((v) => v.helferprofilId === helfer.profil.id);
  assert.equal(vorschlag.kontakt, null);
  assert.deepEqual(stufen((await verlauf(suchende.token, id)).inhalt).slice(-2), [[ANGENOMMEN, HELFENDE_SEITE], [ABGEBROCHEN, ANFRAGENDE]]);
});
