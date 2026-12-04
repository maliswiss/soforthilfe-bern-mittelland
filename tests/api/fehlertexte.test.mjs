// Prüft ohne laufende Schnittstelle, dass jede Fehlermeldung der Schnittstelle in den Sprachdateien steht: Die
// Oberfläche zeigt sie über ihren «code» in der gewählten Sprache. Der deutsche Text muss dem der Schnittstelle
// entsprechen; ausgenommen sind Meldungen, deren Text die Schnittstelle selbst zusammensetzt.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';

const wurzel = new URL('../../', import.meta.url).pathname;
const controller = join(wurzel, 'backend/src/Soforthilfe.Api/Controllers');
const de = JSON.parse(readFileSync(join(wurzel, 'frontend/src/sprachen/de.json'), 'utf8')).fehler;
const fr = JSON.parse(readFileSync(join(wurzel, 'frontend/src/sprachen/fr.json'), 'utf8')).fehler;

// Kennung wie in FehlerAntwort.Code: Kleinbuchstaben, Umlaute umschrieben, sonst Bindestriche
const code = (titel) => titel.toLowerCase().replaceAll('ä', 'ae').replaceAll('ö', 'oe').replaceAll('ü', 'ue').replaceAll('ß', 'ss')
  .replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');

// Diese Meldungen setzt die Schnittstelle aus Prüfergebnissen zusammen; die Oberfläche zeigt sie unverändert.
const ohneUebersetzung = new Set(['sprachdatei-ungueltig', 'notfall-stopp']);

function meldungen() {
  const gefunden = new Map();
  for (const datei of readdirSync(controller)) {
    const text = readFileSync(join(controller, datei), 'utf8');
    for (const treffer of text.matchAll(/(?:Fehler\(StatusCodes\.Status\d+\w*,|Ungueltig\()\s*"([^"]+)",\s*(\$?)"((?:[^"\\]|\\.)*)"/g)) {
      const [ganz, titel, dollar, meldung] = treffer;
      // In der Sprachverwaltung nennt «Ungueltig(text, feld)» keinen Titel; diese Meldungen heissen «Sprachdatei ungültig».
      if (datei === 'SprachenController.cs' && ganz.startsWith('Ungueltig(')) continue;
      gefunden.set(code(titel), { titel, meldung: dollar ? null : meldung, datei });
    }
  }
  return gefunden;
}

test('Jede Fehlermeldung der Schnittstelle hat einen deutschen und einen französischen Text', () => {
  const alle = meldungen();
  assert.ok(alle.size > 50, `gefunden: ${alle.size}`);
  for (const [kennung, { titel, datei }] of alle) {
    if (ohneUebersetzung.has(kennung)) continue;
    assert.ok(de[kennung], `de.json fehler.${kennung} fehlt (${titel}, ${datei})`);
    assert.ok(fr[kennung], `fr.json fehler.${kennung} fehlt (${titel}, ${datei})`);
  }
});

test('Der deutsche Text entspricht dem der Schnittstelle', () => {
  for (const [kennung, { meldung, datei }] of meldungen()) {
    if (meldung === null || ohneUebersetzung.has(kennung)) continue;
    assert.equal(de[kennung], meldung, `${kennung} in ${datei}`);
  }
});

test('Gleiche Kennung heisst gleicher Text', () => {
  const texte = new Map();
  for (const datei of readdirSync(controller)) {
    const text = readFileSync(join(controller, datei), 'utf8');
    for (const [, titel, dollar, meldung] of text.matchAll(/Fehler\(StatusCodes\.Status\d+\w*,\s*"([^"]+)",\s*(\$?)"((?:[^"\\]|\\.)*)"/g)) {
      if (dollar || datei === 'SprachenController.cs') continue;
      const kennung = code(titel);
      assert.ok(!texte.has(kennung) || texte.get(kennung) === meldung, `${kennung}: «${texte.get(kennung)}» und «${meldung}»`);
      texte.set(kennung, meldung);
    }
  }
});

test('Französische Texte: typografische Apostrophe und geschützte Leerzeichen vor Satzzeichen', () => {
  const pruefen = (objekt, pfad = '') => {
    for (const [schluessel, wert] of Object.entries(objekt)) {
      const ort = `${pfad}${schluessel}`;
      if (typeof wert === 'object') {
        pruefen(wert, `${ort}.`);
        continue;
      }
      assert.doesNotMatch(wert, /[A-Za-zÀ-ÿ]'[A-Za-zÀ-ÿ]/, `${ort}: gerader Apostroph`);
      assert.doesNotMatch(wert, /\S [:;?!](\s|$)/, `${ort}: normales Leerzeichen vor einem Satzzeichen`);
      assert.doesNotMatch(wert, /«[^ ]|[^ ]»/, `${ort}: Guillemets ohne geschütztes Leerzeichen`);
    }
  };
  pruefen(JSON.parse(readFileSync(join(wurzel, 'frontend/src/sprachen/fr.json'), 'utf8')));
});
