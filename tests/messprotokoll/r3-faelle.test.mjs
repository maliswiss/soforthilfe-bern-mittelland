// Prüft die Fälle der Messung Release 3 (r3-faelle.json), bevor gemessen wird: Teil A mit der erwarteten Reihenfolge,
// berechnet aus den Gewichten in appsettings.json, der Formel der Punktzahl und den Punkten der Postleitzahlen;
// Teil B mit Texten, die in der Messung der Verständniskette das Sprachmodell erreicht haben.
// Läuft ohne Schnittstelle: node --test "tests/messprotokoll/*.test.mjs"

import { test } from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { SUCHRADIUS_KM } from './auswertung.mjs';

const wurzel = path.resolve(import.meta.dirname, '../..');
const lesen = (...teile) => fs.readFileSync(path.join(wurzel, ...teile), 'utf8');
const { teilA, teilB } = JSON.parse(lesen('tests/messprotokoll/r3-faelle.json'));

// Kategorien und Bezahlpflicht aus den Stammdaten
const stammdaten = lesen('backend/src/Soforthilfe.Datenzugriff/Modell/Stammdaten.cs');
const kategorien = new Map(
  [...stammdaten.matchAll(/Id = Kategorie\w+, Kennung = "([a-z-]+)",[^\n]*Kostenpflichtig = (true|false)/g)]
    .map((m) => [m[1], m[2] === 'true'])
);

// Punkte der Postleitzahlen wie im Ortschaftenverzeichnis: gleicher Ortsname, sonst grösster Adressenanteil
const datenordner = path.join(wurzel, 'backend/src/Soforthilfe.Datenzugriff/Daten');
const csvDatei = fs.readdirSync(datenordner).find((d) => d.startsWith('amtliches_ortschaftenverzeichnis') && d.endsWith('.csv'));
const zeilen = fs.readFileSync(path.join(datenordner, csvDatei), 'utf8').replace(/^\uFEFF/, '').split(/\r?\n/).filter(Boolean);
const kopf = zeilen[0].split(';').map((s) => s.trim());
const spalte = (w, name) => w[kopf.indexOf(name)].trim();
const ortschaften = zeilen.slice(1).map((z) => {
  const w = z.split(';');
  return { plz: spalte(w, 'PLZ4'), name: spalte(w, 'Ortschaftsname'), anteil: parseFloat(spalte(w, 'Adressenanteil')), lat: +spalte(w, 'N'), lon: +spalte(w, 'E') };
});
function punkt(plz, ort) {
  const alle = ortschaften.filter((o) => o.plz === plz);
  const gleich = alle.filter((o) => o.name.toLowerCase() === ort.toLowerCase());
  return (gleich.length ? gleich : alle).sort((a, b) => b.anteil - a.anteil)[0];
}
function meter(a, b) {
  const r = Math.PI / 180;
  const h = Math.sin((b.lat - a.lat) * r / 2) ** 2 + Math.cos(a.lat * r) * Math.cos(b.lat * r) * Math.sin((b.lon - a.lon) * r / 2) ** 2;
  return 6371008.8 * 2 * Math.asin(Math.sqrt(h));
}

// Gewichte und Formel wie in appsettings.json und Punktzahl.cs
const gewichte = JSON.parse(lesen('backend/src/Soforthilfe.Api/appsettings.json')).Matching.Gewichte;
const punktzahlCs = lesen('backend/src/Soforthilfe.Dienste/Matching/Punktzahl.cs');
const konstante = (name) => Number(punktzahlCs.match(new RegExp(`const \\w+ ${name} = ([\\d.]+);`))[1]);
const OHNE_BEWERTUNGEN = konstante('OhneBewertungen');
const VOLLE_ERFAHRUNG = konstante('VolleErfahrungAbEinsaetzen');

function punktzahl({ distanz, radiusKm, sterne, einsaetze }) {
  const schnitt = sterne.length ? sterne.reduce((a, b) => a + b, 0) / sterne.length : null;
  return gewichte.Distanz * Math.min(Math.max(1 - distanz / (radiusKm * 1000), 0), 1)
    + gewichte.Faehigkeit
    + gewichte.Bewertung * (schnitt === null ? OHNE_BEWERTUNGEN : schnitt / 5)
    + gewichte.Verfuegbarkeit
    + gewichte.Erfahrung * Math.min(einsaetze / VOLLE_ERFAHRUNG, 1);
}

// Verlauf der Schritte: Einsätze und Sterne je helfende Person, danach Reihenfolge der drei Vorschläge in Gruppen
// gleicher Punktzahl
function erwarteteReihenfolgen() {
  const stand = Object.fromEntries(teilA.helfende.map((h) => [h.kennung, { einsaetze: 0, sterne: [] }]));
  return teilA.schritte.map((s) => {
    for (const v of s.vorher) {
      stand[v.helfende].einsaetze += v.einsaetze ?? 0;
      stand[v.helfende].sterne.push(...(v.sterne ?? []), ...(v.nachtraeglichSterne ?? []));
    }
    const ziel = punkt(s.plz, s.ort);
    const radiusKm = SUCHRADIUS_KM[s.prioritaet];
    const liste = teilA.helfende
      .map((h) => ({ h, distanz: meter(ziel, punkt(h.plz, h.ort)) }))
      .filter((x) => x.distanz <= radiusKm * 1000 && x.distanz <= x.h.radiusKm * 1000)
      .map((x) => ({ kennung: x.h.kennung, punkte: punktzahl({ distanz: x.distanz, radiusKm, ...stand[x.h.kennung] }) }))
      .sort((a, b) => b.punkte - a.punkte)
      .slice(0, 3);
    const gruppen = [];
    for (const x of liste) {
      const letzte = gruppen.at(-1);
      if (letzte && Math.abs(letzte.punkte - x.punkte) < 1e-9) {
        letzte.kennungen.push(x.kennung);
      } else {
        gruppen.push({ punkte: x.punkte, kennungen: [x.kennung] });
      }
    }
    return { nr: s.nr, gruppen };
  });
}

test('Teil A: vier Helfende mit Postleitzahl, Fähigkeit und Preisen; sechs Schritte', () => {
  assert.ok(kategorien.get(teilA.kategorie), 'kostenpflichtige Kategorie, damit der Auftragswert zählt');
  assert.ok(teilA.preise.anfahrtChf > 0 && teilA.preise.stundenansatzChf > 0 && teilA.auftragswertChf > 0);
  assert.deepEqual(teilA.helfende.map((h) => h.kennung), ['A', 'B', 'C', 'D']);
  for (const h of teilA.helfende) {
    assert.ok(punkt(h.plz, h.ort), `${h.kennung}: Postleitzahl ${h.plz}`);
  }
  assert.deepEqual(teilA.schritte.map((s) => s.nr), ['S1', 'S2', 'S3', 'S4', 'S5', 'S6']);
  for (const s of teilA.schritte) {
    assert.ok(s.titel && punkt(s.plz, s.ort) && s.prioritaet in SUCHRADIUS_KM, s.nr);
    for (const v of s.vorher) {
      const sterne = [...(v.sterne ?? []), ...(v.nachtraeglichSterne ?? [])];
      assert.ok(sterne.every((x) => Number.isInteger(x) && x >= 1 && x <= 5), s.nr);
      assert.ok(!v.sterne || v.sterne.length === v.einsaetze, `${s.nr}: je Einsatz höchstens eine Bewertung`);
    }
  }
});

test('Teil A: die erwartete Reihenfolge folgt aus Gewichten, Formel und Distanz', () => {
  for (const { nr, gruppen } of erwarteteReihenfolgen()) {
    const schritt = teilA.schritte.find((s) => s.nr === nr);
    assert.deepEqual(gruppen.map((g) => [...g.kennungen].sort()), schritt.erwartet.map((g) => [...g].sort()), nr);
    // Abstand zwischen den Gruppen deutlich grösser als die Abweichung der Distanz zwischen PostGIS und dieser Rechnung
    for (let i = 1; i < gruppen.length; i++) {
      assert.ok(gruppen[i - 1].punkte - gruppen[i].punkte >= 0.005, `${nr}: Abstand ${gruppen[i - 1].punkte - gruppen[i].punkte}`);
    }
  }
});

test('Teil B: Texte aus der Messung der Verständniskette, die das Sprachmodell erreicht haben', () => {
  const quelle = lesen(teilB.quelle).replace(/^\uFEFF/, '').split(/\r?\n/).filter(Boolean)
    .map((z) => z.split(';').map((w) => w.replace(/^"|"$/g, '')));
  const k = quelle[0];
  const saetze = quelle.slice(1).map((w) => ({ fall: w[k.indexOf('Fall')], weg: w[k.indexOf('Weg')], text: w[k.indexOf('Text')] }));

  assert.ok(punkt(teilB.plz, teilB.ort));
  assert.equal(new Set(teilB.faelle.map((f) => f.nr)).size, teilB.faelle.length);
  for (const f of teilB.faelle) {
    const satz = saetze.find((s) => s.fall === f.nr);
    assert.ok(satz, f.nr);
    assert.equal(satz.text, f.freitext, f.nr);
    assert.ok(['Sprachmodell', 'keine Stufe'].includes(satz.weg), `${f.nr}: ${satz.weg}`);
    assert.ok(kategorien.has(f.wahlOhneKategorie), `${f.nr}: ${f.wahlOhneKategorie}`);
  }
  // Alle Sätze dieser Messung, die das Sprachmodell entschieden hat, sind dabei
  const entschieden = saetze.filter((s) => s.weg === 'Sprachmodell').map((s) => s.fall);
  assert.ok(entschieden.every((nr) => teilB.faelle.some((f) => f.nr === nr)));
});

test('Teil B: die Texte stehen weder in den Trainingsdaten noch im Kalibrierungssatz', () => {
  const quellen = lesen('backend/src/Soforthilfe.Dienste/Verstaendnis/Trainingsdaten.cs')
    + lesen('backend/tests/Soforthilfe.Tests/TfIdfKlassifikatorTests.cs');
  for (const f of teilB.faelle) {
    assert.ok(!quellen.includes(f.freitext), f.nr);
  }
});
