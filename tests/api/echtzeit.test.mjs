// Schnittstellentests: Hinweise in Echtzeit über WebSocket (SignalR, JSON-Protokoll); den Empfänger stellt
// hilfen.mjs. Die Anfragen liegen in 3088 Rüeggisberg, Kategorie Transport- und Umzugshilfe, die sonst kein Test
// verwendet; die Profile ziehen am Ende weg und sind dann wieder in Prüfung.
// Der Test zur Antwortfrist braucht ANTWORTFRIST_SEKUNDEN wie die Tests zur Eskalation.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { setTimeout as warten } from 'node:timers/promises';
import {
  aufruf, neuesKonto, testkonto, helferprofil, verbinden, verbunden, echtzeitAnmelden, BASIS, OHNE_TESTPASSWORT,
} from './hilfen.mjs';

const FRIST = Number(process.env.ANTWORTFRIST_SEKUNDEN ?? 0) * 1000;
const OHNE_KURZE_FRIST = FRIST > 0 ? false : 'ANTWORTFRIST_SEKUNDEN ist nicht gesetzt';

const PFAD = '/api/echtzeit';
const ort = { plz: '3088', ort: 'Rüeggisberg' };
const preise = { anfahrtChf: 30, stundenansatzChf: 90 };
const koordination = () => testkonto('dora.probe@beispiel.invalid');

async function helfende(t, anzahl) {
  const dora = await koordination();
  const liste = [];
  for (let i = 0; i < anzahl; i++) {
    liste.push(await helferprofil({ ...ort, radiusKm: 10, skills: ['transporthilfe'], preise, koordination: dora }));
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

async function anfrage(token, prioritaet) {
  const kategorieId = (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === 'transporthilfe').id;
  const erfasst = await aufruf('POST', '/api/anfragen', { token, daten: { kategorieId, prioritaet, ...ort } });
  assert.equal(erfasst.status, 201);
  const vorschlaege = (await aufruf('GET', `/api/anfragen/${erfasst.inhalt.id}/vorschlaege`, { token })).inhalt;
  return { id: erfasst.inhalt.id, vorschlaege };
}

const vorschlagVon = (liste, helfer) => liste.find((v) => v.helferprofilId === helfer.profil.id);
const anfragen = (token, id, vorschlagId) => aufruf('POST', `/api/anfragen/${id}/vorschlaege/${vorschlagId}/anfragen`, { token });
const hinweis = (art, anfrageId, vorschlagId) => (h) =>
  h.art === art && h.anfrageId === anfrageId && (vorschlagId === undefined || h.vorschlagId === vorschlagId);
const arten = (verbindung, anfrageId) => verbindung.hinweise.filter((h) => h.anfrageId === anfrageId).map((h) => h.art);

test('Echtzeit nur mit gültiger Anmeldung, nur über WebSocket und nie mit Token in der Adresse', async () => {
  assert.equal((await aufruf('POST', `${PFAD}/negotiate?negotiateVersion=1`)).status, 401);
  await assert.rejects(verbinden(), 'ohne Cookie');
  await assert.rejects(verbinden(undefined, { cookie: 'soforthilfe_echtzeit=kein.gueltiges.token' }), 'mit ungültigem Token');
  assert.equal((await echtzeitAnmelden()).status, 401, 'Cookie nur mit Anmeldung');

  const { token } = await neuesKonto();
  const verhandelt = await aufruf('POST', `${PFAD}/negotiate?negotiateVersion=1`, { token });
  assert.equal(verhandelt.status, 200);
  assert.deepEqual(verhandelt.inhalt.availableTransports.map((t) => t.transport), ['WebSockets']);

  // Das Cookie gilt nur für die Echtzeit, eine Minute lang, unlesbar für JavaScript und nicht für fremde Seiten.
  const anmeldung = await echtzeitAnmelden(token);
  assert.equal(anmeldung.status, 204);
  const merkmale = anmeldung.setzen.toLowerCase();
  for (const merkmal of ['path=/api/echtzeit', 'max-age=60', 'httponly', 'secure', 'samesite=strict']) {
    assert.ok(merkmale.includes(merkmal), merkmal);
  }
  const verbindung = await verbinden(undefined, { cookie: anmeldung.cookie });
  verbindung.schliessen();

  // Ein Token in der Adresse nimmt die Schnittstelle nirgends an, auch nicht für die Echtzeit.
  const adresse = `${PFAD}?access_token=${encodeURIComponent(token)}`;
  await assert.rejects(verbinden(undefined, { adresse }), 'Token in der Adresse');
  const antwort = await fetch(`${BASIS}/api/auth/ich?access_token=${encodeURIComponent(token)}`);
  assert.equal(antwort.status, 401);
});

test('Hinweise zu Anfrage, Absage und Zusage gehen nur an die Beteiligten', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const [erste, zweite, dritte] = await helfende(t, 3);
  const suchende = await neuesKonto();
  const fremde = await neuesKonto();
  const [anErste, anZweite, anDritte, anSuchende, anFremde] = await Promise.all(
    [erste, zweite, dritte, suchende, fremde].map((konto) => verbunden(t, konto.token)));

  const { id, vorschlaege } = await anfrage(suchende.token, 1);
  const [v1, v2, v3] = [erste, zweite, dritte].map((helfer) => vorschlagVon(vorschlaege, helfer));
  assert.ok(v1 && v2 && v3, 'alle drei unter den Vorschlägen');

  // Angefragt: Hinweis an die angefragte Person mit ihrem Vorschlag.
  for (const [v, verbindung] of [[v1, anErste], [v2, anZweite], [v3, anDritte]]) {
    assert.equal((await anfragen(suchende.token, id, v.id)).status, 200);
    assert.ok(await verbindung.erwarte(hinweis('neue-anfrage', id, v.id)), 'neue Anfrage');
  }

  // Absage: Hinweis an die anfragende Person.
  assert.equal((await aufruf('POST', `/api/vorschlaege/${v2.id}/ablehnen`, { token: zweite.token })).status, 204);
  assert.ok(await anSuchende.erwarte(hinweis('abgesagt', id, v2.id)), 'Absage');

  // Zusage: Hinweis an die anfragende Person, die übrigen Angefragten erfahren, dass die Anfrage vergeben ist.
  assert.equal((await aufruf('POST', `/api/vorschlaege/${v1.id}/annehmen`, { token: erste.token })).status, 200);
  const zugesagt = await anSuchende.erwarte(hinweis('zugesagt', id, v1.id));
  assert.ok(zugesagt, 'Zusage');
  assert.ok(await anDritte.erwarte(hinweis('nicht-mehr-offen', id, v3.id)), 'nicht mehr offen');

  // Nur Art, Kennungen und Zeitpunkt, keine Namen oder Kontaktdaten.
  assert.deepEqual(Object.keys(zugesagt).sort(), ['anfrageId', 'art', 'vorschlagId', 'zeitpunkt']);
  assert.ok(!Number.isNaN(Date.parse(zugesagt.zeitpunkt)));

  // Niemand erhält mehr als seine eigenen Hinweise.
  await warten(500);
  assert.deepEqual(arten(anErste, id), ['neue-anfrage']);
  assert.deepEqual(arten(anZweite, id), ['neue-anfrage']);
  assert.deepEqual(arten(anDritte, id), ['neue-anfrage', 'nicht-mehr-offen']);
  assert.deepEqual(arten(anSuchende, id), ['abgesagt', 'zugesagt']);
  assert.deepEqual(anFremde.hinweise, []);
});

test('Hinweise bei abgelaufener Antwortfrist an die anfragende Person und die Koordination',
  { skip: OHNE_TESTPASSWORT || OHNE_KURZE_FRIST }, async (t) => {
    const [helfer] = await helfende(t, 1);
    const suchende = await neuesKonto();
    const anSuchende = await verbunden(t, suchende.token);
    const anKoordination = await verbunden(t, await koordination());
    const anHelfende = await verbunden(t, helfer.token);

    const { id, vorschlaege } = await anfrage(suchende.token, 0);
    assert.equal((await anfragen(suchende.token, id, vorschlagVon(vorschlaege, helfer).id)).status, 200);

    const bis = 2 * FRIST + 10_000;
    assert.ok(await anSuchende.erwarte(hinweis('erinnerung', id), bis), 'Erinnerung');
    assert.ok(await anSuchende.erwarte(hinweis('an-koordination', id), bis), 'an die Koordination');
    assert.ok(await anKoordination.erwarte(hinweis('an-koordination', id), bis), 'Koordination der Region');
    assert.deepEqual(arten(anHelfende, id), ['neue-anfrage'], 'die helfende Person erhält keine Eskalation');
  });

test('Hinweise zu Unterwegs, Erledigt und Abbruch', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const [erste, zweite] = await helfende(t, 2);
  const suchende = await neuesKonto();
  const [anErste, anZweite, anSuchende] = await Promise.all([erste, zweite, suchende].map((konto) => verbunden(t, konto.token)));

  // Zusage, danach unterwegs: Hinweis an die anfragende Person; Abbruch: Hinweis an die zusagende Person
  const angenommen = await anfrage(suchende.token, 1);
  const v1 = vorschlagVon(angenommen.vorschlaege, erste);
  assert.equal((await anfragen(suchende.token, angenommen.id, v1.id)).status, 200);
  assert.equal((await aufruf('POST', `/api/vorschlaege/${v1.id}/annehmen`, { token: erste.token })).status, 200);
  assert.equal((await aufruf('POST', `/api/einsaetze/${angenommen.id}/unterwegs`, { token: erste.token })).status, 204);
  assert.ok(await anSuchende.erwarte(hinweis('unterwegs', angenommen.id)), 'unterwegs');
  assert.equal((await aufruf('POST', `/api/anfragen/${angenommen.id}/abbrechen`, { token: suchende.token })).status, 204);
  assert.ok(await anErste.erwarte(hinweis('abgebrochen', angenommen.id)), 'abgebrochen');

  // Erledigt: Hinweis an die anfragende Person
  const abgeschlossen = await anfrage(suchende.token, 1);
  const v3 = vorschlagVon(abgeschlossen.vorschlaege, erste);
  assert.equal((await anfragen(suchende.token, abgeschlossen.id, v3.id)).status, 200);
  assert.equal((await aufruf('POST', `/api/vorschlaege/${v3.id}/annehmen`, { token: erste.token })).status, 200);
  assert.equal((await aufruf('POST', `/api/einsaetze/${abgeschlossen.id}/erledigt`, { token: erste.token, daten: { auftragswert: 120 } })).status, 204);
  assert.ok(await anSuchende.erwarte(hinweis('erledigt', abgeschlossen.id)), 'erledigt');

  // Abbruch vor der Zusage: Wer angefragt ist, erfährt, dass die Anfrage nicht mehr offen ist
  const offen = await anfrage(suchende.token, 1);
  const v2 = vorschlagVon(offen.vorschlaege, zweite);
  assert.equal((await anfragen(suchende.token, offen.id, v2.id)).status, 200);
  assert.equal((await aufruf('POST', `/api/anfragen/${offen.id}/abbrechen`, { token: suchende.token })).status, 204);
  assert.ok(await anZweite.erwarte(hinweis('nicht-mehr-offen', offen.id, v2.id)), 'nicht mehr offen');

  await warten(500);
  assert.deepEqual(arten(anZweite, angenommen.id), [], 'nur wer beteiligt ist');
  assert.deepEqual(arten(anErste, offen.id), []);
});
