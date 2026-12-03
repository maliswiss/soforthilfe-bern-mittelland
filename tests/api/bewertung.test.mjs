// Schnittstellentests: Rückmeldungen der anfragenden Person nach dem Abschluss, Beanstandung des gemeldeten
// Auftragswerts und Bewertung des Einsatzes. Die Anfragen liegen in 3128 Kirchenthurnen mit den Kategorien
// Lieferdienst (kostenpflichtig) und Begleitung (kostenlos), die dort sonst kein Test verwendet; die Profile ziehen am
// Ende weg und sind dann wieder in Prüfung.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { aufruf, neuesKonto, testkonto, helferprofil, verbunden, OHNE_TESTPASSWORT } from './hilfen.mjs';

const ort = { plz: '3128', ort: 'Kirchenthurnen' };
const preise = { anfahrtChf: 20, stundenansatzChf: 60 };
const koordination = () => testkonto('dora.probe@beispiel.invalid');

const beanstanden = (token, id, grund) => aufruf('POST', `/api/anfragen/${id}/beanstandung`, { token, daten: { grund } });
const bewerten = (token, id, daten) => aufruf('POST', `/api/anfragen/${id}/bewertung`, { token, daten });
const erledigt = (token, id, auftragswert) => aufruf('POST', `/api/einsaetze/${id}/erledigt`, { token, daten: { auftragswert } });
const anfrageVon = async (token, id) => (await aufruf('GET', `/api/anfragen/${id}`, { token })).inhalt;
const einsatzVon = async (token, id) => (await aufruf('GET', '/api/einsaetze', { token })).inhalt.find((e) => e.anfrageId === id);
const protokoll = async (aktion, id) => (await aufruf('GET', `/api/protokoll?aktion=${aktion}&anzahl=500`, { token: await koordination() }))
  .inhalt.find((e) => e.objektId === id);

// Helfende Person mit beiden Kategorien; am Ende zieht sie weg
async function helfende(t) {
  const helfer = await helferprofil({ ...ort, radiusKm: 10, skills: ['lieferdienst', 'begleitung'], preise, koordination: await koordination() });
  t.after(async () => {
    const profil = (await aufruf('GET', '/api/helferprofil', { token: helfer.token })).inhalt;
    await aufruf('PUT', '/api/helferprofil', {
      token: helfer.token,
      daten: { typ: 0, plz: '3011', ort: 'Bern', radiusKm: 10, skillIds: profil.skills.map((s) => s.id), ...preise },
    });
  });
  return helfer;
}

// Anfrage der suchenden Person, die helfende Person angefragt und zugesagt
async function zugesagt(suchende, helfer, kategorie) {
  const kategorieId = (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === kategorie).id;
  const erfasst = await aufruf('POST', '/api/anfragen', { token: suchende.token, daten: { kategorieId, prioritaet: 1, ...ort } });
  assert.equal(erfasst.status, 201);
  const id = erfasst.inhalt.id;
  const vorschlag = (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token: suchende.token })).inhalt
    .find((v) => v.helferprofilId === helfer.profil.id);
  assert.ok(vorschlag, 'die helfende Person ist unter den Vorschlägen');
  assert.equal((await aufruf('POST', `/api/anfragen/${id}/vorschlaege/${vorschlag.id}/anfragen`, { token: suchende.token })).status, 200);
  assert.equal((await aufruf('POST', `/api/vorschlaege/${vorschlag.id}/annehmen`, { token: helfer.token })).status, 200);
  return id;
}

test('Beanstandung und Bewertung nur nach dem Abschluss und nur für die anfragende Person', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const helfer = await helfende(t);
  const suchende = await neuesKonto();
  const fremde = await neuesKonto();
  const id = await zugesagt(suchende, helfer, 'lieferdienst');

  assert.equal((await beanstanden(undefined, id, 'Vereinbart waren CHF 150.')).status, 401);
  assert.equal((await bewerten(undefined, id, { sterne: 4 })).status, 401);
  assert.equal((await beanstanden(helfer.token, id, 'Vereinbart waren CHF 150.')).status, 403, 'nur Hilfesuchende');
  assert.equal((await bewerten(helfer.token, id, { sterne: 4 })).status, 403);
  assert.equal((await beanstanden(fremde.token, id, 'Vereinbart waren CHF 150.')).status, 404, 'fremde Anfrage');
  assert.equal((await bewerten(fremde.token, id, { sterne: 4 })).status, 404);

  // Vor dem Abschluss gibt es weder einen gemeldeten Auftragswert noch etwas zu bewerten
  const zuFrueh = await beanstanden(suchende.token, id, 'Vereinbart waren CHF 150.');
  assert.equal(zuFrueh.status, 409);
  assert.equal(zuFrueh.inhalt.fehler, 'Beanstanden lässt sich nur ein gemeldeter Auftragswert.');
  const vorAbschluss = await bewerten(suchende.token, id, { sterne: 4 });
  assert.equal(vorAbschluss.status, 409);
  assert.equal(vorAbschluss.inhalt.fehler, 'Eine Bewertung ist erst nach dem Abschluss möglich.');
});

test('Beanstandung: einmal, mit Grund; die zusagende Person sieht sie und erhält einen Hinweis', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const helfer = await helfende(t);
  const suchende = await neuesKonto();
  const anHelfende = await verbunden(t, helfer.token);
  const id = await zugesagt(suchende, helfer, 'lieferdienst');
  assert.equal((await erledigt(helfer.token, id, 215.5)).status, 204);

  for (const grund of [undefined, '', '  zu ', 'x'.repeat(501)]) {
    const ungueltig = await beanstanden(suchende.token, id, grund);
    assert.equal(ungueltig.status, 400);
    assert.equal(ungueltig.inhalt.fehler, 'Bitte beschreiben Sie in 5 bis 500 Zeichen, was am Betrag nicht stimmt.');
    assert.equal(ungueltig.inhalt.feld, 'grund');
  }

  assert.equal((await beanstanden(suchende.token, id, '  Vereinbart waren CHF 150. ')).status, 204);
  const zweite = await beanstanden(suchende.token, id, 'Noch einmal beanstandet.');
  assert.equal(zweite.status, 409);
  assert.equal(zweite.inhalt.fehler, 'Dieser Auftragswert wurde bereits beanstandet.');

  // Der Einsatz bleibt abgeschlossen; beide Seiten sehen Zeitpunkt und Grund
  const anfrage = await anfrageVon(suchende.token, id);
  assert.equal(anfrage.status, 5);
  assert.equal(anfrage.beanstandungsgrund, 'Vereinbart waren CHF 150.');
  assert.ok(!Number.isNaN(Date.parse(anfrage.beanstandetAm)));
  const einsatz = await einsatzVon(helfer.token, id);
  assert.equal(einsatz.beanstandungsgrund, 'Vereinbart waren CHF 150.');
  assert.equal(einsatz.vermittlungsgebuehr, 21.55, 'die Gebühr bleibt, die Koordination klärt den Fall');
  assert.ok(await anHelfende.erwarte((h) => h.art === 'beanstandet' && h.anfrageId === id), 'Hinweis an die zusagende Person');

  // Im Protokoll nur der gemeldete Betrag, nie der Grund
  assert.equal((await protokoll('Anfrage.Beanstandet', id))?.detail, 'Auftragswert CHF 215.50');
});

test('Bewertung: einmal je Anfrage, 1 bis 5 Sterne, der Durchschnitt fliesst in das Matching ein', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const helfer = await helfende(t);
  const suchende = await neuesKonto();
  const anHelfende = await verbunden(t, helfer.token);
  const erste = await zugesagt(suchende, helfer, 'lieferdienst');
  assert.equal((await erledigt(helfer.token, erste, 80)).status, 204);

  for (const daten of [{}, { sterne: 0 }, { sterne: 6 }, { sterne: -1 }]) {
    const ungueltig = await bewerten(suchende.token, erste, daten);
    assert.equal(ungueltig.status, 400);
    assert.equal(ungueltig.inhalt.fehler, 'Bitte vergeben Sie 1 bis 5 Sterne.');
    assert.equal(ungueltig.inhalt.feld, 'sterne');
  }
  const zuLang = await bewerten(suchende.token, erste, { sterne: 4, text: 'x'.repeat(501) });
  assert.equal(zuLang.status, 400);
  assert.equal(zuLang.inhalt.feld, 'text');

  assert.equal((await bewerten(suchende.token, erste, { sterne: 4, text: '  Pünktlich und freundlich. ' })).status, 204);
  const zweite = await bewerten(suchende.token, erste, { sterne: 5 });
  assert.equal(zweite.status, 409);
  assert.equal(zweite.inhalt.fehler, 'Diese Anfrage wurde bereits bewertet.');

  // Beide Seiten sehen die Bewertung; das Profil hat einen neuen Durchschnitt
  const anfrage = await anfrageVon(suchende.token, erste);
  assert.equal(anfrage.bewertungSterne, 4);
  assert.equal(anfrage.bewertungText, 'Pünktlich und freundlich.');
  const einsatz = await einsatzVon(helfer.token, erste);
  assert.equal(einsatz.bewertungSterne, 4);
  assert.equal(einsatz.bewertungText, 'Pünktlich und freundlich.');
  let profil = (await aufruf('GET', '/api/helferprofil', { token: helfer.token })).inhalt;
  assert.equal(profil.bewertungsschnitt, 4);
  assert.equal(profil.anzahlBewertungen, 1);
  assert.ok(await anHelfende.erwarte((h) => h.art === 'bewertet' && h.anfrageId === erste), 'Hinweis an die zusagende Person');
  assert.equal((await protokoll('Anfrage.Bewertet', erste))?.detail, '4 Sterne');

  // Eine zweite Bewertung aus einer weiteren Anfrage: Durchschnitt 4.5
  const naechste = await zugesagt(suchende, helfer, 'lieferdienst');
  assert.equal((await erledigt(helfer.token, naechste, 60)).status, 204);
  assert.equal((await bewerten(suchende.token, naechste, { sterne: 5 })).status, 204);
  profil = (await aufruf('GET', '/api/helferprofil', { token: helfer.token })).inhalt;
  assert.equal(profil.bewertungsschnitt, 4.5);
  assert.equal(profil.anzahlBewertungen, 2);

  // Im Matching: neue Vorschläge nennen die Bewertung und rechnen mit 4.5 von 5 Sternen
  const kategorieId = (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === 'lieferdienst').id;
  const andere = await neuesKonto();
  const neu = (await aufruf('POST', '/api/anfragen', { token: andere.token, daten: { kategorieId, prioritaet: 1, ...ort } })).inhalt;
  const vorschlag = (await aufruf('GET', `/api/anfragen/${neu.id}/vorschlaege`, { token: andere.token })).inhalt
    .find((v) => v.helferprofilId === helfer.profil.id);
  assert.ok(vorschlag, 'die helfende Person ist weiter unter den Vorschlägen');
  assert.equal(vorschlag.bewertungsschnitt, 4.5);
  assert.equal(vorschlag.anzahlBewertungen, 2);
  assert.equal(vorschlag.kriterien.find((k) => k.kriterium === 'bewertung').teilpunkte, 0.9);
  assert.match(vorschlag.begruendung, /Bewertung 4\.5 von 5 \(2 Bewertungen\)/);
});

test('Kostenlose Kategorie: bewerten ja, beanstanden nein', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const helfer = await helfende(t);
  const suchende = await neuesKonto();
  const id = await zugesagt(suchende, helfer, 'begleitung');
  assert.equal((await erledigt(helfer.token, id, null)).status, 204);

  const beanstandung = await beanstanden(suchende.token, id, 'Es gab gar keinen Betrag.');
  assert.equal(beanstandung.status, 409);
  assert.equal(beanstandung.inhalt.fehler, 'Beanstanden lässt sich nur ein gemeldeter Auftragswert.');
  assert.equal((await bewerten(suchende.token, id, { sterne: 5 })).status, 204);
  assert.equal((await anfrageVon(suchende.token, id)).bewertungSterne, 5);
  assert.equal((await protokoll('Anfrage.Bewertet', id))?.detail, '5 Sterne');
});
