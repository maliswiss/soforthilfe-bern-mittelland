// Schnittstellentests: Auskunft über die eigenen Daten und Löschung des eigenen Kontos. Die Auskunft enthält nur
// eigene Angaben, nie die der Gegenseite; gelöscht wird nach Bestätigung mit dem Passwort und erst ohne laufenden
// Einsatz. Danach gilt das alte Token nicht mehr, abgeschlossene Einsätze bleiben ohne Personendaten. Die Anfragen
// liegen in 3126 Kaufdorf, Kategorie Transport- und Umzugshilfe; die Profile ziehen am Ende weg.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { aufruf, anmelden, neuesKonto, testkonto, helferprofil, wegziehen, TESTPASSWORT, OHNE_TESTPASSWORT } from './hilfen.mjs';

const ort = { plz: '3126', ort: 'Kaufdorf' };
const preise = { anfahrtChf: 30, stundenansatzChf: 90 };
const auskunft = (token) => aufruf('GET', '/api/konten/ich/daten', { token });
const loeschen = (token, passwort) => aufruf('DELETE', '/api/konten/ich', { token, daten: { passwort } });
const koordination = () => testkonto('dora.probe@beispiel.invalid');

// Betrieb mit Adresse, anfragende Person mit Telefon, Anfrage mit Adresse, Zusage und eine Chatnachricht
async function zugesagt(t) {
  const helfer = await helferprofil({ ...ort, radiusKm: 5, skills: ['transporthilfe'], preise, typ: 1,
    betriebsname: `Umzug Kaufdorf ${Date.now()}`, adresse: 'Werkhofweg 2', telefon: '0315553126' });
  t.after(() => wegziehen(helfer.token));
  const suchende = await neuesKonto(undefined, undefined, { telefon: '0315553127' });
  const kategorieId = (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === 'transporthilfe').id;
  const erfasst = await aufruf('POST', '/api/anfragen', {
    token: suchende.token, daten: { kategorieId, ...ort, adresse: 'Dorfstrasse 9', freitext: 'Ein Schrank muss in den Keller.' },
  });
  assert.equal(erfasst.status, 201);
  const id = erfasst.inhalt.id;
  const vorschlag = (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token: suchende.token })).inhalt
    .find((v) => v.helferprofilId === helfer.profil.id);
  assert.equal((await aufruf('POST', `/api/anfragen/${id}/vorschlaege/${vorschlag.id}/anfragen`, { token: suchende.token })).status, 200);
  assert.equal((await aufruf('POST', `/api/vorschlaege/${vorschlag.id}/annehmen`, { token: helfer.token })).status, 200);
  assert.equal((await aufruf('POST', `/api/anfragen/${id}/nachrichten`, { token: suchende.token, daten: { text: 'Hallo, der Schrank ist schwer.' } })).status, 201);
  return { helfer, suchende, id };
}
const erledigen = (helfer, id) => aufruf('POST', `/api/einsaetze/${id}/erledigt`, { token: helfer.token, daten: { auftragswert: 90 } });

test('Auskunft und Löschung nur angemeldet', async () => {
  assert.equal((await auskunft()).status, 401);
  assert.equal((await loeschen(undefined, 'irgendwas')).status, 401);
});

test('Auskunft: eigene Angaben, nichts von der Gegenseite, im Protokoll ohne Inhalt', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const { helfer, suchende, id } = await zugesagt(t);

  const eigene = await auskunft(suchende.token);
  assert.equal(eigene.status, 200);
  assert.equal(eigene.inhalt.konto.eMail, suchende.adresse);
  assert.equal(eigene.inhalt.konto.telefon, '0315553127');
  assert.equal(eigene.inhalt.konto.rolle, 'Hilfesuchende');
  assert.equal(eigene.inhalt.konto.region, 'Soforthilfe Bern/Mittelland');
  assert.equal(eigene.inhalt.helferprofil, null);
  const anfrage = eigene.inhalt.anfragen.find((a) => a.id === id);
  assert.equal(anfrage.adresse, 'Dorfstrasse 9');
  assert.equal(anfrage.freitext, 'Ein Schrank muss in den Keller.');
  assert.equal(anfrage.status, 'Angenommen');
  assert.deepEqual(eigene.inhalt.nachrichten.map((n) => n.text), ['Hallo, der Schrank ist schwer.']);
  const text = JSON.stringify(eigene.inhalt);
  for (const fremd of [helfer.eMail, helfer.profil.betriebsname, 'Werkhofweg 2', '0315553126']) {
    assert.ok(!text.includes(fremd), `ohne Angaben der helfenden Person: ${fremd}`);
  }

  const betrieb = (await auskunft(helfer.token)).inhalt;
  assert.equal(betrieb.helferprofil.betriebsname, helfer.profil.betriebsname);
  assert.equal(betrieb.helferprofil.adresse, 'Werkhofweg 2');
  assert.deepEqual(betrieb.helferprofil.faehigkeiten, ['Transport- und Umzugshilfe']);
  assert.ok(betrieb.nachweise.length >= 1);
  assert.deepEqual(betrieb.einsaetze.map((e) => e.anfrageId), [id]);
  const textBetrieb = JSON.stringify(betrieb);
  for (const fremd of [suchende.adresse, 'Dorfstrasse 9', '0315553127', 'Hallo, der Schrank ist schwer.']) {
    assert.ok(!textBetrieb.includes(fremd), `ohne Angaben der anfragenden Person: ${fremd}`);
  }

  const protokoll = (await aufruf('GET', '/api/protokoll?aktion=Konto.Auskunft&anzahl=500', { token: await koordination() })).inhalt;
  const eintrag = protokoll.find((e) => e.objektId === suchende.konto.id);
  assert.ok(eintrag);
  assert.equal(eintrag.detail, null);
  await erledigen(helfer, id);
});

test('Löschen: Passwort, laufender Einsatz, danach ohne Personendaten', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const { helfer, suchende, id } = await zugesagt(t);
  // Eine zweite, noch offene Anfrage wird ganz gelöscht
  const kategorieId = (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === 'transporthilfe').id;
  const offen = await aufruf('POST', '/api/anfragen', { token: suchende.token, daten: { kategorieId, ...ort } });
  assert.equal(offen.status, 201);

  const falsch = await loeschen(suchende.token, 'falsches-passwort');
  assert.equal(falsch.status, 400);
  assert.equal(falsch.inhalt.code, 'passwort-falsch');
  assert.equal(falsch.inhalt.feld, 'passwort');
  const laufend = await loeschen(suchende.token, suchende.passwort);
  assert.equal(laufend.status, 409);
  assert.equal(laufend.inhalt.code, 'laufender-einsatz');

  assert.equal((await erledigen(helfer, id)).status, 204);
  assert.equal((await loeschen(suchende.token, suchende.passwort)).status, 204);

  // Das alte Token gilt nicht mehr, die Anmeldung auch nicht; die Adresse ist wieder frei
  assert.equal((await aufruf('GET', '/api/auth/ich', { token: suchende.token })).status, 401);
  await assert.rejects(anmelden(suchende.adresse, suchende.passwort));
  const wieder = await aufruf('POST', '/api/auth/registrierung', {
    daten: { eMail: suchende.adresse, passwort: suchende.passwort, anzeigename: 'Neu', kontoart: 0, mandant: 'bern-mittelland' },
  });
  assert.equal(wieder.status, 200);

  // Der Einsatz bleibt mit Betrag, ohne Text und ohne Kontaktdaten; der Chat ist gelöscht
  const einsatz = (await aufruf('GET', '/api/einsaetze', { token: helfer.token })).inhalt.find((e) => e.anfrageId === id);
  assert.equal(einsatz.status, 5);
  assert.equal(einsatz.auftragswert, 90);
  assert.equal(einsatz.vermittlungsgebuehr, 9);
  assert.equal(einsatz.freitext, null);
  assert.equal(einsatz.kontakt, null);
  assert.deepEqual((await aufruf('GET', `/api/anfragen/${id}/nachrichten`, { token: helfer.token })).inhalt, []);

  const eintrag = (await aufruf('GET', '/api/protokoll?aktion=Konto.Geloescht&anzahl=500', { token: await koordination() })).inhalt
    .find((e) => e.objektId === suchende.konto.id);
  assert.equal(eintrag.detail, 'Auf eigenen Wunsch; Anfragen: 1 gelöscht, 1 ohne Personendaten');
});

test('Helfende löschen: Profil weg, der Einsatz bleibt ohne Bezug zur Person', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const { helfer, suchende, id } = await zugesagt(t);
  assert.equal((await erledigen(helfer, id)).status, 204);
  assert.equal((await loeschen(helfer.token, helfer.passwort)).status, 204);

  const anfrage = (await aufruf('GET', `/api/anfragen/${id}`, { token: suchende.token })).inhalt;
  assert.equal(anfrage.status, 5);
  assert.equal(anfrage.auftragswert, 90);
  const vorschlaege = (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token: suchende.token })).inhalt;
  assert.ok(!vorschlaege.some((v) => v.helferprofilId === helfer.profil.id), 'Profil gelöscht');
  const profile = (await aufruf('GET', '/api/koordination/helferprofile', { token: await koordination() })).inhalt;
  assert.ok(!JSON.stringify(profile).includes(helfer.profil.betriebsname));
});

test('Der Plattformbetrieb wird nicht über die Oberfläche gelöscht', { skip: OHNE_TESTPASSWORT }, async () => {
  const antwort = await loeschen(await testkonto('hans.betrieb@beispiel.invalid'), TESTPASSWORT);
  assert.equal(antwort.status, 409);
  assert.equal(antwort.inhalt.code, 'plattformbetrieb-nicht-loeschbar');
});
