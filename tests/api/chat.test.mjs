// Schnittstellentests: Chat je Anfrage zwischen der anfragenden und der zusagenden Person, mit Zustellung in Echtzeit
// über WebSocket. Die Anfragen liegen in 3087 Niedermuhlern, Kategorie Reinigung nach Schäden, die dort kein anderer
// Test verwendet; die Profile ziehen am Ende weg und sind dann wieder in Prüfung.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { setTimeout as warten } from 'node:timers/promises';
import { aufruf, neuesKonto, testkonto, helferprofil, verbunden, HELFENDE, OHNE_TESTPASSWORT } from './hilfen.mjs';

const ort = { plz: '3087', ort: 'Niedermuhlern' };
const preise = { anfahrtChf: 30, stundenansatzChf: 80 };
const ANFRAGENDE = 1;
const HELFENDE_SEITE = 2;

const pfad = (id) => `/api/anfragen/${id}/nachrichten`;
const lesen = (token, id) => aufruf('GET', pfad(id), { token });
const senden = (token, id, text) => aufruf('POST', pfad(id), { token, daten: { text } });

async function helfende(t, anzahl) {
  const dora = await testkonto('dora.probe@beispiel.invalid');
  const liste = [];
  for (let i = 0; i < anzahl; i++) {
    liste.push(await helferprofil({ ...ort, radiusKm: 10, skills: ['reinigung'], preise, koordination: dora }));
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

// Anfrage mit Anfrage an die erste helfende Person; mit «zusagen» sagt sie zu.
async function anfrage(helfer, { zusagen = true } = {}) {
  const suchende = await neuesKonto();
  const kategorieId = (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === 'reinigung').id;
  const erfasst = await aufruf('POST', '/api/anfragen', { token: suchende.token, daten: { kategorieId, prioritaet: 1, ...ort } });
  assert.equal(erfasst.status, 201);
  const id = erfasst.inhalt.id;
  const vorschlaege = (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token: suchende.token })).inhalt;
  const vorschlag = vorschlaege.find((v) => v.helferprofilId === helfer.profil.id);
  assert.equal((await aufruf('POST', `/api/anfragen/${id}/vorschlaege/${vorschlag.id}/anfragen`, { token: suchende.token })).status, 200);
  if (zusagen) {
    assert.equal((await aufruf('POST', `/api/vorschlaege/${vorschlag.id}/annehmen`, { token: helfer.token })).status, 200);
  }
  return { suchende, id };
}

test('Chat nur mit Anmeldung und nur für Beteiligte', async () => {
  const unbekannt = '00000000-0000-0000-0000-000000000002';
  assert.equal((await lesen(undefined, unbekannt)).status, 401);
  const person = await neuesKonto();
  assert.equal((await lesen(person.token, unbekannt)).status, 404);
  assert.equal((await senden(person.token, unbekannt, 'Hallo')).status, 404);
  const helfer = await neuesKonto(undefined, HELFENDE);
  const antwort = await lesen(helfer.token, unbekannt);
  assert.equal(antwort.status, 404);
  assert.equal(antwort.inhalt.fehler, 'Chat nicht gefunden.');
});

test('Vor der Zusage gibt es keinen Chat', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const [helfer] = await helfende(t, 1);
  const { suchende, id } = await anfrage(helfer, { zusagen: false });
  assert.equal((await lesen(suchende.token, id)).status, 404);
  assert.equal((await senden(suchende.token, id, 'Hallo')).status, 404);
  assert.equal((await lesen(helfer.token, id)).status, 404);
});

test('Nach der Zusage schreiben beide Seiten, in Echtzeit und nur an die Beteiligten', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const [helfer, andere] = await helfende(t, 2);
  const { suchende, id } = await anfrage(helfer);
  const fremde = await neuesKonto();
  const [beiSuchenden, beiHelfenden, beiAnderen, beiFremden] = await Promise.all(
    [suchende, helfer, andere, fremde].map((konto) => verbunden(t, konto.token)));

  const erste = await senden(suchende.token, id, '  Guten Tag, die Wohnung ist im 2. Stock.\r\nKlingel: Muster  ');
  assert.equal(erste.status, 201);
  assert.equal(erste.inhalt.text, 'Guten Tag, die Wohnung ist im 2. Stock.\nKlingel: Muster');
  assert.equal(erste.inhalt.seite, ANFRAGENDE);
  assert.equal(erste.inhalt.eigene, true);
  assert.deepEqual(Object.keys(erste.inhalt).sort(), ['anfrageId', 'eigene', 'gesendetAm', 'id', 'seite', 'text']);

  // Zustellung in Echtzeit: bei der helfenden Person als fremde, bei der sendenden Person als eigene Nachricht
  const angekommen = await beiHelfenden.erwarteNachricht((n) => n.id === erste.inhalt.id);
  assert.ok(angekommen, 'Nachricht bei der helfenden Person');
  assert.equal(angekommen.eigene, false);
  assert.equal(angekommen.anfrageId, id);
  assert.equal((await beiSuchenden.erwarteNachricht((n) => n.id === erste.inhalt.id))?.eigene, true);

  const antwort = await senden(helfer.token, id, 'Danke, ich bin in 20 Minuten da.');
  assert.equal(antwort.status, 201);
  assert.equal(antwort.inhalt.seite, HELFENDE_SEITE);
  assert.ok(await beiSuchenden.erwarteNachricht((n) => n.id === antwort.inhalt.id && !n.eigene), 'Antwort bei der anfragenden Person');

  // Verlauf in zeitlicher Reihenfolge, «eigene» aus Sicht der lesenden Person
  const sicht = async (token) => (await lesen(token, id)).inhalt.map((n) => [n.seite, n.eigene]);
  assert.deepEqual(await sicht(suchende.token), [[ANFRAGENDE, true], [HELFENDE_SEITE, false]]);
  assert.deepEqual(await sicht(helfer.token), [[ANFRAGENDE, false], [HELFENDE_SEITE, true]]);

  // Andere Helfende und fremde Personen sehen weder Verlauf noch Nachrichten
  assert.equal((await lesen(andere.token, id)).status, 404);
  assert.equal((await senden(andere.token, id, 'Hallo')).status, 404);
  assert.equal((await lesen(fremde.token, id)).status, 404);
  await warten(500);
  assert.deepEqual(beiAnderen.nachrichten, []);
  assert.deepEqual(beiFremden.nachrichten, []);

  // Der Text erscheint nicht im Protokoll
  const dora = await testkonto('dora.probe@beispiel.invalid');
  const protokoll = (await aufruf('GET', '/api/protokoll?anzahl=500', { token: dora })).inhalt;
  assert.ok(!protokoll.some((e) => (e.detail ?? '').includes('20 Minuten')));
});

test('Leere, zu lange und zu viele Nachrichten werden abgewiesen', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const [helfer] = await helfende(t, 1);
  const { suchende, id } = await anfrage(helfer);

  for (const text of ['', '   \n ', null]) {
    const leer = await senden(suchende.token, id, text);
    assert.equal(leer.status, 400);
    assert.equal(leer.inhalt.fehler, 'Bitte schreiben Sie eine Nachricht mit höchstens 1000 Zeichen.');
  }
  assert.equal((await senden(suchende.token, id, 'x'.repeat(1001))).status, 400);
  assert.equal((await senden(suchende.token, id, 'x'.repeat(1000))).status, 201);

  // Höchstens 20 Nachrichten je Minute und Absender
  for (let i = 2; i <= 20; i++) {
    assert.equal((await senden(suchende.token, id, `Nachricht ${i}`)).status, 201);
  }
  const zuViele = await senden(suchende.token, id, 'Nachricht 21');
  assert.equal(zuViele.status, 429);
  assert.equal(zuViele.inhalt.fehler, 'Zu viele Nachrichten in kurzer Zeit. Bitte warten Sie einen Moment.');
  assert.equal((await senden(helfer.token, id, 'Die andere Seite schreibt weiter.')).status, 201);
  assert.equal((await lesen(suchende.token, id)).inhalt.length, 21);
});

test('Nach einem Abbruch liest nur noch die anfragende Person', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const [helfer] = await helfende(t, 1);
  const { suchende, id } = await anfrage(helfer);
  assert.equal((await senden(helfer.token, id, 'Ich komme gleich.')).status, 201);

  assert.equal((await aufruf('POST', `/api/anfragen/${id}/abbrechen`, { token: suchende.token })).status, 204);
  const geschlossen = await senden(suchende.token, id, 'Hat sich erledigt.');
  assert.equal(geschlossen.status, 409);
  assert.equal(geschlossen.inhalt.fehler, 'Nachrichten sind nur zwischen der Zusage und dem Abschluss möglich.');
  assert.equal((await lesen(suchende.token, id)).inhalt.length, 1);
  assert.equal((await lesen(helfer.token, id)).status, 404);
});
