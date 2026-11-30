// Schnittstellentests: «Suche erweitern» und «Dringend: alle gleichzeitig». Die Anfragen liegen in
// 3207 Wileroltigen, abseits der Orte anderer Tests; 3183 Albligen liegt 14.5 km entfernt. Die Profile ziehen am
// Ende weg und sind dann wieder in Prüfung.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { aufruf, neuesKonto, testkonto, helferprofil, BERN, HELFENDE, OHNE_TESTPASSWORT } from './hilfen.mjs';

const wileroltigen = { plz: '3207', ort: 'Wileroltigen' };
const albligen = { plz: '3183', ort: 'Albligen' };
const preise = { anfahrtChf: 20, stundenansatzChf: 80 };
const koordination = () => testkonto('dora.probe@beispiel.invalid');
const vorschlaege = async (token, id) => (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token })).inhalt;
const erweitern = (token, id) => aufruf('POST', `/api/anfragen/${id}/suche-erweitern`, { token });
const alleAnfragen = (token, id) => aufruf('POST', `/api/anfragen/${id}/vorschlaege/alle-anfragen`, { token });
const protokoll = async (token, aktion, id) =>
  (await aufruf('GET', `/api/protokoll?aktion=${aktion}&anzahl=500`, { token })).inhalt.filter((e) => e.objektId === id);

async function wegziehen(helfer) {
  const profil = (await aufruf('GET', '/api/helferprofil', { token: helfer.token })).inhalt;
  await aufruf('PUT', '/api/helferprofil', {
    token: helfer.token,
    daten: {
      typ: profil.typ, betriebsname: profil.betriebsname, plz: '3011', ort: 'Bern', radiusKm: profil.radiusKm,
      skillIds: profil.skills.map((s) => s.id), anfahrtChf: profil.anfahrtChf, stundenansatzChf: profil.stundenansatzChf,
    },
  });
}

async function helfende(t, orte, zusatz) {
  const dora = await koordination();
  const liste = [];
  for (const ort of orte) {
    liste.push(await helferprofil({ ...ort, koordination: dora, ...zusatz }));
  }
  t.after(() => Promise.all(liste.map(wegziehen)));
  return liste;
}

async function anfrage(token, code, prioritaet) {
  const kategorieId = (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === code).id;
  const erfasst = await aufruf('POST', '/api/anfragen', { token, daten: { kategorieId, prioritaet, ...wileroltigen } });
  assert.equal(erfasst.status, 201);
  return erfasst.inhalt;
}

const von = (liste, helfer) => liste.find((v) => v.helferprofilId === helfer.profil.id);

test('Nur die anfragende Person erweitert ihre Suche', async () => {
  const id = '00000000-0000-0000-0000-000000000001';
  assert.equal((await erweitern(undefined, id)).status, 401);
  const helfer = await neuesKonto(BERN, HELFENDE);
  assert.equal((await erweitern(helfer.token, id)).status, 403);
  assert.equal((await alleAnfragen(helfer.token, id)).status, 403);
  const fremd = await neuesKonto();
  assert.equal((await erweitern(fremd.token, id)).status, 404);
  assert.equal((await alleAnfragen(fremd.token, id)).status, 404);
});

test('Suche erweitern: doppelter Radius bis 50 km, Einsatzradius gilt weiterhin', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const skills = ['it-soforthilfe'];
  const [nah] = await helfende(t, [wileroltigen], { radiusKm: 10, skills, preise });
  const [fern] = await helfende(t, [albligen], { radiusKm: 30, skills, preise });
  const { token } = await neuesKonto();
  const erfasst = await anfrage(token, 'it-soforthilfe', 0);
  assert.equal(erfasst.suchradiusKm, 5, 'tiefe Dringlichkeit');

  const vorher = await vorschlaege(token, erfasst.id);
  assert.ok(von(vorher, nah), 'nah unter den Vorschlägen');
  assert.ok(!von(vorher, fern), 'Albligen liegt ausserhalb von 5 km');

  const erste = await erweitern(token, erfasst.id);
  assert.equal(erste.status, 200);
  assert.equal(erste.inhalt.suchradiusKm, 10);
  assert.equal(erste.inhalt.hinweis, 'Suche auf 10 km erweitert.');
  assert.ok(!von(await vorschlaege(token, erfasst.id), fern), 'noch ausserhalb von 10 km');

  const zweite = await erweitern(token, erfasst.id);
  assert.equal(zweite.inhalt.suchradiusKm, 20);
  assert.ok(zweite.inhalt.neueVorschlaege >= 1);
  const nachher = await vorschlaege(token, erfasst.id);
  assert.ok(von(nachher, fern), 'Albligen nach der Erweiterung');
  assert.ok(von(nachher, fern).rang > von(nachher, nah).rang, 'neue Vorschläge kommen hinten dazu');
  assert.equal(von(nachher, fern).status, 0, 'neu vorgeschlagen, nicht angefragt');
  assert.equal((await aufruf('GET', `/api/anfragen/${erfasst.id}`, { token })).inhalt.suchradiusKm, 20);

  assert.equal((await erweitern(token, erfasst.id)).inhalt.suchradiusKm, 40);
  assert.equal((await erweitern(token, erfasst.id)).inhalt.suchradiusKm, 50);
  const grenze = await erweitern(token, erfasst.id);
  assert.equal(grenze.status, 409);
  assert.equal(grenze.inhalt.fehler, 'Die Suche ist bereits auf 50 km erweitert.');

  const eintraege = await protokoll(await koordination(), 'Anfrage.SucheErweitert', erfasst.id);
  assert.equal(eintraege.length, 4);
  assert.ok(eintraege.some((e) => e.detail.startsWith('5 km auf 10 km, ')));
});

test('Dringend: alle gleichzeitig anfragen, die erste Zusage gilt', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const [a, b] = await helfende(t, [wileroltigen, wileroltigen], { radiusKm: 10, skills: ['nachbarschaftshilfe'] });
  const { token } = await neuesKonto();
  const erfasst = await anfrage(token, 'nachbarschaftshilfe', 2);

  const alle = await alleAnfragen(token, erfasst.id);
  assert.equal(alle.status, 200);
  assert.ok(alle.inhalt.angefragt >= 2);
  assert.equal(alle.inhalt.hinweis, 'Anfrage an alle Vorschläge gesendet. Die erste Zusage gilt.');
  const liste = await vorschlaege(token, erfasst.id);
  assert.ok(liste.every((v) => v.status === 1), 'alle angefragt');
  assert.equal(new Set(liste.map((v) => v.angefragtAm)).size, 1, 'zum selben Zeitpunkt');

  const nochmals = await alleAnfragen(token, erfasst.id);
  assert.equal(nochmals.status, 409);
  assert.equal(nochmals.inhalt.fehler, 'Es gibt keine Vorschläge, die noch nicht angefragt sind. Erweitern Sie die Suche.');

  for (const helfer of [a, b]) {
    const offen = (await aufruf('GET', '/api/vorschlaege/offen', { token: helfer.token })).inhalt;
    assert.ok(offen.some((o) => o.anfrageId === erfasst.id), 'beide sehen die Anfrage');
  }

  assert.equal((await aufruf('POST', `/api/vorschlaege/${von(liste, a).id}/annehmen`, { token: a.token })).status, 200);
  assert.equal((await aufruf('POST', `/api/vorschlaege/${von(liste, b).id}/annehmen`, { token: b.token })).status, 409);
  const nachher = await vorschlaege(token, erfasst.id);
  assert.equal(von(nachher, a).status, 2);
  assert.ok(nachher.filter((v) => v.helferprofilId !== a.profil.id).every((v) => v.status === 4), 'übrige nicht mehr aktuell');

  const vergeben = 'Diese Anfrage wurde bereits vergeben oder abgeschlossen.';
  assert.equal((await alleAnfragen(token, erfasst.id)).inhalt.fehler, vergeben);
  assert.equal((await erweitern(token, erfasst.id)).inhalt.fehler, vergeben);

  const eintrag = (await protokoll(await koordination(), 'Anfrage.AlleAngefragt', erfasst.id))[0];
  assert.match(eintrag?.detail ?? '', /^\d+ Personen angefragt$/);
});

test('Haben alle Angefragten abgesagt, wird die Suche von selbst erweitert', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const [a, b] = await helfende(t, [wileroltigen, wileroltigen], { radiusKm: 10, skills: ['nachbarschaftshilfe'] });
  const { token } = await neuesKonto();
  const erfasst = await anfrage(token, 'nachbarschaftshilfe', 0);
  const liste = await vorschlaege(token, erfasst.id);
  const ablehnen = async (helfer) => {
    await aufruf('POST', `/api/anfragen/${erfasst.id}/vorschlaege/${von(liste, helfer).id}/anfragen`, { token });
    assert.equal((await aufruf('POST', `/api/vorschlaege/${von(liste, helfer).id}/ablehnen`, { token: helfer.token })).status, 204);
  };
  const radius = async () => (await aufruf('GET', `/api/anfragen/${erfasst.id}`, { token })).inhalt.suchradiusKm;

  // Solange noch jemand anzufragen ist, bleibt der Radius.
  await ablehnen(a);
  assert.equal(await radius(), 5);

  await ablehnen(b);
  assert.equal(await radius(), 10, 'automatisch erweitert');
  const nachher = await vorschlaege(token, erfasst.id);
  assert.equal(nachher.filter((v) => v.helferprofilId === a.profil.id).length, 1, 'wer abgesagt hat, kommt nicht erneut');
  assert.equal(von(nachher, a).status, 3);

  const eintraege = await protokoll(await koordination(), 'Anfrage.SucheErweitert', erfasst.id);
  assert.equal(eintraege.length, 1);
  assert.match(eintraege[0].detail, /^automatisch nach Absage aller Angefragten: 5 km auf 10 km, /);
});
