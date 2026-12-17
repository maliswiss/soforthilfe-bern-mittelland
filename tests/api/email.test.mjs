import { test } from 'node:test';
import assert from 'node:assert/strict';
import { setTimeout as warten } from 'node:timers/promises';
import { aufruf, neuesKonto, testkonto, helferprofil, wegziehen, OHNE_TESTPASSWORT } from './hilfen.mjs';

// E-Mail-Benachrichtigung (Anforderung A6) gegen die Attrappe des Mailservers (tests/attrappe/mailserver.mjs); die
// Schnittstelle läuft dafür mit SMTP_HOST und SMTP_PORT der Attrappe.
const MAILSERVER = process.env.MAILSERVER_URL;
const OHNE_MAILSERVER = MAILSERVER ? false : 'MAILSERVER_URL ist nicht gesetzt';
// Ort und Fähigkeit, die kein anderer Test verwendet: Die Tests laufen gleichzeitig.
const ort = { plz: '3087', ort: 'Niedermuhlern' };

async function emailsAn(adresse) {
  return (await fetch(`${MAILSERVER}/nachrichten?an=${encodeURIComponent(adresse)}`)).json();
}

async function ersteEmail(adresse, betreff) {
  for (let versuch = 0; versuch < 50; versuch++) {
    const treffer = (await emailsAn(adresse)).filter((n) => n.betreff.includes(betreff));
    if (treffer.length > 0) return treffer;
    await warten(200);
  }
  return [];
}

test('Neue Anfrage und Zusage gehen per E-Mail an die Beteiligten, genau einmal und ohne Personendaten',
  { skip: OHNE_TESTPASSWORT || OHNE_MAILSERVER }, async (t) => {
    const helfer = await helferprofil({
      ...ort, radiusKm: 5, skills: ['it-soforthilfe'], preise: { anfahrtChf: 30, stundenansatzChf: 90 },
      koordination: await testkonto('dora.probe@beispiel.invalid'), typ: 1, betriebsname: 'Mailtest Transporte GmbH',
      telefon: '031 555 12 34',
    });
    t.after(() => wegziehen(helfer.token));
    const suchende = await neuesKonto();
    const fremde = await neuesKonto();
    const kategorieId = (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === 'it-soforthilfe').id;
    const erfasst = await aufruf('POST', '/api/anfragen', {
      token: suchende.token, daten: { kategorieId, prioritaet: 1, ...ort, adresse: 'Mailweg 7' },
    });
    assert.equal(erfasst.status, 201);
    const id = erfasst.inhalt.id;
    const vorschlag = (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token: suchende.token })).inhalt
      .find((v) => v.helferprofilId === helfer.profil.id);
    assert.ok(vorschlag, 'Helfer unter den Vorschlägen');

    // Angefragt: E-Mail an die helfende Person.
    assert.equal((await aufruf('POST', `/api/anfragen/${id}/vorschlaege/${vorschlag.id}/anfragen`, { token: suchende.token })).status, 200);
    const [anfrageEmail] = await ersteEmail(helfer.eMail, 'Eine Anfrage wartet auf Ihre Antwort.');
    assert.ok(anfrageEmail, 'E-Mail zur neuen Anfrage');
    assert.match(anfrageEmail.text, new RegExp(`/anfragen/${id}`));
    assert.match(anfrageEmail.text, /Une demande attend votre réponse\./, 'auch auf Französisch');

    // Zusage: E-Mail an die anfragende Person.
    assert.equal((await aufruf('POST', `/api/vorschlaege/${vorschlag.id}/annehmen`, { token: helfer.token })).status, 200);
    const [zusageEmail] = await ersteEmail(suchende.adresse, 'Ihre Anfrage wurde zugesagt.');
    assert.ok(zusageEmail, 'E-Mail zur Zusage');

    // Keine Namen, Adressen, Orte oder Telefonnummern, nur der Hinweis und der Link.
    for (const email of [anfrageEmail, zusageEmail]) {
      for (const geheim of ['Test Person', 'Mailtest Transporte', 'Mailweg', 'Niedermuhlern', '3087', '555 12 34', suchende.adresse, helfer.eMail]) {
        assert.ok(!email.text.replaceAll(id, '').includes(geheim) && !email.betreff.includes(geheim), `ohne «${geheim}»`);
      }
    }

    // Genau einmal, auch mit zwei Instanzen; Unbeteiligte erhalten nichts.
    await warten(1500);
    assert.equal((await emailsAn(helfer.eMail)).filter((n) => n.text.includes(id)).length, 1);
    assert.equal((await emailsAn(suchende.adresse)).filter((n) => n.text.includes(id)).length, 1);
    assert.deepEqual(await emailsAn(fremde.adresse), []);
  });
