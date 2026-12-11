// Schnittstellentests: Betriebskennzahlen unter /metrics für Prometheus. Gezählt werden Vorgänge mit festen
// Merkmalen; Freitext, E-Mail-Adressen, Orte und Kennungen einzelner Anfragen erscheinen nie.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { aufruf, neuesKonto, BERN } from './hilfen.mjs';

const kennzahlen = async () => {
  const antwort = await aufruf('GET', '/metrics');
  assert.equal(antwort.status, 200);
  return antwort.inhalt;
};

// Wert einer Zeile, zum Beispiel soforthilfe_notfall_stopps_total{quelle="verstehen"}; 0, wenn sie noch fehlt.
const wert = (text, zeile) => {
  const gefunden = text.split('\n').find((z) => z.startsWith(`${zeile} `));
  return gefunden ? Number(gefunden.slice(zeile.length + 1)) : 0;
};

test('Erfasste Anfragen, Einordnungsdauer und Notfall-Stopps erscheinen als Kennzahlen', async () => {
  const vorher = await kennzahlen();
  const { token } = await neuesKonto(BERN);

  const erfasst = await aufruf('POST', '/api/anfragen', {
    token, daten: { freitext: 'Die Heizung ist ausgefallen.', plz: '3011', ort: 'Bern' },
  });
  assert.equal(erfasst.status, 201);
  const prioritaet = ['Niedrig', 'Mittel', 'Hoch'][erfasst.inhalt.prioritaet];
  const stopp = await aufruf('POST', '/api/anfragen/verstehen', { daten: { freitext: 'Er ist bewusstlos.' } });
  assert.equal(stopp.inhalt.notfall, true);

  // Andere Testdateien laufen gleichzeitig; darum mindestens um 1 gestiegen.
  const nachher = await kennzahlen();
  const anfragen = `soforthilfe_anfragen_erfasst_total{weg="Regeln",prioritaet="${prioritaet}"}`;
  assert.ok(wert(nachher, anfragen) >= wert(vorher, anfragen) + 1, anfragen);
  const dauer = 'soforthilfe_einordnung_dauer_sekunden_count{weg="Regeln"}';
  assert.ok(wert(nachher, dauer) >= wert(vorher, dauer) + 1, dauer);
  const notfall = 'soforthilfe_notfall_stopps_total{quelle="verstehen"}';
  assert.ok(wert(nachher, notfall) >= wert(vorher, notfall) + 1, notfall);
  assert.match(nachher, /^soforthilfe_zusagen_total \d+/m);
  assert.match(nachher, /^soforthilfe_eskalationen_total \d+/m);
});

test('Die Kennzahlen enthalten keine Personendaten und keine Eingaben', async () => {
  const { adresse, token } = await neuesKonto(BERN);
  const freitext = 'Bitte Hilfe beim Zügeln von Kisten am Sonnenweg 7';
  const erfasst = await aufruf('POST', '/api/anfragen', { token, daten: { freitext, plz: '3011', ort: 'Bern' } });
  assert.equal(erfasst.status, 201);

  const text = await kennzahlen();
  assert.ok(!text.includes(adresse), 'keine E-Mail-Adresse');
  assert.ok(!text.includes('Sonnenweg'), 'kein Freitext');
  assert.ok(!text.includes(erfasst.inhalt.id), 'keine Kennung einer Anfrage');
  assert.ok(!text.includes('"Bern"'), 'kein Ort');
  // Nur Merkmale mit festen Werten.
  const merkmale = new Set([...text.matchAll(/^soforthilfe_[a-z_]+\{([^}]*)\}/gm)]
    .flatMap((m) => [...m[1].matchAll(/([a-z]+)="/g)].map((t) => t[1])));
  assert.deepEqual([...merkmale].sort(), ['le', 'prioritaet', 'quelle', 'weg']);
});
