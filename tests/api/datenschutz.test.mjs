// Schnittstellentests: Kontrollpunkte des Datenschutzkonzepts, die über einzelne Funktionen hinausgehen. Öffentliche
// Schnittstellen geben keine Personendaten heraus; die genaue Adresse einer Anfrage sieht nur die anfragende Person,
// nicht die Koordination, die Mandantenadministration oder der Plattformbetrieb; ein ganzer Ablauf vom Erfassen bis
// zur Löschung hinterlässt im Protokoll keine Namen, Kontaktdaten oder Eingaben. Die Anfragen liegen in 3076 Worb,
// Kategorie Lieferdienst, mit tiefer Dringlichkeit (Suchradius 5 km, ohne Profile aus Bern); die Profile ziehen am
// Ende nach Bern weg.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { aufruf, anmelden, neuesKonto, testkonto, helferprofil, BERN, OHNE_TESTPASSWORT } from './hilfen.mjs';

const ort = { plz: '3076', ort: 'Worb' };
const TIEF = 0;
const preise = { anfahrtChf: 20, stundenansatzChf: 60 };
const koordination = () => testkonto('dora.probe@beispiel.invalid');
const plattformbetrieb = () => testkonto('hans.betrieb@beispiel.invalid');
const kategorieId = async () => (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === 'lieferdienst').id;

// Prüft, dass keine der Angaben im Text vorkommt; meldet die gefundene Angabe
function ohneAngaben(wert, angaben, wo) {
  const text = JSON.stringify(wert);
  for (const angabe of angaben) {
    assert.ok(!text.includes(angabe), `${wo}: «${angabe}» darf nicht vorkommen`);
  }
}

// Betrieb mit Name, Telefon und Adresse; am Ende zieht das Profil mit seinen Preisangaben nach Bern und ist damit
// wieder in Prüfung, damit es in späteren Läufen keinen Vorschlag in Worb belegt
async function betrieb(t) {
  const name = `Lieferung Worb ${Date.now()}`;
  const helfer = await helferprofil({ ...ort, radiusKm: 5, skills: ['lieferdienst'], preise, typ: 1,
    betriebsname: name, adresse: 'Bahnhofstrasse 76', telefon: '0315553076' });
  t.after(async () => {
    const profil = (await aufruf('GET', '/api/helferprofil', { token: helfer.token })).inhalt;
    const weg = await aufruf('PUT', '/api/helferprofil', { token: helfer.token,
      daten: { typ: 1, betriebsname: name, plz: '3011', ort: 'Bern', radiusKm: 10, skillIds: profil.skills.map((s) => s.id), ...preise } });
    assert.equal(weg.status, 200, 'Profil zieht weg');
  });
  return { ...helfer, name, angaben: [helfer.eMail, name, 'Bahnhofstrasse 76', '0315553076'] };
}

// Anfrage mit Adresse und Text, angefragt und zugesagt
async function zugesagt(suchende, helfer, zusatz = {}) {
  const erfasst = await aufruf('POST', '/api/anfragen', {
    token: suchende.token, daten: { kategorieId: await kategorieId(), ...ort, prioritaet: TIEF, adresse: 'Lindenweg 12', ...zusatz },
  });
  assert.equal(erfasst.status, 201);
  const id = erfasst.inhalt.id;
  const vorschlag = (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token: suchende.token })).inhalt
    .find((v) => v.helferprofilId === helfer.profil.id);
  assert.ok(vorschlag, 'der Betrieb ist unter den Vorschlägen');
  assert.equal((await aufruf('POST', `/api/anfragen/${id}/vorschlaege/${vorschlag.id}/anfragen`, { token: suchende.token })).status, 200);
  assert.equal((await aufruf('POST', `/api/vorschlaege/${vorschlag.id}/annehmen`, { token: helfer.token })).status, 200);
  return id;
}

test('Öffentliche Schnittstellen geben keine Personendaten heraus', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const helfer = await betrieb(t);
  const aufrufe = [
    ['GET', '/api/info'], ['GET', '/api/mandanten'], ['GET', '/api/kategorien'], ['GET', '/api/skills'],
    ['GET', `/api/orte?plz=${ort.plz}`], ['GET', '/api/aufbewahrung/fristen'], ['GET', '/api/sprachen'],
  ];
  for (const [methode, pfad] of aufrufe) {
    const antwort = await aufruf(methode, pfad);
    assert.equal(antwort.status, 200, pfad);
    ohneAngaben(antwort.inhalt, [...helfer.angaben, '@beispiel.invalid'], pfad);
  }

  // Die Vorschau ohne Anmeldung zeigt Betriebe nur als Art, ohne Namen und Kontaktdaten
  const vorschau = await aufruf('POST', '/api/anfragen/vorschau', { daten: { kategorieId: await kategorieId(), ...ort, prioritaet: TIEF } });
  assert.equal(vorschau.status, 200);
  assert.ok(vorschau.inhalt.eintraege.some((e) => e.istBetrieb && e.name === null), 'der Betrieb erscheint ohne Namen');
  ohneAngaben(vorschau.inhalt, [...helfer.angaben, '@beispiel.invalid'], 'Vorschau');
});

test('Die genaue Adresse sieht nur die anfragende Person, nicht Koordination, Verwaltung und Betrieb', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const helfer = await betrieb(t);
  const suchende = await neuesKonto();
  const id = await zugesagt(suchende, helfer);

  const eigene = await aufruf('GET', `/api/anfragen/${id}`, { token: suchende.token });
  assert.equal(eigene.inhalt.adresse, 'Lindenweg 12');
  assert.equal((await aufruf('GET', '/api/anfragen', { token: suchende.token })).inhalt.find((a) => a.id === id).adresse, 'Lindenweg 12');

  // Mandantenadministration der Region: ein neues Konto, dem der Plattformbetrieb die Rolle gibt
  const verwaltung = await neuesKonto();
  const betriebToken = await plattformbetrieb();
  assert.equal((await aufruf('PUT', `/api/konten/${verwaltung.konto.id}/rolle`, { token: betriebToken, daten: { rolle: 'Mandantenadministration' } })).status, 204);
  const verwaltungToken = await anmelden(verwaltung.adresse, verwaltung.passwort);

  for (const [rolle, token, region] of [
    ['Koordination', await koordination()], ['Mandantenadministration', verwaltungToken], ['Plattformbetrieb', betriebToken, BERN],
  ]) {
    const einzeln = await aufruf('GET', `/api/anfragen/${id}`, { token, region });
    assert.equal(einzeln.status, 200, rolle);
    assert.equal(einzeln.inhalt.plz, '3076', `${rolle}: Postleitzahl bleibt`);
    assert.equal(einzeln.inhalt.adresse, null, `${rolle}: ohne Adresse`);
    const liste = (await aufruf('GET', '/api/anfragen', { token, region })).inhalt;
    assert.equal(liste.find((a) => a.id === id)?.adresse, null, `${rolle}: Liste ohne Adresse`);
    assert.ok(liste.every((a) => a.adresse === null), `${rolle}: keine Adresse in der Liste`);
  }

  // Die zusagende Person sieht die Adresse über ihren Einsatz
  const einsatz = (await aufruf('GET', '/api/einsaetze', { token: helfer.token })).inhalt.find((e) => e.anfrageId === id);
  assert.equal(einsatz.kontakt.adresse, 'Lindenweg 12');
  assert.equal((await aufruf('POST', `/api/einsaetze/${id}/erledigt`, { token: helfer.token, daten: { auftragswert: 80 } })).status, 204);
});

test('Ein ganzer Ablauf hinterlässt im Protokoll keine Personendaten', { skip: OHNE_TESTPASSWORT }, async (t) => {
  const helfer = await betrieb(t);
  const suchende = await neuesKonto(undefined, undefined, { telefon: '0315553077', anzeigename: 'Ruth Datenschutz' });
  const id = await zugesagt(suchende, helfer, { freitext: 'Bitte Einkäufe für Frau Ruth bringen.', zeitfenster: 'morgen früh' });
  const eingaben = [
    'Ruth Datenschutz', suchende.adresse, '0315553077', 'Lindenweg 12', 'Einkäufe für Frau Ruth', 'morgen früh',
    'Die Tür ist hinten.', 'Ich klingle zweimal.', 'Es waren nur CHF 60 vereinbart.', 'Sehr freundlich und pünktlich.',
    'Mehrere Beschwerden über Verspätungen.', ...helfer.angaben,
  ];

  // Chat, Abschluss, Beanstandung, Klärung, Bewertung, Sperre und Entsperren, Auskunft und Löschung
  assert.equal((await aufruf('POST', `/api/anfragen/${id}/nachrichten`, { token: suchende.token, daten: { text: 'Die Tür ist hinten.' } })).status, 201);
  assert.equal((await aufruf('POST', `/api/anfragen/${id}/nachrichten`, { token: helfer.token, daten: { text: 'Ich klingle zweimal.' } })).status, 201);
  assert.equal((await aufruf('POST', `/api/einsaetze/${id}/erledigt`, { token: helfer.token, daten: { auftragswert: 90 } })).status, 204);
  assert.equal((await aufruf('POST', `/api/anfragen/${id}/beanstandung`, { token: suchende.token, daten: { grund: 'Es waren nur CHF 60 vereinbart.' } })).status, 204);
  const dora = await koordination();
  assert.equal((await aufruf('POST', `/api/koordination/anfragen/${id}/beanstandung/geklaert`, { token: dora })).status, 204);
  assert.equal((await aufruf('POST', `/api/anfragen/${id}/bewertung`, { token: suchende.token, daten: { sterne: 5, text: 'Sehr freundlich und pünktlich.' } })).status, 204);
  assert.equal((await aufruf('POST', `/api/koordination/helferprofile/${helfer.profil.id}/sperre`, { token: dora, daten: { grund: 'Mehrere Beschwerden über Verspätungen.' } })).status, 204);
  assert.equal((await aufruf('DELETE', `/api/koordination/helferprofile/${helfer.profil.id}/sperre`, { token: dora })).status, 204);
  assert.equal((await aufruf('GET', '/api/konten/ich/daten', { token: suchende.token })).status, 200);
  assert.equal((await aufruf('DELETE', '/api/konten/ich', { token: suchende.token, daten: { passwort: suchende.passwort } })).status, 204);

  // Alle Einträge zur Anfrage, zum Profil und zum Konto: vorhanden, aber ohne Namen, Kontaktdaten und Eingaben
  const kennungen = new Set([id, helfer.profil.id, suchende.konto.id]);
  const aktionen = ['Vorschlag.Angefragt', 'Vorschlag.Angenommen', 'Anfrage.Erledigt', 'Anfrage.Beanstandet', 'Anfrage.BeanstandungGeklaert',
    'Anfrage.Bewertet', 'Profil.Gesperrt', 'Profil.Entsperrt', 'Konto.Auskunft', 'Konto.Geloescht'];
  for (const aktion of aktionen) {
    const eintraege = (await aufruf('GET', `/api/protokoll?aktion=${aktion}&anzahl=500`, { token: dora })).inhalt
      .filter((e) => kennungen.has(e.objektId));
    assert.ok(eintraege.length > 0, `Eintrag ${aktion} vorhanden`);
    ohneAngaben(eintraege, eingaben, aktion);
  }
});
