// Schnittstellentests: Schutz der Standortdaten. Vor der Zusage nur Postleitzahl und Ort, die genaue Adresse erst nach
// der Zusage und nur für die Beteiligten; nach dem Abschluss bleiben Adresse und Kontaktdaten 7 Tage sichtbar, danach
// löscht die Bereinigung die Adresse, nach einem Abbruch sofort. Die Anfragen liegen in 3125 Toffen, Kategorie
// Reinigung nach Schäden; die Profile ziehen am Ende weg.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { aufruf, neuesKonto, testkonto, helferprofil, wegziehen, OHNE_TESTPASSWORT } from './hilfen.mjs';

const ort = { plz: '3125', ort: 'Toffen' };
const TAG = 24 * 60 * 60 * 1000;
const betrieb = () => testkonto('hans.betrieb@beispiel.invalid');
const bereinigen = async () => {
  const antwort = await aufruf('POST', '/api/aufbewahrung/bereinigung', { token: await betrieb() });
  assert.equal(antwort.status, 200);
  return antwort.inhalt;
};
const einsatzVon = async (token, id) => (await aufruf('GET', '/api/einsaetze', { token })).inhalt.find((e) => e.anfrageId === id);
const eigene = async (token, id) => (await aufruf('GET', `/api/anfragen/${id}`, { token })).inhalt;

async function zugesagt(t) {
  const helfer = await helferprofil({ ...ort, radiusKm: 5, skills: ['reinigung'], preise: { anfahrtChf: 30, stundenansatzChf: 80 }, telefon: '0315553125' });
  t.after(() => wegziehen(helfer.token));
  const suchende = await neuesKonto();
  const kategorieId = (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === 'reinigung').id;
  const erfasst = await aufruf('POST', '/api/anfragen', { token: suchende.token, daten: { kategorieId, ...ort, adresse: 'Musterweg 5' } });
  assert.equal(erfasst.status, 201);
  const id = erfasst.inhalt.id;
  const vorschlag = (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token: suchende.token })).inhalt
    .find((v) => v.helferprofilId === helfer.profil.id);
  assert.equal((await aufruf('POST', `/api/anfragen/${id}/vorschlaege/${vorschlag.id}/anfragen`, { token: suchende.token })).status, 200);

  // Vor der Zusage: Postleitzahl und Ort, keine Adresse, kein Name, kein Kontakt
  const offen = (await aufruf('GET', '/api/vorschlaege/offen', { token: helfer.token })).inhalt.find((o) => o.anfrageId === id);
  assert.equal(offen.plz, '3125');
  assert.equal(offen.ort, 'Toffen');
  assert.ok(!('adresse' in offen) && !('kontakt' in offen) && !('name' in offen), 'vor der Zusage ohne Adresse und Kontakt');

  assert.equal((await aufruf('POST', `/api/vorschlaege/${vorschlag.id}/annehmen`, { token: helfer.token })).status, 200);
  return { helfer, suchende, id };
}

test('Bereinigung startet nur der Plattformbetrieb', { skip: OHNE_TESTPASSWORT }, async () => {
  assert.equal((await aufruf('POST', '/api/aufbewahrung/bereinigung')).status, 401);
  for (const adresse of ['anna.beispiel@beispiel.invalid', 'dora.probe@beispiel.invalid', 'greta.muster@beispiel.invalid']) {
    assert.equal((await aufruf('POST', '/api/aufbewahrung/bereinigung', { token: await testkonto(adresse) })).status, 403, adresse);
  }
  const ergebnis = await bereinigen();
  assert.ok(Number.isInteger(ergebnis.adressen) && ergebnis.adressen >= 0);
});

test('Testdaten: Nach Ablauf der Frist kein Kontakt mehr, die Bereinigung löscht die Adresse', { skip: OHNE_TESTPASSWORT }, async () => {
  await bereinigen();
  const anna = await testkonto('anna.beispiel@beispiel.invalid');
  // Die abgeschlossene Anfrage in 3110 Münsingen; ihr Text ist nach der Frist für Inhalte ebenfalls gelöscht
  const alt = (await aufruf('GET', '/api/anfragen/meine', { token: anna })).inhalt
    .find((a) => a.plz === '3110' && a.status === 5);
  assert.ok(alt, 'abgeschlossene Anfrage der Testdaten');
  assert.equal(alt.adresse, null, 'Adresse gelöscht');
  assert.equal(alt.plz, '3110');
  assert.equal(alt.ort, 'Münsingen', 'Postleitzahl und Ort bleiben');

  const einsatz = await einsatzVon(await testkonto('clara.fiktiv@beispiel.invalid'), alt.id);
  assert.equal(einsatz.kontakt, null, 'nach der Frist keine Kontaktdaten');
  assert.equal(Date.parse(einsatz.kontaktBis) - Date.parse(einsatz.erledigtAm), 7 * TAG);
  assert.ok(Date.parse(einsatz.kontaktBis) < Date.now());

  const protokoll = (await aufruf('GET', '/api/protokoll?aktion=Bereinigung.Ausgefuehrt&anzahl=500', { token: await betrieb() })).inhalt;
  assert.ok(protokoll.some((e) => e.region === 'bern-mittelland' && e.objektId === 'bern-mittelland' && /(^|, )Adressen: \d+/.test(e.detail)));
});

test('Nach der Zusage Adresse und Kontakt, nach dem Abschluss noch 7 Tage', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const { helfer, suchende, id } = await zugesagt(t);

  const laufend = await einsatzVon(helfer.token, id);
  assert.equal(laufend.kontakt.adresse, 'Musterweg 5');
  assert.equal(laufend.kontaktBis, null, 'während des Einsatzes ohne Ende');
  const vorschlag = (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token: suchende.token })).inhalt
    .find((v) => v.helferprofilId === helfer.profil.id);
  assert.equal(vorschlag.kontakt.telefon, '0315553125');
  assert.equal(vorschlag.kontaktBis, null);

  assert.equal((await aufruf('POST', `/api/einsaetze/${id}/erledigt`, { token: helfer.token, daten: { auftragswert: 120 } })).status, 204);
  const erledigt = await einsatzVon(helfer.token, id);
  assert.equal(erledigt.kontakt.adresse, 'Musterweg 5', 'nach dem Abschluss noch sichtbar');
  assert.equal(Date.parse(erledigt.kontaktBis) - Date.parse(erledigt.erledigtAm), 7 * TAG);
  const nachher = (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token: suchende.token })).inhalt
    .find((v) => v.helferprofilId === helfer.profil.id);
  assert.ok(nachher.kontakt);
  assert.equal(nachher.kontaktBis, erledigt.kontaktBis);

  // Die Koordination sieht keine Adresse
  const dora = await testkonto('dora.probe@beispiel.invalid');
  const koordination = (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token: dora })).inhalt;
  assert.ok(koordination.every((v) => v.kontakt === null && v.kontaktBis === null));

  await bereinigen();
  assert.equal((await eigene(suchende.token, id)).adresse, 'Musterweg 5', 'innerhalb der Frist bleibt die Adresse');
});

test('Nach einem Abbruch kein Kontakt, die Bereinigung löscht die Adresse sofort', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const { helfer, suchende, id } = await zugesagt(t);
  assert.equal((await aufruf('POST', `/api/anfragen/${id}/abbrechen`, { token: suchende.token })).status, 204);
  const einsatz = await einsatzVon(helfer.token, id);
  assert.equal(einsatz.kontakt, null);
  assert.equal(einsatz.kontaktBis, null);

  await bereinigen();
  const anfrage = await eigene(suchende.token, id);
  assert.equal(anfrage.adresse, null);
  assert.equal(anfrage.plz, '3125');
});
