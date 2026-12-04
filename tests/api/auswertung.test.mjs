// Schnittstellentests: Auswertung auf Klick nach Region und Zeitraum, nachträgliche Kategoriewahl und die Vorschläge
// der Testdaten. Die Anfragen liegen in 3115 Gerzensee mit der Kategorie Transport- und Umzugshilfe, die dort sonst
// kein Test verwendet; das Profil zieht am Ende weg und ist dann wieder in Prüfung.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { aufruf, neuesKonto, testkonto, helferprofil, HELFENDE, BERN, OHNE_TESTPASSWORT } from './hilfen.mjs';

const ort = { plz: '3115', ort: 'Gerzensee' };
const preise = { anfahrtChf: 35, stundenansatzChf: 90 };
const koordination = () => testkonto('dora.probe@beispiel.invalid');
const betrieb = () => testkonto('hans.betrieb@beispiel.invalid');
const bericht = (token, abfrage = '') => aufruf('GET', `/api/auswertung${abfrage}`, { token });

async function helfende(t) {
  const helfer = await helferprofil({
    ...ort, radiusKm: 10, skills: ['transporthilfe'], preise, koordination: await koordination(), typ: 1,
    betriebsname: `Zügeldienst Gerzensee ${Date.now()}`,
  });
  t.after(async () => {
    const profil = (await aufruf('GET', '/api/helferprofil', { token: helfer.token })).inhalt;
    await aufruf('PUT', '/api/helferprofil', {
      token: helfer.token,
      daten: { typ: 1, betriebsname: profil.betriebsname, plz: '3011', ort: 'Bern', radiusKm: 10, skillIds: profil.skills.map((s) => s.id), ...preise },
    });
  });
  return helfer;
}

test('Auswertung nur für Koordination und Plattformbetrieb; Zeitraum und Region werden geprüft', { skip: OHNE_TESTPASSWORT }, async () => {
  assert.equal((await bericht(undefined)).status, 401);
  assert.equal((await bericht((await neuesKonto()).token)).status, 403);
  assert.equal((await bericht((await neuesKonto(BERN, HELFENDE)).token)).status, 403);
  assert.equal((await bericht(await testkonto('greta.muster@beispiel.invalid'))).status, 403, 'Mandantenadministration');

  const ungueltig = await bericht(await koordination(), '?zeitraum=jahr');
  assert.equal(ungueltig.status, 400);
  assert.equal(ungueltig.inhalt.feld, 'zeitraum');
  assert.equal((await bericht(await betrieb(), '?region=gibt-es-nicht')).status, 400);

  const woche = await bericht(await koordination(), '?zeitraum=woche&datum=2026-12-04');
  assert.equal(woche.status, 200);
  assert.equal(woche.inhalt.zeitraum, 'woche');
  assert.equal(woche.inhalt.von, '2026-11-28');
  assert.equal(woche.inhalt.bis, '2026-12-04');
  assert.equal(woche.inhalt.gebuehrensatz, 10);
  assert.deepEqual(woche.inhalt.regionen, [], 'Koordination ohne Übersicht je Region');
});

test('Erledigter Einsatz mit Auftragswert und Gebühr im Bericht des Tages, ohne Personendaten der anfragenden Person', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const helfer = await helfende(t);
  const suchende = await neuesKonto(BERN, 0, { anzeigename: 'Auswertung Geheim', telefon: '031 555 31 50' });
  const kategorieId = (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === 'transporthilfe').id;
  const erfasst = await aufruf('POST', '/api/anfragen', { token: suchende.token, daten: { kategorieId, prioritaet: 1, ...ort, adresse: 'Seeweg 9' } });
  const id = erfasst.inhalt.id;
  const vorschlag = (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token: suchende.token })).inhalt
    .find((v) => v.helferprofilId === helfer.profil.id);
  assert.equal((await aufruf('POST', `/api/anfragen/${id}/vorschlaege/${vorschlag.id}/anfragen`, { token: suchende.token })).status, 200);
  assert.equal((await aufruf('POST', `/api/vorschlaege/${vorschlag.id}/annehmen`, { token: helfer.token })).status, 200);
  assert.equal((await aufruf('POST', `/api/einsaetze/${id}/erledigt`, { token: helfer.token, daten: { auftragswert: 455.5 } })).status, 204);
  assert.equal((await aufruf('POST', `/api/anfragen/${id}/beanstandung`, { token: suchende.token, daten: { grund: 'Vereinbart waren CHF 400.' } })).status, 204);

  const heute = await bericht(await koordination(), '?zeitraum=tag');
  assert.equal(heute.status, 200);
  const zeile = heute.inhalt.auftraege.find((a) => a.anfrageId === id);
  assert.ok(zeile, 'der Einsatz steht im Bericht');
  assert.equal(zeile.region, 'bern-mittelland');
  assert.equal(zeile.kategorieCode, 'transporthilfe');
  assert.equal(zeile.status, 5);
  assert.equal(zeile.auftragswert, 455.5);
  assert.equal(zeile.vermittlungsgebuehr, 45.55);
  assert.equal(zeile.helfende, helfer.profil.betriebsname);
  assert.equal(zeile.beanstandet, true);
  assert.equal(zeile.geklaert, false);
  assert.doesNotMatch(JSON.stringify(heute.inhalt), /Auswertung Geheim|5553150|Seeweg|Vereinbart waren/, 'keine Daten der anfragenden Person, kein Grund');

  const k = heute.inhalt.kennzahlen;
  assert.ok(k.neueAnfragen >= 1 && k.zugesagt >= 1 && k.erledigt >= 1);
  assert.ok(k.auftragsvolumen >= 455.5);
  assert.ok(k.vermittlungsgebuehren >= 45.55);
  assert.ok(k.gebuehrenBeanstandet >= 45.55, 'Gebühr der offenen Beanstandung zurückgestellt');
  assert.ok(k.aktuellBeanstandet >= 1);
  assert.equal(typeof k.medianMinutenBisZusage, 'number');
  const anbieter = heute.inhalt.anbieter.find((a) => a.name === helfer.profil.betriebsname);
  assert.deepEqual({ erledigt: anbieter.erledigt, volumen: anbieter.auftragsvolumen, beanstandet: anbieter.beanstandet }, { erledigt: 1, volumen: 455.5, beanstandet: 1 });

  // Plattformbetrieb: alle Regionen mit Übersicht je Region, mit Filter nur die gewählte
  const alle = (await bericht(await betrieb(), '?zeitraum=tag')).inhalt;
  assert.ok(alle.auftraege.some((a) => a.anfrageId === id));
  assert.ok(alle.regionen.some((r) => r.region === 'bern-mittelland' && r.erledigt >= 1));
  const biel = (await bericht(await betrieb(), '?zeitraum=tag&region=biel-seeland')).inhalt;
  assert.equal(biel.region, 'biel-seeland');
  assert.equal(biel.auftraege.some((a) => a.anfrageId === id), false);
  assert.deepEqual(biel.regionen, []);

  // Im Protokoll Zeitraum und Region, keine Zahlen
  const eintrag = (await aufruf('GET', '/api/protokoll?aktion=Auswertung.Erstellt&anzahl=20', { token: await betrieb() })).inhalt
    .find((e) => e.detail.endsWith('Region biel-seeland'));
  assert.match(eintrag.detail, /^tag \d{4}-\d{2}-\d{2} bis \d{4}-\d{2}-\d{2}, Region biel-seeland$/);
});

test('Ohne Kategorie erfasst: Kategorie nachträglich wählen, danach kommen Vorschläge', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const helfer = await helfende(t);
  const suchende = await neuesKonto();
  const fremde = await neuesKonto();
  const kategorien = (await aufruf('GET', '/api/kategorien')).inhalt;
  const transport = kategorien.find((k) => k.code === 'transporthilfe').id;

  // Ein Text, den keine Stufe sicher einordnet
  const erfasst = await aufruf('POST', '/api/anfragen', { token: suchende.token, daten: { freitext: 'xq zv blorp', ...ort } });
  assert.equal(erfasst.status, 201);
  const id = erfasst.inhalt.id;
  if (erfasst.inhalt.kategorieId !== null) {
    t.skip('Ein echtes Sprachmodell hat den Text eingeordnet; die CI verwendet die Attrappe');
    return;
  }

  const waehlen = (token, kategorieId) => aufruf('POST', `/api/anfragen/${id}/kategorie`, { token, daten: { kategorieId } });
  assert.equal((await waehlen(undefined, transport)).status, 401);
  assert.equal((await waehlen(helfer.token, transport)).status, 403);
  assert.equal((await waehlen(fremde.token, transport)).status, 404);
  assert.equal((await waehlen(suchende.token, '00000000-0000-0000-0000-000000000001')).status, 400);

  const gewaehlt = await waehlen(suchende.token, transport);
  assert.equal(gewaehlt.status, 200);
  assert.equal(gewaehlt.inhalt.anfrage.kategorieId, transport);
  assert.ok(gewaehlt.inhalt.vorschlaege >= 1);
  const vorschlaege = (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token: suchende.token })).inhalt;
  assert.ok(vorschlaege.some((v) => v.helferprofilId === helfer.profil.id), 'die helfende Person ist vorgeschlagen');
  assert.equal((await waehlen(suchende.token, transport)).status, 409, 'nur einmal');

  const eintrag = (await aufruf('GET', '/api/protokoll?aktion=Anfrage.Eingeordnet&anzahl=500', { token: await koordination() })).inhalt
    .find((e) => e.objektId === id && e.detail === 'Kategorieauswahl nachträglich');
  assert.ok(eintrag, 'nachträgliche Wahl protokolliert');
});

test('Testdaten: Die Anfrage mit Kategorie hat Vorschläge, beide beginnen im Verlauf mit «offen»', { skip: OHNE_TESTPASSWORT }, async () => {
  const anna = await testkonto('anna.beispiel@beispiel.invalid');
  const eigene = (await aufruf('GET', '/api/anfragen/meine', { token: anna })).inhalt;
  const testanfrage = eigene.find((a) => a.freitext === 'Der Wasserhahn in der Küche tropft stark.');
  assert.ok(testanfrage);
  const vorschlaege = (await aufruf('GET', `/api/anfragen/${testanfrage.id}/vorschlaege`, { token: anna })).inhalt;
  assert.ok(vorschlaege.length >= 1, 'Vorschläge der Testdaten');
  const verlauf = (await aufruf('GET', `/api/anfragen/${testanfrage.id}/verlauf`, { token: anna })).inhalt;
  assert.equal(verlauf[0].status, 1, 'erster Eintrag offen');

  const emil = await testkonto('emil.exempel@beispiel.invalid');
  const ohneKategorie = (await aufruf('GET', '/api/anfragen/meine', { token: emil })).inhalt[0];
  assert.equal((await aufruf('GET', `/api/anfragen/${ohneKategorie.id}/verlauf`, { token: emil })).inhalt[0].status, 1);
});
