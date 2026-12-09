// Schnittstellentests: Echtzeit über zwei Instanzen der Schnittstelle. Die Handlungen gehen an die erste Instanz
// (API_URL), die Verbindungen hängen an der zweiten (ZWEITE_API_URL); PostgreSQL verteilt Hinweise und Chat zwischen
// den Instanzen. Ohne ZWEITE_API_URL wird der Test übersprungen. Die Anfragen liegen in 3132 Riggisberg, Kategorie
// Reinigung nach Schäden, die dort kein anderer Test verwendet; das Profil zieht am Ende weg und ist dann wieder in
// Prüfung.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { setTimeout as warten } from 'node:timers/promises';
import { aufruf, neuesKonto, testkonto, helferprofil, verbunden, BASIS, OHNE_TESTPASSWORT } from './hilfen.mjs';

const ZWEITE = process.env.ZWEITE_API_URL;
const OHNE_ZWEITE = ZWEITE ? false : 'ZWEITE_API_URL ist nicht gesetzt';

const ort = { plz: '3132', ort: 'Riggisberg' };
const preise = { anfahrtChf: 30, stundenansatzChf: 80 };

const instanz = async (basis) => (await (await fetch(`${basis}/api/info`)).json()).instanz;

test('Hinweise und Chat erreichen Verbindungen an der anderen Instanz genau einmal',
  { skip: OHNE_TESTPASSWORT || OHNE_ZWEITE }, async (t) => {
    // Zwei verschiedene Instanzen, sonst prüft der Test nichts.
    const [erste, zweite] = [await instanz(BASIS), await instanz(ZWEITE)];
    assert.ok(erste && zweite && erste !== zweite, `zwei Instanzen: ${erste}, ${zweite}`);

    const helfer = await helferprofil({
      ...ort, radiusKm: 3, skills: ['reinigung'], preise, koordination: await testkonto('dora.probe@beispiel.invalid'),
    });
    t.after(async () => {
      const profil = (await aufruf('GET', '/api/helferprofil', { token: helfer.token })).inhalt;
      await aufruf('PUT', '/api/helferprofil', {
        token: helfer.token,
        daten: { typ: 0, plz: '3011', ort: 'Bern', radiusKm: 10, skillIds: profil.skills.map((s) => s.id), ...preise },
      });
    });
    const suchende = await neuesKonto();
    const anHelfer = await verbunden(t, helfer.token, ZWEITE);
    const anSuchende = await verbunden(t, suchende.token, ZWEITE);

    // Anfrage über die erste Instanz: Der Hinweis erreicht die helfende Person an der zweiten.
    const kategorieId = (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === 'reinigung').id;
    const erfasst = await aufruf('POST', '/api/anfragen', { token: suchende.token, daten: { kategorieId, prioritaet: 1, ...ort } });
    assert.equal(erfasst.status, 201);
    const id = erfasst.inhalt.id;
    const vorschlaege = (await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token: suchende.token })).inhalt;
    const vorschlag = vorschlaege.find((v) => v.helferprofilId === helfer.profil.id);
    assert.ok(vorschlag, 'helfende Person unter den Vorschlägen');
    assert.equal((await aufruf('POST', `/api/anfragen/${id}/vorschlaege/${vorschlag.id}/anfragen`, { token: suchende.token })).status, 200);
    assert.ok(await anHelfer.erwarte((h) => h.art === 'neue-anfrage' && h.anfrageId === id), 'neue Anfrage');

    // Zusage über die erste Instanz: Der Hinweis erreicht die anfragende Person an der zweiten.
    assert.equal((await aufruf('POST', `/api/vorschlaege/${vorschlag.id}/annehmen`, { token: helfer.token })).status, 200);
    assert.ok(await anSuchende.erwarte((h) => h.art === 'zugesagt' && h.anfrageId === id), 'Zusage');

    // Chat über die erste Instanz: Beide Seiten erhalten die Nachricht mit Text an der zweiten Instanz.
    const text = 'Ich bin in einer Stunde da.';
    assert.equal((await aufruf('POST', `/api/anfragen/${id}/nachrichten`, { token: helfer.token, daten: { text } })).status, 201);
    const beiSuchende = await anSuchende.erwarteNachricht((n) => n.anfrageId === id);
    const beiHelfer = await anHelfer.erwarteNachricht((n) => n.anfrageId === id);
    assert.equal(beiSuchende.text, text);
    assert.equal(beiSuchende.eigene, false);
    assert.equal(beiHelfer.eigene, true);

    // Genau einmal, nicht je Instanz einmal.
    await warten(500);
    assert.deepEqual(anHelfer.hinweise.filter((h) => h.anfrageId === id).map((h) => h.art), ['neue-anfrage']);
    assert.deepEqual(anSuchende.hinweise.filter((h) => h.anfrageId === id).map((h) => h.art), ['zugesagt']);
    assert.equal(anSuchende.nachrichten.filter((n) => n.anfrageId === id).length, 1);
    assert.equal(anHelfer.nachrichten.filter((n) => n.anfrageId === id).length, 1);
  });
