// Schnittstellentests: Antwortfrist ohne Zusage. Nach der Frist eine Erinnerung an die anfragende Person, nach der
// doppelten Frist die Übergabe an die Koordination. Braucht eine Schnittstelle mit kurzer Frist für tiefe
// Dringlichkeit: ANTWORTFRIST_SEKUNDEN nennt sie (in der CI 2 Sekunden); ohne diesen Wert werden die Tests
// übersprungen. Die Anfragen liegen in 3317 Limpach, Kategorie Panne und Abschleppdienst, die sonst kein Test
// verwendet; das Profil zieht am Ende weg und ist dann wieder in Prüfung.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { setTimeout as warten } from 'node:timers/promises';
import { aufruf, neuesKonto, testkonto, helferprofil, OHNE_TESTPASSWORT } from './hilfen.mjs';

const FRIST = Number(process.env.ANTWORTFRIST_SEKUNDEN ?? 0) * 1000;
const OHNE_KURZE_FRIST = FRIST > 0 ? false : 'ANTWORTFRIST_SEKUNDEN ist nicht gesetzt';
const ueberspringen = OHNE_TESTPASSWORT || OHNE_KURZE_FRIST;

const limpach = { plz: '3317', ort: 'Limpach' };
const preise = { anfahrtChf: 30, stundenansatzChf: 90 };
const koordination = () => testkonto('dora.probe@beispiel.invalid');
const lies = async (token, id) => (await aufruf('GET', `/api/anfragen/${id}`, { token })).inhalt;

async function helfer(t) {
  const profil = await helferprofil({ ...limpach, radiusKm: 10, skills: ['pannenhilfe'], preise, koordination: await koordination() });
  t.after(async () => {
    const gespeichert = (await aufruf('GET', '/api/helferprofil', { token: profil.token })).inhalt;
    await aufruf('PUT', '/api/helferprofil', {
      token: profil.token,
      daten: { typ: 0, plz: '3011', ort: 'Bern', radiusKm: 10, skillIds: gespeichert.skills.map((s) => s.id), ...preise },
    });
  });
  return profil;
}

async function anfrage(token) {
  const kategorieId = (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === 'pannenhilfe').id;
  const erfasst = await aufruf('POST', '/api/anfragen', { token, daten: { kategorieId, prioritaet: 0, ...limpach } });
  assert.equal(erfasst.status, 201);
  const vorschlaege = (await aufruf('GET', `/api/anfragen/${erfasst.inhalt.id}/vorschlaege`, { token })).inhalt;
  return { id: erfasst.inhalt.id, vorschlaege };
}

// Wartet, bis die Bedingung erfüllt ist, höchstens bis zur doppelten Frist und zehn Sekunden mehr.
async function bis(bedingung) {
  const ende = Date.now() + 2 * FRIST + 10_000;
  while (Date.now() < ende) {
    const wert = await bedingung();
    if (wert) return wert;
    await warten(250);
  }
  return null;
}

test('Ohne Zusage: Erinnerung nach der Frist, Koordination nach der doppelten Frist', { skip: ueberspringen }, async (t) => {
  const pannenhilfe = await helfer(t);
  const { token } = await neuesKonto();
  const { id, vorschlaege } = await anfrage(token);
  const vorschlag = vorschlaege.find((v) => v.helferprofilId === pannenhilfe.profil.id);
  const angefragt = await aufruf('POST', `/api/anfragen/${id}/vorschlaege/${vorschlag.id}/anfragen`, { token });
  const angefragtAm = Date.parse(angefragt.inhalt.find((v) => v.id === vorschlag.id).angefragtAm);
  assert.equal((await lies(token, id)).erinnertAm, null);

  const erinnert = await bis(async () => { const a = await lies(token, id); return a.erinnertAm ? a : null; });
  assert.ok(erinnert, 'Erinnerung nach der Frist');
  assert.ok(Date.parse(erinnert.erinnertAm) - angefragtAm >= FRIST, 'nicht vor Ablauf der Frist');

  const uebergeben = await bis(async () => { const a = await lies(token, id); return a.anKoordinationAm ? a : null; });
  assert.ok(uebergeben, 'Übergabe an die Koordination');
  assert.ok(Date.parse(uebergeben.anKoordinationAm) - angefragtAm >= 2 * FRIST, 'nicht vor der doppelten Frist');
  assert.equal(uebergeben.status, 2, 'die Anfrage bleibt offen');

  // Die Koordination sieht die Übergabe in der Liste der Region und im Protokoll, jede Stufe genau einmal.
  const dora = await koordination();
  const liste = (await aufruf('GET', '/api/anfragen', { token: dora })).inhalt;
  assert.ok(liste.find((a) => a.id === id)?.anKoordinationAm);
  for (const aktion of ['Anfrage.Erinnerung', 'Anfrage.AnKoordination']) {
    const eintraege = (await aufruf('GET', `/api/protokoll?aktion=${aktion}&anzahl=500`, { token: dora })).inhalt
      .filter((e) => e.objektId === id);
    assert.equal(eintraege.length, 1, aktion);
  }

  // Eine Zusage ist auch nach der Übergabe noch möglich.
  assert.equal((await aufruf('POST', `/api/vorschlaege/${vorschlag.id}/annehmen`, { token: pannenhilfe.token })).status, 200);
});

test('Keine Eskalation nach einer Zusage und ohne angefragte Person', { skip: ueberspringen }, async (t) => {
  const pannenhilfe = await helfer(t);
  const { token } = await neuesKonto();
  const zugesagt = await anfrage(token);
  const vorschlag = zugesagt.vorschlaege.find((v) => v.helferprofilId === pannenhilfe.profil.id);
  await aufruf('POST', `/api/anfragen/${zugesagt.id}/vorschlaege/${vorschlag.id}/anfragen`, { token });
  assert.equal((await aufruf('POST', `/api/vorschlaege/${vorschlag.id}/annehmen`, { token: pannenhilfe.token })).status, 200);
  const nichtAngefragt = await anfrage(token);

  await warten(2 * FRIST + 3000);
  for (const id of [zugesagt.id, nichtAngefragt.id]) {
    const anfrageNachher = await lies(token, id);
    assert.equal(anfrageNachher.erinnertAm, null);
    assert.equal(anfrageNachher.anKoordinationAm, null);
  }
});
