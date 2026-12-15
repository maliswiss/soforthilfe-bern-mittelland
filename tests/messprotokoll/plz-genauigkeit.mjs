// Messung: Wie genau ist der Punkt der Postleitzahl an Gemeindegrenzen?
//
// Die Plattform rechnet Entfernungen nie mit einer Adresse, sondern mit dem Punkt der Postleitzahl aus dem amtlichen
// Ortschaftenverzeichnis (OrtDienst.PunktZuPlzAsync): Berührt eine Ortschaft mehrere Gemeinden, gilt der Punkt des
// Teils mit dem grössten Anteil der Adressen. Wer im kleineren Teil wohnt, wird um den Abstand zwischen den beiden
// Punkten verschoben. Das Skript misst diesen Abstand für alle Ortschaften der Regionen.
//
// Aufruf im Wurzelverzeichnis des Repositorys, ohne laufende Plattform:
//   node tests/messprotokoll/plz-genauigkeit.mjs [Ausgabedatei.csv]
// Ergebnis: Zusammenfassung in der Konsole, auf Wunsch jede Gemeinde-Teilfläche als CSV.

import { readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const wurzel = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const lesen = (pfad) => readFileSync(join(wurzel, pfad), 'utf8');

// Gemeinden der Regionen (BFS-Nummern) aus dem Code: Pilotregion aus den Stammdaten, zweite Region aus den Testdaten
function gemeinden(datei, name) {
  const block = lesen(datei).match(new RegExp(`${name} =\\s*\\[([^\\]]+)\\]`));
  return new Set(block[1].split(',').map((z) => Number(z.trim())).filter(Boolean));
}
const REGIONEN = {
  'Bern/Mittelland': gemeinden('backend/src/Soforthilfe.Datenzugriff/Modell/Stammdaten.cs', 'GemeindenBernMittelland'),
  'Biel/Seeland': gemeinden('backend/src/Soforthilfe.Datenzugriff/Testdaten/TestdatenLader.cs', 'GemeindenBielSeeland'),
};

// Ortschaftenverzeichnis: eine Zeile je Ortschaft (Postleitzahl und Zusatzziffer) und berührte Gemeinde
const ordner = 'backend/src/Soforthilfe.Datenzugriff/Daten';
const datei = readdirSync(join(wurzel, ordner)).filter((d) => /^amtliches_ortschaftenverzeichnis_wgs84.*\.csv$/.test(d)).sort().at(-1);
const [kopf, ...zeilen] = lesen(`${ordner}/${datei}`).replace(/^﻿/, '').trim().split(/\r?\n/).map((z) => z.split(';'));
const spalte = (name) => kopf.indexOf(name);
const eintraege = zeilen.map((z) => ({
  ort: z[spalte('Ortschaftsname')],
  plz: z[spalte('PLZ4')],
  zusatz: z[spalte('Zusatzziffer')],
  gemeinde: z[spalte('Gemeindename')],
  bfs: Number(z[spalte('BFS-Nr')]),
  anteil: Number(z[spalte('Adressenanteil')].replace('%', '').trim()),
  laenge: Number(z[spalte('E')]),
  breite: Number(z[spalte('N')]),
}));

/** Abstand zweier Punkte in Kilometern (Grosskreis, Erdradius 6371 km). */
function abstandKm(a, b) {
  const bogen = (grad) => (grad * Math.PI) / 180;
  const db = bogen(b.breite - a.breite);
  const dl = bogen(b.laenge - a.laenge);
  const h = Math.sin(db / 2) ** 2 + Math.cos(bogen(a.breite)) * Math.cos(bogen(b.breite)) * Math.sin(dl / 2) ** 2;
  return 2 * 6371 * Math.asin(Math.sqrt(h));
}

const median = (werte) => {
  const s = [...werte].sort((a, b) => a - b);
  return s.length === 0 ? 0 : s.length % 2 ? s[(s.length - 1) / 2] : (s[s.length / 2 - 1] + s[s.length / 2]) / 2;
};
const runden = (wert, stellen = 1) => Number(wert.toFixed(stellen));

const ausgabe = [];
console.log(`Ortschaftenverzeichnis: ${datei}`);
for (const [region, bfs] of Object.entries(REGIONEN)) {
  // Ortschaften, die mindestens eine Gemeinde der Region berühren, mit allen ihren Teilen
  const ortschaften = new Map();
  for (const e of eintraege) {
    const schluessel = `${e.plz}-${e.zusatz}`;
    if (!ortschaften.has(schluessel)) ortschaften.set(schluessel, []);
    ortschaften.get(schluessel).push(e);
  }
  const inRegion = [...ortschaften.values()].filter((teile) => teile.some((t) => bfs.has(t.bfs)));
  const geteilt = inRegion.filter((teile) => teile.length > 1);

  const kleinereTeile = [];
  for (const teile of geteilt) {
    const haupt = [...teile].sort((a, b) => b.anteil - a.anteil)[0];
    for (const teil of teile.filter((t) => t !== haupt)) {
      const abstand = abstandKm(haupt, teil);
      kleinereTeile.push({ ...teil, haupt, abstand });
      ausgabe.push([region, teil.plz, teil.ort, haupt.gemeinde, haupt.anteil, teil.gemeinde, teil.anteil, runden(abstand, 2)]);
    }
  }

  const abstaende = kleinereTeile.map((t) => t.abstand);
  const ueber = (km) => kleinereTeile.filter((t) => t.abstand > km).length;
  const groesster = [...kleinereTeile].sort((a, b) => b.abstand - a.abstand)[0];
  console.log('');
  console.log(`Region ${region}: ${bfs.size} Gemeinden, ${inRegion.length} Ortschaften`);
  console.log(`  Ortschaften in einer Gemeinde: ${inRegion.length - geteilt.length}`);
  console.log(`  Ortschaften in mehreren Gemeinden: ${geteilt.length}, mit ${kleinereTeile.length} kleineren Teilen`);
  if (kleinereTeile.length > 0) {
    console.log(`  Anteil der Adressen im kleineren Teil: Median ${runden(median(kleinereTeile.map((t) => t.anteil)))} %, höchstens ${runden(Math.max(...kleinereTeile.map((t) => t.anteil)))} %`);
    console.log(`  Abstand zum verwendeten Punkt: Median ${runden(median(abstaende))} km, höchstens ${runden(Math.max(...abstaende))} km`);
    console.log(`  Teile mit mehr als 1 km: ${ueber(1)}, mehr als 2 km: ${ueber(2)}, mehr als 5 km: ${ueber(5)}`);
    // Ab 3 % der Adressen zeigt die Plattform den Hinweis «mehrere Gemeinden» (OrtDienst.MindestanteilProzent)
    const gewichtig = kleinereTeile.filter((t) => t.anteil >= 3);
    console.log(`  Teile mit mindestens 3 % der Adressen: ${gewichtig.length}, Median ${runden(median(gewichtig.map((t) => t.abstand)))} km, davon mehr als 2 km: ${gewichtig.filter((t) => t.abstand > 2).length}`);
    console.log(`  Grösster Abstand: ${groesster.plz} ${groesster.ort}, Teil ${groesster.gemeinde} (${groesster.anteil} %) zu ${groesster.haupt.gemeinde} (${groesster.haupt.anteil} %): ${runden(groesster.abstand)} km`);
  }
}

const ziel = process.argv[2];
if (ziel) {
  const zeilenCsv = [['Region', 'PLZ', 'Ort', 'Hauptgemeinde', 'AnteilHauptProzent', 'Gemeinde', 'AnteilProzent', 'AbstandKm'], ...ausgabe];
  writeFileSync(ziel, `﻿${zeilenCsv.map((z) => z.join(';')).join('\n')}\n`);
  console.log('');
  console.log(`CSV: ${ziel}`);
}
