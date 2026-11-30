// Schnittstellentests: Auswahl und Zusage. Die anfragende Person fragt vorgeschlagene Helfende an, die erste Zusage
// gilt. Die Anfragen liegen in 3314 Schalunen, abseits der Orte anderer Tests; die Profile ziehen am Ende weg und
// sind dann wieder in Prüfung.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { aufruf, neuesKonto, testkonto, helferprofil, BERN, HILFESUCHENDE, HELFENDE, OHNE_TESTPASSWORT } from './hilfen.mjs';

const ort = { plz: '3314', ort: 'Schalunen' };
const koordination = () => testkonto('dora.probe@beispiel.invalid');
const vorschlaege = async (token, id) => (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token })).inhalt;
const anfragen = (token, id, vorschlagId) => aufruf('POST', `/api/anfragen/${id}/vorschlaege/${vorschlagId}/anfragen`, { token });
const offene = async (token) => (await aufruf('GET', '/api/vorschlaege/offen', { token })).inhalt;
const annehmen = (token, vorschlagId) => aufruf('POST', `/api/vorschlaege/${vorschlagId}/annehmen`, { token });
const ablehnen = (token, vorschlagId) => aufruf('POST', `/api/vorschlaege/${vorschlagId}/ablehnen`, { token });
const protokoll = async (token, aktion) =>
  (await aufruf('GET', `/api/protokoll?aktion=${aktion}&anzahl=500`, { token })).inhalt;

// Vorschlagsstatus an der Schnittstelle.
const VORGESCHLAGEN = 0;
const ANGEFRAGT = 1;
const ZUGESAGT = 2;
const ABGESAGT = 3;
const NICHT_MEHR_AKTUELL = 4;

async function wegziehen(helfer) {
  const profil = (await aufruf('GET', '/api/helferprofil', { token: helfer.token })).inhalt;
  await aufruf('PUT', '/api/helferprofil', {
    token: helfer.token,
    daten: { typ: profil.typ, betriebsname: profil.betriebsname, plz: '3011', ort: 'Bern', radiusKm: profil.radiusKm, skillIds: profil.skills.map((s) => s.id) },
  });
}

// Helfende in Schalunen, verifiziert; nach dem Test ziehen sie weg.
async function helfende(t, anzahl, zusatz = {}) {
  const dora = await koordination();
  const liste = [];
  for (let i = 0; i < anzahl; i++) {
    liste.push(await helferprofil({ ...ort, radiusKm: 10, skills: ['nachbarschaftshilfe'], koordination: dora, ...zusatz }));
  }
  t.after(() => Promise.all(liste.map(wegziehen)));
  return liste;
}

async function anfrage(token, zusatz = {}) {
  const kategorien = (await aufruf('GET', '/api/kategorien')).inhalt;
  const kategorieId = kategorien.find((k) => k.code === 'nachbarschaftshilfe').id;
  const erfasst = await aufruf('POST', '/api/anfragen', { token, daten: { kategorieId, prioritaet: 1, ...ort, ...zusatz } });
  assert.equal(erfasst.status, 201);
  assert.equal(erfasst.inhalt.status, 2, 'Vorschläge vorhanden');
  return erfasst.inhalt;
}

const vorschlagVon = (liste, helfer) => liste.find((v) => v.helferprofilId === helfer.profil.id);

test('Offene Anfragen und Einsätze nur für Helfende mit Profil', async () => {
  assert.equal((await aufruf('GET', '/api/vorschlaege/offen')).status, 401);
  const suchende = await neuesKonto(BERN, HILFESUCHENDE);
  assert.equal((await aufruf('GET', '/api/vorschlaege/offen', { token: suchende.token })).status, 403);
  assert.equal((await aufruf('GET', '/api/einsaetze', { token: suchende.token })).status, 403);

  const ohneProfil = await neuesKonto(BERN, HELFENDE);
  for (const pfad of ['/api/vorschlaege/offen', '/api/einsaetze']) {
    const antwort = await aufruf('GET', pfad, { token: ohneProfil.token });
    assert.equal(antwort.status, 404);
    assert.equal(antwort.inhalt.fehler, 'Es besteht noch kein Helferprofil.');
  }

  const unbekannt = '00000000-0000-0000-0000-000000000001';
  assert.equal((await anfragen(suchende.token, unbekannt, unbekannt)).status, 404);
  assert.equal((await anfragen(ohneProfil.token, unbekannt, unbekannt)).status, 403);
  assert.equal((await annehmen(suchende.token, unbekannt)).status, 403);
});

test('Anfragen, Zusage und Freigabe der Kontaktdaten beider Seiten', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const [erste, zweite] = await helfende(t, 2, { telefon: '0315550101', adresse: 'Dorfstrasse 1' });
  const suchende = await neuesKonto(BERN, HILFESUCHENDE, { telefon: '0315550202' });
  const erfasst = await anfrage(suchende.token, { adresse: 'Testweg 5', zeitfenster: 'heute Abend', freitext: 'Hilfe beim Tragen' });

  const vorher = await vorschlaege(suchende.token, erfasst.id);
  const v1 = vorschlagVon(vorher, erste);
  const v2 = vorschlagVon(vorher, zweite);
  assert.ok(v1 && v2, 'beide unter den Vorschlägen');
  assert.ok(vorher.every((v) => v.status === VORGESCHLAGEN && v.kontakt === null && v.angefragtAm === null));

  // Vorgeschlagen heisst noch nicht angefragt: Die helfende Person sieht nichts.
  assert.ok(!(await offene(erste.token)).some((o) => o.anfrageId === erfasst.id));

  const angefragt = await anfragen(suchende.token, erfasst.id, v1.id);
  assert.equal(angefragt.status, 200);
  const nachAnfrage = vorschlagVon(angefragt.inhalt, erste);
  assert.equal(nachAnfrage.status, ANGEFRAGT);
  assert.ok(nachAnfrage.angefragtAm);
  assert.equal((await anfragen(suchende.token, erfasst.id, v1.id)).status, 409, 'nicht zweimal');

  // Vor der Zusage ohne Namen, Adresse und Kontaktdaten der anfragenden Person.
  const offen = (await offene(erste.token)).find((o) => o.anfrageId === erfasst.id);
  assert.ok(offen, 'angefragte Person sieht die Anfrage');
  assert.equal(offen.vorschlagId, v1.id);
  assert.equal(offen.plz, '3314');
  assert.equal(offen.kategorieCode, 'nachbarschaftshilfe');
  assert.equal(offen.freitext, 'Hilfe beim Tragen');
  assert.equal(offen.zeitfenster, 'heute Abend');
  assert.equal(offen.prioritaet, 1);
  assert.ok(!('adresse' in offen) && !('telefon' in offen) && !('kontakt' in offen) && !('anzeigename' in offen));
  assert.ok(!(await offene(zweite.token)).some((o) => o.anfrageId === erfasst.id), 'nur wer angefragt ist');

  // Mehrere Personen nacheinander; die erste Zusage gilt.
  assert.equal((await anfragen(suchende.token, erfasst.id, v2.id)).status, 200);
  const zusage = await annehmen(zweite.token, v2.id);
  assert.equal(zusage.status, 200);
  assert.equal(zusage.inhalt.anfrageId, erfasst.id);
  assert.equal(zusage.inhalt.status, 3, 'angenommen');
  assert.deepEqual(zusage.inhalt.kontakt, {
    name: 'Test Person', telefon: '0315550202', eMail: suchende.adresse, adresse: 'Testweg 5',
  });

  const spaet = await annehmen(erste.token, v1.id);
  assert.equal(spaet.status, 409);
  assert.equal(spaet.inhalt.fehler, 'Diese Anfrage wurde bereits von einer anderen Person übernommen.');
  assert.equal((await ablehnen(erste.token, v1.id)).status, 409);
  assert.ok(!(await offene(erste.token)).some((o) => o.anfrageId === erfasst.id));

  // Die anfragende Person sieht die Kontaktdaten der zusagenden Person, die Koordination nicht.
  const nachher = await vorschlaege(suchende.token, erfasst.id);
  const zugesagt = vorschlagVon(nachher, zweite);
  assert.equal(zugesagt.status, ZUGESAGT);
  assert.ok(zugesagt.beantwortetAm);
  assert.deepEqual(zugesagt.kontakt, { name: 'Test Person', telefon: '0315550101', eMail: zweite.eMail, adresse: 'Dorfstrasse 1' });
  assert.ok(nachher.filter((v) => v.id !== zugesagt.id).every((v) => v.status === NICHT_MEHR_AKTUELL && v.kontakt === null));
  const dora = await koordination();
  assert.ok((await vorschlaege(dora, erfasst.id)).every((v) => v.kontakt === null));

  const gelesen = (await aufruf('GET', `/api/anfragen/${erfasst.id}`, { token: suchende.token })).inhalt;
  assert.equal(gelesen.status, 3);
  assert.ok(gelesen.angenommenAm);
  const weitere = nachher.find((v) => v.status === NICHT_MEHR_AKTUELL && v.id !== v1.id);
  if (weitere) {
    assert.equal((await anfragen(suchende.token, erfasst.id, weitere.id)).status, 409, 'nach der Zusage niemand mehr');
  }

  // Einsätze: nur die zusagende Person, mit Kontaktdaten.
  const einsatz = (await aufruf('GET', '/api/einsaetze', { token: zweite.token })).inhalt.find((e) => e.anfrageId === erfasst.id);
  assert.equal(einsatz?.kontakt?.telefon, '0315550202');
  assert.ok(!(await aufruf('GET', '/api/einsaetze', { token: erste.token })).inhalt.some((e) => e.anfrageId === erfasst.id));

  // Im Protokoll nur Vorgang, Anfrage und fester Text, keine Namen und Kontaktdaten.
  const angefragtEintraege = (await protokoll(dora, 'Vorschlag.Angefragt')).filter((e) => e.objektId === erfasst.id);
  assert.equal(angefragtEintraege.length, 2);
  assert.ok(angefragtEintraege.every((e) => /^Rang \d+$/.test(e.detail)));
  const angenommen = (await protokoll(dora, 'Vorschlag.Angenommen')).find((e) => e.objektId === erfasst.id);
  assert.equal(angenommen?.detail, 'Kontaktdaten beider Seiten freigegeben');
});

test('Absage: Die Person sieht die Anfrage nicht mehr und kann nicht mehr zusagen', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const [helfer] = await helfende(t, 1);
  const suchende = await neuesKonto();
  const erfasst = await anfrage(suchende.token);
  const vorschlag = vorschlagVon(await vorschlaege(suchende.token, erfasst.id), helfer);
  await anfragen(suchende.token, erfasst.id, vorschlag.id);

  assert.equal((await ablehnen(helfer.token, vorschlag.id)).status, 204);
  assert.ok(!(await offene(helfer.token)).some((o) => o.anfrageId === erfasst.id));
  assert.equal(vorschlagVon(await vorschlaege(suchende.token, erfasst.id), helfer).status, ABGESAGT);

  const danach = await annehmen(helfer.token, vorschlag.id);
  assert.equal(danach.status, 409);
  assert.equal(danach.inhalt.fehler, 'Dieser Vorschlag ist nicht mehr offen.');
  assert.equal((await ablehnen(helfer.token, vorschlag.id)).status, 409);

  const dora = await koordination();
  assert.ok((await protokoll(dora, 'Vorschlag.Abgelehnt')).some((e) => e.objektId === erfasst.id));
});

test('Gleichzeitige Zusagen: genau eine gilt', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const [a, b] = await helfende(t, 2);
  const suchende = await neuesKonto();
  const erfasst = await anfrage(suchende.token);
  const liste = await vorschlaege(suchende.token, erfasst.id);
  const va = vorschlagVon(liste, a);
  const vb = vorschlagVon(liste, b);
  await anfragen(suchende.token, erfasst.id, va.id);
  await anfragen(suchende.token, erfasst.id, vb.id);

  const antworten = await Promise.all([annehmen(a.token, va.id), annehmen(b.token, vb.id)]);
  assert.deepEqual(antworten.map((x) => x.status).sort(), [200, 409]);
  const nachher = await vorschlaege(suchende.token, erfasst.id);
  assert.equal(nachher.filter((v) => v.status === ZUGESAGT).length, 1);
});

test('Fremde Anfragen und fremde Vorschläge gelten als nicht vorhanden', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const [helfer, andere] = await helfende(t, 2);
  const suchende = await neuesKonto();
  const erfasst = await anfrage(suchende.token);
  const vorschlag = vorschlagVon(await vorschlaege(suchende.token, erfasst.id), helfer);

  const fremd = await neuesKonto();
  assert.equal((await anfragen(fremd.token, erfasst.id, vorschlag.id)).status, 404);
  await anfragen(suchende.token, erfasst.id, vorschlag.id);
  assert.equal((await annehmen(andere.token, vorschlag.id)).status, 404, 'Vorschlag einer anderen Person');
  assert.equal((await ablehnen(andere.token, vorschlag.id)).status, 404);
});
