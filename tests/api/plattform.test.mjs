// Schnittstellentests: Verwaltung durch Plattformbetrieb und Mandantenadministration. Regionen anlegen, ein- und
// ausschalten; Rollen vergeben mit Protokoll, ohne die eigene Rolle; Fehlermeldungen mit fester Kennung «code» für
// die Übersetzung in der Oberfläche.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { aufruf, neuesKonto, testkonto, BERN, BIEL, HELFENDE, OHNE_TESTPASSWORT } from './hilfen.mjs';

const betrieb = () => testkonto('hans.betrieb@beispiel.invalid');

test('Regionen verwaltet nur der Plattformbetrieb', { skip: OHNE_TESTPASSWORT }, async () => {
  assert.equal((await aufruf('GET', '/api/mandanten/verwaltung')).status, 401);
  for (const adresse of ['dora.probe@beispiel.invalid', 'greta.muster@beispiel.invalid']) {
    const token = await testkonto(adresse);
    assert.equal((await aufruf('GET', '/api/mandanten/verwaltung', { token })).status, 403, adresse);
    assert.equal((await aufruf('PUT', '/api/mandanten/bern-mittelland/aktiv', { token, daten: { aktiv: false } })).status, 403, adresse);
  }

  const liste = await aufruf('GET', '/api/mandanten/verwaltung', { token: await betrieb() });
  assert.equal(liste.status, 200);
  const bern = liste.inhalt.find((r) => r.kennung === BERN);
  assert.equal(bern.aktiv, true);
  assert.equal(bern.anzahlGemeinden, 74);
  assert.ok(bern.anzahlKonten >= 4 && bern.anzahlHelferprofile >= 2 && bern.anzahlAnfragen >= 1);
  assert.ok(liste.inhalt.some((r) => r.kennung === BIEL));
});

test('Neue Region ohne Deployment: anlegen, ausschalten, wieder einschalten, je im Protokoll', { skip: OHNE_TESTPASSWORT }, async () => {
  const token = await betrieb();
  const kennung = `test-${randomUUID().slice(0, 8)}`;
  const angelegt = await aufruf('POST', '/api/mandanten', { token, daten: { schluessel: kennung, name: 'Testregion', gemeinden: [] } });
  assert.equal(angelegt.status, 201);
  assert.ok((await aufruf('GET', '/api/mandanten')).inhalt.some((r) => r.schluessel === kennung), 'öffentlich sichtbar');

  assert.equal((await aufruf('PUT', `/api/mandanten/${kennung}/aktiv`, { token, daten: { aktiv: false } })).status, 204);
  assert.equal((await aufruf('GET', '/api/mandanten')).inhalt.some((r) => r.schluessel === kennung), false, 'ausgeschaltet nicht öffentlich');
  const verwaltung = (await aufruf('GET', '/api/mandanten/verwaltung', { token })).inhalt.find((r) => r.kennung === kennung);
  assert.equal(verwaltung.aktiv, false, 'in der Verwaltung weiterhin sichtbar');
  // Registrieren in einer ausgeschalteten Region ist nicht möglich
  const registrierung = await aufruf('POST', '/api/auth/registrierung', {
    daten: { eMail: `${kennung}@beispiel.invalid`, passwort: 'ein-langes-passwort', anzeigename: 'Test', kontoart: 0, mandant: kennung },
  });
  assert.equal(registrierung.status, 400);
  assert.equal(registrierung.inhalt.code, 'unbekannte-region');

  assert.equal((await aufruf('PUT', `/api/mandanten/${kennung}/aktiv`, { token, daten: { aktiv: true } })).status, 204);
  assert.ok((await aufruf('GET', '/api/mandanten')).inhalt.some((r) => r.schluessel === kennung));
  assert.equal((await aufruf('PUT', '/api/mandanten/gibt-es-nicht/aktiv', { token, daten: { aktiv: true } })).status, 404);

  const protokoll = (await aufruf('GET', '/api/protokoll?anzahl=200', { token })).inhalt.filter((e) => e.objektId === kennung);
  assert.deepEqual(protokoll.map((e) => e.aktion).sort(), ['Region.Angelegt', 'Region.Ausgeschaltet', 'Region.Eingeschaltet']);
});

test('Rollen: Änderung im Protokoll, die eigene Rolle bleibt unverändert', { skip: OHNE_TESTPASSWORT }, async () => {
  const { konto } = await neuesKonto(BIEL, HELFENDE);
  const greta = await testkonto('greta.muster@beispiel.invalid');
  const eigeneId = (await aufruf('GET', '/api/auth/ich', { token: greta })).inhalt.id;

  assert.equal((await aufruf('PUT', `/api/konten/${konto.id}/rolle`, { token: greta, daten: { rolle: 'Koordination' } })).status, 204);
  const eigene = await aufruf('PUT', `/api/konten/${eigeneId}/rolle`, { token: greta, daten: { rolle: 'Hilfesuchende' } });
  assert.equal(eigene.status, 409);
  assert.equal(eigene.inhalt.code, 'eigene-rolle');

  // Die Mandantenadministration sieht nur ihre Region, mit Regionsname
  const liste = (await aufruf('GET', '/api/konten', { token: greta })).inhalt;
  assert.ok(liste.every((k) => k.region === BIEL));
  assert.equal(liste.find((k) => k.id === konto.id).rolle, 'Koordination');
  assert.equal(liste.find((k) => k.id === konto.id).regionName, 'Soforthilfe Biel/Seeland');

  const eintrag = (await aufruf('GET', '/api/protokoll?aktion=Konto.RolleGeaendert&anzahl=200', { token: greta })).inhalt
    .find((e) => e.objektId === konto.id);
  assert.equal(eintrag.detail, 'Helfende zu Koordination');
});

test('Fehlermeldungen tragen eine feste Kennung für die Übersetzung', { skip: OHNE_TESTPASSWORT }, async () => {
  const mehrwert = await aufruf('POST', '/api/auth/registrierung', {
    daten: { eMail: `${randomUUID()}@beispiel.invalid`, passwort: 'ein-langes-passwort', anzeigename: 'Test', kontoart: 0, mandant: BERN, telefon: '0900 123 456' },
  });
  assert.equal(mehrwert.inhalt.code, 'kostenpflichtige-telefonnummer');
  assert.equal(mehrwert.inhalt.fehler, 'Nummern mit 0900 (sowie 0901 und 0906) sind kostenpflichtig und werden nicht akzeptiert.');

  const plz = await aufruf('POST', '/api/anfragen/vorschau', { daten: { kategorieId: (await aufruf('GET', '/api/kategorien')).inhalt[0].id, plz: '8001' } });
  assert.equal(plz.inhalt.code, 'keine-region-fuer-die-postleitzahl');
  assert.deepEqual(plz.inhalt.werte, { plz: '8001' });

  assert.equal((await aufruf('GET', '/api/auth/ich')).inhalt.code, 'status-401');
  assert.equal((await aufruf('GET', '/api/konten', { token: (await neuesKonto()).token })).inhalt.code, 'status-403');
  const eingabe = await aufruf('POST', '/api/auth/registrierung', { daten: { eMail: 'keine-adresse' } });
  assert.equal(eingabe.inhalt.code, 'eingaben-pruefen');
  const falscheRegion = await aufruf('GET', '/api/anfragen/meine', { token: (await neuesKonto()).token, region: BIEL });
  assert.equal(falscheRegion.status, 403);
  assert.equal(falscheRegion.inhalt.code, 'falsche-region');
});
