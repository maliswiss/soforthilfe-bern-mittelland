// Schnittstellentests: Aufbewahrungsfristen mit automatischer Bereinigung. Die Fristen sind öffentlich; die
// abgeschlossene Anfrage, der abgelehnte Nachweis und der alte Protokolleintrag der Testdaten sind abgelaufen und
// werden bereinigt, Kategorie, Ort und Beträge bleiben. Das Protokoll nennt nur Anzahlen.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { aufruf, testkonto, OHNE_TESTPASSWORT } from './hilfen.mjs';

const TAG = 24 * 60 * 60 * 1000;
const betrieb = () => testkonto('hans.betrieb@beispiel.invalid');

test('Fristen sind öffentlich und entsprechen dem Standard', async () => {
  const fristen = await aufruf('GET', '/api/aufbewahrung/fristen');
  assert.equal(fristen.status, 200);
  assert.deepEqual(fristen.inhalt, {
    adresseTage: 7, inhaltTage: 90, nachweisTage: 90, protokollTage: 365, abrechnungJahre: 10, pruefintervallMinuten: 60,
  });
});

test('Testdaten: Text, Chat, abgelehnter Nachweis und altes Protokoll werden bereinigt', { skip: OHNE_TESTPASSWORT }, async () => {
  const ergebnis = await aufruf('POST', '/api/aufbewahrung/bereinigung', { token: await betrieb() });
  assert.equal(ergebnis.status, 200);
  for (const feld of ['adressen', 'inhalte', 'nachrichten', 'vorschlaege', 'nachweise', 'protokolleintraege', 'anfragen', 'gesamt']) {
    assert.ok(Number.isInteger(ergebnis.inhalt[feld]), feld);
  }

  const anna = await testkonto('anna.beispiel@beispiel.invalid');
  const alt = (await aufruf('GET', '/api/anfragen/meine', { token: anna })).inhalt
    .find((a) => a.plz === '3110' && a.status === 5);
  assert.ok(alt, 'abgeschlossene Anfrage der Testdaten');
  assert.equal(alt.freitext, null);
  assert.equal(alt.zeitfenster, null);
  assert.equal(alt.adresse, null);
  assert.equal(alt.ort, 'Münsingen', 'Ort und Kategorie bleiben');
  assert.ok(alt.kategorieId);

  const clara = await testkonto('clara.fiktiv@beispiel.invalid');
  assert.deepEqual((await aufruf('GET', `/api/anfragen/${alt.id}/nachrichten`, { token: clara })).inhalt, [], 'Chat gelöscht');
  const nachweise = (await aufruf('GET', '/api/verifizierungen/meine', { token: clara })).inhalt;
  assert.ok(nachweise.every((n) => n.status !== 3), 'abgelehnter Nachweis gelöscht');
  assert.ok(nachweise.some((n) => n.nachweiswert === 'Kirchgemeinde Münsingen, Frau Beispiel'), 'offener Nachweis bleibt');

  const protokoll = (await aufruf('GET', '/api/protokoll?anzahl=500', { token: await betrieb() })).inhalt;
  assert.ok(protokoll.every((e) => Date.now() - Date.parse(e.zeitpunkt) < 365 * TAG), 'nichts älter als ein Jahr');
  const bereinigt = protokoll.filter((e) => e.aktion === 'Bereinigung.Ausgefuehrt');
  assert.ok(bereinigt.length > 0);
  assert.ok(bereinigt.every((e) => /^(Adressen|Inhalte|Nachrichten|Vorschläge|Nachweise|Protokolleinträge|Anfragen): \d+(, (Adressen|Inhalte|Nachrichten|Vorschläge|Nachweise|Protokolleinträge|Anfragen): \d+)*$/.test(e.detail)));
});

test('Ein zweiter Durchgang findet nichts Neues', { skip: OHNE_TESTPASSWORT }, async () => {
  const token = await betrieb();
  await aufruf('POST', '/api/aufbewahrung/bereinigung', { token });
  const zweiter = await aufruf('POST', '/api/aufbewahrung/bereinigung', { token });
  assert.equal(zweiter.inhalt.inhalte, 0);
  assert.equal(zweiter.inhalt.nachweise, 0);
  assert.equal(zweiter.inhalt.protokolleintraege, 0);
});
