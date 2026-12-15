// Schnittstellentests: Arbeitsplatz der Koordination. Übersicht der eigenen Region, Sperre von Helferprofilen mit
// Grund und Aufheben der Sperre, Beanstandungen mit den Kontakten beider Seiten und «geklärt». Die Anfragen liegen in
// 3113 Rubigen mit den Kategorien Kleine Reparatur (kostenpflichtig) und Nachbarschaftshilfe, die dort sonst kein
// Test verwendet; die Profile ziehen am Ende weg und sind dann wieder in Prüfung.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { aufruf, neuesKonto, testkonto, helferprofil, verbunden, HELFENDE, BERN, OHNE_TESTPASSWORT } from './hilfen.mjs';

const ort = { plz: '3113', ort: 'Rubigen' };
const preise = { anfahrtChf: 25, stundenansatzChf: 80 };
const koordination = () => testkonto('dora.probe@beispiel.invalid');

const uebersicht = async (token) => (await aufruf('GET', '/api/koordination/uebersicht', { token })).inhalt;
const profile = async (token) => (await aufruf('GET', '/api/koordination/helferprofile', { token })).inhalt;
const sperren = (token, id, grund) => aufruf('POST', `/api/koordination/helferprofile/${id}/sperre`, { token, daten: { grund } });
const entsperren = (token, id) => aufruf('DELETE', `/api/koordination/helferprofile/${id}/sperre`, { token });
const geklaert = (token, id) => aufruf('POST', `/api/koordination/anfragen/${id}/beanstandung/geklaert`, { token });
const protokoll = async (aktion, id) => (await aufruf('GET', `/api/protokoll?aktion=${aktion}&anzahl=500`, { token: await koordination() }))
  .inhalt.filter((e) => e.objektId === id);

// Helfende Person in Rubigen; am Ende zieht sie weg und ist ohne Sperre wieder in Prüfung
async function helfende(t, zusatz = {}) {
  const helfer = await helferprofil({ ...ort, radiusKm: 10, skills: ['kleine-reparatur', 'nachbarschaftshilfe'], preise, koordination: await koordination(), ...zusatz });
  t.after(async () => {
    await entsperren(await koordination(), helfer.profil.id);
    const profil = (await aufruf('GET', '/api/helferprofil', { token: helfer.token })).inhalt;
    await aufruf('PUT', '/api/helferprofil', {
      token: helfer.token,
      daten: { typ: 0, plz: '3011', ort: 'Bern', radiusKm: 10, skillIds: profil.skills.map((s) => s.id), ...preise },
    });
  });
  return helfer;
}

async function erfassen(token, kategorie = 'kleine-reparatur') {
  const kategorieId = (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === kategorie).id;
  const erfasst = await aufruf('POST', '/api/anfragen', { token, daten: { kategorieId, prioritaet: 1, ...ort } });
  assert.equal(erfasst.status, 201);
  return erfasst.inhalt.id;
}

const vorschlagFuer = async (token, id, helfer) => (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token })).inhalt
  .find((v) => v.helferprofilId === helfer.profil.id);

test('Nur die Koordination öffnet ihren Arbeitsplatz', { skip: OHNE_TESTPASSWORT }, async () => {
  const suchende = await neuesKonto();
  const helfer = await neuesKonto(BERN, HELFENDE);
  const pfade = ['/api/koordination/uebersicht', '/api/koordination/helferprofile'];

  for (const pfad of pfade) {
    assert.equal((await aufruf('GET', pfad)).status, 401);
    assert.equal((await aufruf('GET', pfad, { token: suchende.token })).status, 403);
    assert.equal((await aufruf('GET', pfad, { token: helfer.token })).status, 403);
    assert.equal((await aufruf('GET', pfad, { token: await testkonto('greta.muster@beispiel.invalid') })).status, 403);
    assert.equal((await aufruf('GET', pfad, { token: await koordination() })).status, 200);
  }

  const zahlen = await uebersicht(await koordination());
  for (const feld of ['anzahlOffen', 'anzahlBeiKoordination', 'anzahlLaufend', 'anzahlBeanstandungen', 'anzahlNachweise']) {
    assert.equal(typeof zahlen[feld], 'number', feld);
  }
  assert.ok(zahlen.offeneAnfragen.length <= 50, 'höchstens 50 offene Anfragen in der Liste');

  const unbekannt = '00000000-0000-0000-0000-000000000001';
  assert.equal((await sperren(await koordination(), unbekannt, 'Mehrere Beschwerden')).status, 404);
  assert.equal((await sperren(suchende.token, unbekannt, 'Mehrere Beschwerden')).status, 403);
  assert.equal((await geklaert(await koordination(), unbekannt)).status, 404);
});

test('Offene Anfrage in der Übersicht, ohne Kontaktdaten, solange sie nicht bei der Koordination liegt', { skip: OHNE_TESTPASSWORT }, async () => {
  const suchende = await neuesKonto(BERN, 0, { telefon: '031 555 31 13' });
  const id = await erfassen(suchende.token, 'nachbarschaftshilfe');

  const zeile = (await uebersicht(await koordination())).offeneAnfragen.find((a) => a.id === id);
  assert.ok(zeile, 'die neue Anfrage steht in der Übersicht');
  assert.equal(zeile.plz, '3113');
  assert.equal(zeile.kategorieCode, 'nachbarschaftshilfe');
  assert.equal(zeile.anKoordinationAm, null);
  assert.equal(zeile.anfragende, null, 'kein Name und kein Telefon vor der Übergabe an die Koordination');
});

test('Sperre mit Grund: keine Vorschläge, keine Nachweise, keine Zusage; Aufheben stellt den Stand wieder her', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const helfer = await helfende(t);
  const suchende = await neuesKonto();
  const dora = await koordination();

  // Eine Anfrage ist bereits an die Person gestellt, bevor die Sperre kommt
  const vorher = await erfassen(suchende.token);
  const offen = await vorschlagFuer(suchende.token, vorher, helfer);
  assert.ok(offen, 'vor der Sperre unter den Vorschlägen');
  assert.equal((await aufruf('POST', `/api/anfragen/${vorher}/vorschlaege/${offen.id}/anfragen`, { token: suchende.token })).status, 200);

  for (const grund of [undefined, '', ' zu ', 'x'.repeat(301)]) {
    const ungueltig = await sperren(dora, helfer.profil.id, grund);
    assert.equal(ungueltig.status, 400);
    assert.equal(ungueltig.inhalt.feld, 'grund');
  }

  assert.equal((await sperren(dora, helfer.profil.id, '  Mehrere Beschwerden über Verspätungen ')).status, 204);
  assert.equal((await sperren(dora, helfer.profil.id, 'Noch einmal sperren')).status, 409);

  // Die Person sieht Stand und Grund
  const eigenes = (await aufruf('GET', '/api/helferprofil', { token: helfer.token })).inhalt;
  assert.equal(eigenes.verifizierung, 4);
  assert.equal(eigenes.sperrgrund, 'Mehrere Beschwerden über Verspätungen');

  // Die Koordination sieht die Sperre in der Liste
  const zeile = (await profile(dora)).find((p) => p.id === helfer.profil.id);
  assert.equal(zeile.verifizierung, 4);
  assert.equal(zeile.sperrgrund, 'Mehrere Beschwerden über Verspätungen');
  assert.ok(zeile.gesperrtAm);

  // Keine neuen Nachweise, keine offenen Anfragen, keine Zusage
  const nachweis = await aufruf('POST', '/api/verifizierungen', { token: helfer.token, daten: { art: 3, nachweiswert: null } });
  assert.equal(nachweis.status, 403);
  assert.equal(nachweis.inhalt.fehler, 'Das Helferprofil ist gesperrt. Bitte wenden Sie sich an die Koordination.');
  assert.deepEqual((await aufruf('GET', '/api/vorschlaege/offen', { token: helfer.token })).inhalt, []);
  const zusage = await aufruf('POST', `/api/vorschlaege/${offen.id}/annehmen`, { token: helfer.token });
  assert.equal(zusage.status, 403);

  // In keinem neuen Vorschlag
  const waehrend = await erfassen(suchende.token);
  assert.equal(await vorschlagFuer(suchende.token, waehrend, helfer), undefined, 'gesperrt nicht vorgeschlagen');

  // Im Protokoll Vorgang und Rolle, nie der Grund
  const gesperrt = await protokoll('Profil.Gesperrt', helfer.profil.id);
  assert.equal(gesperrt.length, 1);
  assert.equal(gesperrt[0].detail, 'durch die Koordination');
  assert.doesNotMatch(JSON.stringify(gesperrt), /Beschwerden/);

  // Aufheben: wieder verifiziert und vorgeschlagen
  assert.equal((await entsperren(dora, helfer.profil.id)).status, 204);
  assert.equal((await entsperren(dora, helfer.profil.id)).status, 409);
  const danach = (await aufruf('GET', '/api/helferprofil', { token: helfer.token })).inhalt;
  assert.equal(danach.verifizierung, 2);
  assert.equal(danach.sperrgrund, null);
  assert.ok(await vorschlagFuer(suchende.token, await erfassen(suchende.token), helfer), 'nach dem Aufheben wieder vorgeschlagen');
  assert.equal((await protokoll('Profil.Entsperrt', helfer.profil.id))[0].detail, 'durch die Koordination, Stand danach: Verifiziert');
});

test('Gesperrt während eines Einsatzes: Der Einsatz lässt sich normal abschliessen', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const helfer = await helfende(t);
  const suchende = await neuesKonto();
  const id = await erfassen(suchende.token);
  const vorschlag = await vorschlagFuer(suchende.token, id, helfer);
  assert.equal((await aufruf('POST', `/api/anfragen/${id}/vorschlaege/${vorschlag.id}/anfragen`, { token: suchende.token })).status, 200);
  assert.equal((await aufruf('POST', `/api/vorschlaege/${vorschlag.id}/annehmen`, { token: helfer.token })).status, 200);

  assert.equal((await sperren(await koordination(), helfer.profil.id, 'Abklärung einer Meldung')).status, 204);
  assert.equal((await profile(await koordination())).find((p) => p.id === helfer.profil.id).laufendeEinsaetze, 1);

  const erledigt = await aufruf('POST', `/api/einsaetze/${id}/erledigt`, { token: helfer.token, daten: { auftragswert: 120 } });
  assert.equal(erledigt.status, 204);
  const anfrage = (await aufruf('GET', `/api/anfragen/${id}`, { token: suchende.token })).inhalt;
  assert.equal(anfrage.status, 5);
  assert.equal(anfrage.auftragswert, 120);
});

test('Beanstandung: Kontakte beider Seiten, Hinweis an die Koordination, danach als geklärt markiert', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const helfer = await helfende(t, { typ: 1, betriebsname: `Reparaturdienst Rubigen ${Date.now()}`, telefon: '031 555 31 14' });
  const suchende = await neuesKonto(BERN, 0, { telefon: '031 555 31 15' });
  const dora = await koordination();
  const anKoordination = await verbunden(t, dora);

  const id = await erfassen(suchende.token);
  const vorschlag = await vorschlagFuer(suchende.token, id, helfer);
  assert.equal((await aufruf('POST', `/api/anfragen/${id}/vorschlaege/${vorschlag.id}/anfragen`, { token: suchende.token })).status, 200);
  assert.equal((await aufruf('POST', `/api/vorschlaege/${vorschlag.id}/annehmen`, { token: helfer.token })).status, 200);
  assert.equal((await aufruf('POST', `/api/einsaetze/${id}/erledigt`, { token: helfer.token, daten: { auftragswert: 240 } })).status, 204);

  // Ohne Beanstandung nichts zu klären
  assert.equal((await geklaert(dora, id)).status, 409);

  assert.equal((await aufruf('POST', `/api/anfragen/${id}/beanstandung`, { token: suchende.token, daten: { grund: 'Vereinbart waren CHF 200.' } })).status, 204);
  assert.ok(await anKoordination.erwarte((h) => h.art === 'beanstandet' && h.anfrageId === id), 'Hinweis an die Koordination');

  const stand = await uebersicht(dora);
  const zeile = stand.beanstandungen.find((b) => b.anfrageId === id);
  assert.ok(zeile, 'die Beanstandung steht im Handlungsbedarf');
  assert.equal(zeile.auftragswert, 240);
  assert.equal(zeile.vermittlungsgebuehr, 24);
  assert.equal(zeile.grund, 'Vereinbart waren CHF 200.');
  assert.equal(zeile.anfragende.telefon, '0315553115');
  assert.equal(zeile.helfende.name, helfer.profil.betriebsname);
  assert.equal(zeile.helfende.telefon, '0315553114');
  assert.ok(stand.anzahlBeanstandungen >= 1);

  // Vor der Klärung: beide Seiten sehen die Beanstandung als offen
  assert.equal((await aufruf('GET', `/api/anfragen/${id}`, { token: suchende.token })).inhalt.beanstandungGeklaertAm, null);

  // Helfende und Anfragende können nicht klären
  assert.equal((await geklaert(helfer.token, id)).status, 403);
  assert.equal((await geklaert(suchende.token, id)).status, 403);

  assert.equal((await geklaert(dora, id)).status, 204);

  // Nach der Klärung sehen die anfragende und die helfende Person, wann die Koordination geklärt hat
  const nachher = (await aufruf('GET', `/api/anfragen/${id}`, { token: suchende.token })).inhalt;
  assert.ok(nachher.beanstandungGeklaertAm, 'Anfrage zeigt die Klärung');
  const einsatz = (await aufruf('GET', '/api/einsaetze', { token: helfer.token })).inhalt.find((e) => e.anfrageId === id);
  assert.equal(einsatz.beanstandungGeklaertAm, nachher.beanstandungGeklaertAm, 'Einsatz zeigt dieselbe Klärung');

  assert.equal((await geklaert(dora, id)).status, 409, 'nur einmal');
  assert.equal((await uebersicht(dora)).beanstandungen.some((b) => b.anfrageId === id), false);
  assert.equal((await protokoll('Anfrage.BeanstandungGeklaert', id)).length, 1);
});
