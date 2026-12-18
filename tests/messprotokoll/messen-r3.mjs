// Messung Release 3 gegen eine laufende Schnittstelle, mit den Festlegungen aus r3-faelle.json:
// Teil A zeigt, wie Bewertungen und Einsatzerfahrung die Reihenfolge der Vorschläge verändern. Vier fiktive Helfende
// in Schwarzenburg und Mamishaus schliessen echte Einsätze ab und werden bewertet; nach jedem Schritt erfasst eine
// neue Anfrage die Vorschläge mit Punktzahl und Teilpunkten.
// Teil B misst vom Absenden bis zu den Vorschlägen die Zeit für Texte, die das Sprachmodell erreichen.
// Am Ende bricht das Skript seine Anfragen ab und löscht alle Konten, die es angelegt hat.
//
// Aufruf:   node tests/messprotokoll/messen-r3.mjs
// Umgebung: API_URL (Standard http://localhost:5000), TESTDATEN_PASSWORT (Koordination der Testdaten für die
//           Freigabe), OLLAMA_BASE_URL (nur zur Angabe im Protokoll), MESSPROTOKOLL_ORDNER (Standard docs/messprotokolle)

import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { execSync } from 'node:child_process';
import { performance } from 'node:perf_hooks';
import { aufruf, neuesKonto, testkonto, BASIS, BERN, HELFENDE, TESTPASSWORT } from '../api/hilfen.mjs';
import { median, perzentil, mdZelle, csvZelle, stempel, WEGE, DRINGLICHKEIT, SUCHRADIUS_KM, ZIEL_ANTWORTZEIT_MS } from './auswertung.mjs';

const wurzel = path.resolve(import.meta.dirname, '../..');
const { teilA, teilB } = JSON.parse(fs.readFileSync(path.join(import.meta.dirname, 'r3-faelle.json'), 'utf8'));

if (!TESTPASSWORT) {
  console.error('TESTDATEN_PASSWORT ist nicht gesetzt; ohne Koordination lassen sich die Helfenden nicht freigeben.');
  process.exit(2);
}

function pruefen(antwort, erwartet, schritt) {
  if (antwort.status !== erwartet) {
    throw new Error(`${schritt}: Status ${antwort.status} statt ${erwartet}`);
  }
  return antwort.inhalt;
}

function stand() {
  try {
    return execSync('git rev-parse --short HEAD', { cwd: wurzel, stdio: ['ignore', 'pipe', 'ignore'] }).toString().trim();
  } catch {
    return 'unbekannt';
  }
}

async function sprachmodell() {
  const adresse = (process.env.OLLAMA_BASE_URL || 'http://localhost:11434').replace(/\/$/, '');
  try {
    const antwort = await fetch(`${adresse}/api/tags`, { signal: AbortSignal.timeout(2000) });
    const modelle = ((await antwort.json()).models ?? []).map((m) => m.name).join(', ');
    return `erreichbar unter ${adresse} (${modelle || 'kein Modell geladen'})`;
  } catch {
    return `von hier nicht erreichbar unter ${adresse}`;
  }
}

// Alle Konten und Anfragen der Messung, damit am Ende nichts zurückbleibt
const konten = [];
const anfragen = [];

async function konto(kontoart, anzeigename) {
  const k = await neuesKonto(BERN, kontoart, anzeigename ? { anzeigename } : {});
  konten.push(k);
  return k;
}

const kategorien = pruefen(await aufruf('GET', '/api/kategorien'), 200, 'Kategorien');
const kategorieId = (code) => kategorien.find((k) => k.code === code).id;

async function erfassen(suchend, daten) {
  const erfasst = pruefen(await aufruf('POST', '/api/anfragen', { token: suchend.token, daten }), 201, 'Anfrage erfassen');
  anfragen.push({ id: erfasst.id, token: suchend.token });
  return erfasst;
}

const vorschlaegeVon = async (token, id) => pruefen(await aufruf('GET', `/api/anfragen/${id}/vorschlaege`, { token }), 200, 'Vorschläge');

async function aufraeumen() {
  for (const a of anfragen) {
    await aufruf('POST', `/api/anfragen/${a.id}/abbrechen`, { token: a.token });
  }
  let geloescht = 0;
  for (const k of konten) {
    const antwort = await aufruf('DELETE', '/api/konten/ich', { token: k.token, daten: { passwort: k.passwort } });
    geloescht += antwort.status === 204 ? 1 : 0;
  }
  return geloescht;
}

// ---------------------------------------------------------------------------------------------------------------
// Teil A: Bewertungen und Einsatzerfahrung

const koordination = await testkonto('dora.probe@beispiel.invalid');
const skills = pruefen(await aufruf('GET', '/api/skills'), 200, 'Fähigkeiten');
const helfende = {};
const verlauf = [];
const teilAErgebnisse = [];
const teilBErgebnisse = [];
let geloescht = 0;
let gewichte = 'keine Vorschläge';

try {
  console.log(`Messung Release 3 gegen ${BASIS}`);

  // Vorprüfung: In Schwarzenburg darf für diese Kategorie niemand sonst vorgeschlagen werden
  const pruefend = await konto();
  const probe = await erfassen(pruefend, { kategorieId: kategorieId(teilA.kategorie), plz: '3150', ort: 'Schwarzenburg', prioritaet: 1 });
  const fremde = await vorschlaegeVon(pruefend.token, probe.id);
  if (fremde.length) {
    throw new Error(`In Schwarzenburg sind bereits ${fremde.length} Helfende für «${teilA.kategorie}» vorhanden; die Messung braucht einen Ort ohne andere Helfende.`);
  }

  for (const h of teilA.helfende) {
    const k = await konto(HELFENDE, h.name);
    const profil = pruefen(await aufruf('PUT', '/api/helferprofil', {
      token: k.token,
      daten: {
        typ: 0, betriebsname: null, plz: h.plz, ort: h.ort, radiusKm: h.radiusKm,
        skillIds: [skills.find((s) => s.code === teilA.kategorie).id], ...teilA.preise,
      },
    }), 200, `Profil ${h.kennung}`);
    const nachweis = pruefen(await aufruf('POST', '/api/verifizierungen', { token: k.token, daten: { art: 3, nachweiswert: null } }), 200, `Nachweis ${h.kennung}`);
    pruefen(await aufruf('POST', `/api/verifizierungen/${nachweis.id}/entscheid`, {
      token: koordination, daten: { freigeben: true, bemerkung: null },
    }), 200, `Freigabe ${h.kennung}`);
    pruefen(await aufruf('PUT', '/api/helferprofil/verfuegbarkeit', { token: k.token, daten: { jetztVerfuegbar: true } }), 200, `Verfügbarkeit ${h.kennung}`);
    helfende[h.kennung] = { ...h, token: k.token, profilId: profil.id, einsaetze: [] };
  }
  const kennungVon = (profilId) => Object.values(helfende).find((h) => h.profilId === profilId)?.kennung ?? 'andere';
  console.log(`Teil A: ${teilA.helfende.length} Helfende angelegt, verifiziert und verfügbar`);

  // Ein echter Einsatz: Anfrage, Anfragen der helfenden Person, Zusage, Abschluss mit Auftragswert
  const verlaufKonto = await konto();
  async function einsatz(kennung) {
    const h = helfende[kennung];
    const anfrage = await erfassen(verlaufKonto, { kategorieId: kategorieId(teilA.kategorie), plz: '3150', ort: 'Schwarzenburg', prioritaet: 1 });
    const vorschlag = (await vorschlaegeVon(verlaufKonto.token, anfrage.id)).find((v) => v.helferprofilId === h.profilId);
    if (!vorschlag) {
      throw new Error(`Einsatz für ${kennung}: nicht unter den Vorschlägen`);
    }
    pruefen(await aufruf('POST', `/api/anfragen/${anfrage.id}/vorschlaege/${vorschlag.id}/anfragen`, { token: verlaufKonto.token }), 200, `Anfragen ${kennung}`);
    pruefen(await aufruf('POST', `/api/vorschlaege/${vorschlag.id}/annehmen`, { token: h.token }), 200, `Zusage ${kennung}`);
    pruefen(await aufruf('POST', `/api/einsaetze/${anfrage.id}/erledigt`, { token: h.token, daten: { auftragswert: teilA.auftragswertChf } }), 204, `Abschluss ${kennung}`);
    pruefen(await aufruf('PUT', '/api/helferprofil/verfuegbarkeit', { token: h.token, daten: { jetztVerfuegbar: true } }), 200, `Verfügbarkeit ${kennung}`);
    h.einsaetze.push(anfrage.id);
    return anfrage.id;
  }
  const bewerten = async (id, sterne, kennung) =>
    pruefen(await aufruf('POST', `/api/anfragen/${id}/bewertung`, { token: verlaufKonto.token, daten: { sterne } }), 204, `Bewertung ${kennung}`);

  const messend = await konto();
  for (const s of teilA.schritte) {
    for (const v of s.vorher) {
      const neu = [];
      for (let i = 0; i < (v.einsaetze ?? 0); i++) {
        neu.push(await einsatz(v.helfende));
      }
      for (const [i, sterne] of (v.sterne ?? []).entries()) {
        await bewerten(neu[i], sterne, v.helfende);
      }
      for (const [i, sterne] of (v.nachtraeglichSterne ?? []).entries()) {
        await bewerten(helfende[v.helfende].einsaetze[i], sterne, v.helfende);
      }
      verlauf.push({ schritt: s.nr, helfende: v.helfende, einsaetze: v.einsaetze ?? 0, sterne: [...(v.sterne ?? []), ...(v.nachtraeglichSterne ?? [])] });
    }

    const anfrage = await erfassen(messend, { kategorieId: kategorieId(teilA.kategorie), plz: s.plz, ort: s.ort, prioritaet: s.prioritaet });
    const vorschlaege = (await vorschlaegeVon(messend.token, anfrage.id)).sort((a, b) => a.rang - b.rang);
    if (vorschlaege.length) {
      gewichte = vorschlaege[0].kriterien.map((k) => `${k.kriterium} ${k.gewicht}`).join(', ');
    }
    const zeilen = vorschlaege.map((v) => {
      const teil = (name) => v.kriterien.find((k) => k.kriterium === name)?.teilpunkte;
      return {
        rang: v.rang, kennung: kennungVon(v.helferprofilId), punktzahl: v.punktzahl, distanz: v.distanzMeter,
        einsaetze: v.anzahlEinsaetze, bewertungen: v.anzahlBewertungen, schnitt: v.bewertungsschnitt,
        tDistanz: teil('distanz'), tBewertung: teil('bewertung'), tErfahrung: teil('erfahrung'), tVerfuegbarkeit: teil('verfuegbarkeit'),
        begruendung: v.begruendung,
      };
    });

    // Reihenfolge wie erwartet: die Gruppen nacheinander, innerhalb einer Gruppe gleiche Punktzahl in beliebiger Folge
    const ist = zeilen.map((z) => z.kennung);
    let pos = 0;
    let passt = ist.length === s.erwartet.flat().length;
    for (const gruppe of s.erwartet) {
      const teil = ist.slice(pos, pos + gruppe.length);
      passt &&= [...teil].sort().join() === [...gruppe].sort().join();
      pos += gruppe.length;
    }
    teilAErgebnisse.push({ s, zeilen, passt, suchradius: anfrage.suchradiusKm ?? SUCHRADIUS_KM[s.prioritaet] });
    console.log(`  ${s.nr}: ${ist.join(' > ')} ${passt ? 'wie erwartet' : `NICHT wie erwartet (${s.erwartet.map((g) => g.join('=')).join(' > ')})`}`);
  }

  // ---------------------------------------------------------------------------------------------------------------
  // Teil B: Antwortzeit vom Absenden bis zu den Vorschlägen für Texte, die das Sprachmodell erreichen

  const suchend = await konto();
  for (const f of teilB.faelle) {
    const beginn = performance.now();
    let t = performance.now();
    const verstanden = await aufruf('POST', '/api/anfragen/verstehen', { token: suchend.token, daten: { kategorieId: null, freitext: f.freitext } });
    const zeiten = { verstehen: Math.round(performance.now() - t) };
    const v = verstanden.inhalt ?? {};
    let gewaehlt = false;
    let vorschlaege = [];
    let fehler = null;

    if (verstanden.status !== 200 || v.notfall) {
      fehler = verstanden.status !== 200 ? `Verständnis: Status ${verstanden.status}` : 'als Notfall gestoppt';
    } else {
      // Ohne sichere Kategorie wählt die Person; gemessen wird nur die Zeit der Plattform
      gewaehlt = !v.kategorieId;
      const id = v.kategorieId ?? kategorieId(f.wahlOhneKategorie);
      t = performance.now();
      const erfasst = await aufruf('POST', '/api/anfragen', { token: suchend.token, daten: { kategorieId: id, freitext: f.freitext, plz: teilB.plz, ort: teilB.ort } });
      zeiten.erfassen = Math.round(performance.now() - t);
      if (erfasst.status === 201) {
        anfragen.push({ id: erfasst.inhalt.id, token: suchend.token });
        t = performance.now();
        vorschlaege = await vorschlaegeVon(suchend.token, erfasst.inhalt.id);
        zeiten.vorschlaege = Math.round(performance.now() - t);
      } else {
        fehler = `Erfassen: Status ${erfasst.status}`;
      }
    }
    zeiten.gesamt = Math.round(performance.now() - beginn);
    const weg = v.notfall ? 'Notfallprüfung' : (WEGE[v.erfassungsweg] ?? 'keine sichere Kategorie, Person wählt');
    teilBErgebnisse.push({ f, v, weg, gewaehlt, zeiten, vorschlaege: vorschlaege.length, fehler, imZiel: !fehler && zeiten.gesamt <= ZIEL_ANTWORTZEIT_MS });
    console.log(`  ${f.nr.padEnd(4)} ${String(zeiten.gesamt).padStart(6)} ms  ${weg}${v.code ? ` (${v.code})` : ''}${fehler ? `  ${fehler}` : ''}`);
  }
} finally {
  geloescht = await aufraeumen();
  console.log(`Aufgeräumt: ${anfragen.length} Anfragen abgebrochen, ${geloescht} von ${konten.length} Konten gelöscht`);
}

// ---------------------------------------------------------------------------------------------------------------
// Protokoll

const jetzt = new Date();
const info = (await aufruf('GET', '/api/info')).inhalt;
const zahl = (x, stellen = 2) => (x === undefined || x === null ? '–' : Number(x).toFixed(stellen));
const sterneText = (z) => (z.bewertungen ? `${zahl(z.schnitt, 1)} (${z.bewertungen})` : 'keine');
const teilAErfuellt = teilAErgebnisse.length === teilA.schritte.length && teilAErgebnisse.every((e) => e.passt);
const entschieden = teilBErgebnisse.filter((e) => e.weg === WEGE[3]).length;
const offen = teilBErgebnisse.filter((e) => e.gewaehlt).length;
const zeitenB = teilBErgebnisse.filter((e) => !e.fehler).map((e) => e.zeiten.gesamt);
const teilBErfuellt = teilBErgebnisse.length === teilB.faelle.length && teilBErgebnisse.every((e) => e.imZiel);
const wege = {};
for (const e of teilBErgebnisse) {
  wege[e.weg] = (wege[e.weg] ?? 0) + 1;
}
const kennzahl = (liste) => (liste.length ? `Median ${median(liste)} ms, 90 % bis ${perzentil(liste, 90)} ms, höchstens ${Math.max(...liste)} ms` : '–');

const md = [];
md.push('# Messprotokoll Matching (Release 3): Bewertungen, Einsatzerfahrung und Sprachmodell', '');
md.push(`Erstellt am ${jetzt.toLocaleString('de-CH', { timeZone: 'Europe/Zurich' })} mit \`tests/messprotokoll/messen-r3.mjs\`; Fälle und erwartete Reihenfolge aus \`tests/messprotokoll/r3-faelle.json\`, festgelegt vor der Messung.`, '');

md.push('## Ergebnis', '');
md.push('| Messgrösse | Erwartung | Ergebnis | Bewertung |', '|---|---|---|---|');
md.push(`| Reihenfolge der Vorschläge mit Bewertungen und Einsatzerfahrung | wie aus Gewichten und Formel berechnet, ${teilA.schritte.length} Schritte | ${teilAErgebnisse.filter((e) => e.passt).length} von ${teilA.schritte.length} wie erwartet | ${teilAErfuellt ? 'erfüllt' : 'nicht erfüllt'} |`);
md.push(`| Antwortzeit vom Absenden bis zu den Vorschlägen, Texte über das Sprachmodell | höchstens ${ZIEL_ANTWORTZEIT_MS / 1000} s je Fall | ${kennzahl(zeitenB)}; ${teilBErgebnisse.filter((e) => e.imZiel).length} von ${teilB.faelle.length} im Zielbereich | ${teilBErfuellt ? 'erfüllt' : 'nicht erfüllt'} |`);
md.push('');

md.push('## Teil A: Bewertungen und Einsatzerfahrung', '');
md.push(`Vier fiktive Helfende mit derselben Fähigkeit («${mdZelle(kategorien.find((k) => k.code === teilA.kategorie)?.bezeichnung ?? teilA.kategorie)}»), denselben Preisen, verifiziert und jetzt verfügbar: A, B und C in ${teilA.helfende[0].plz} ${teilA.helfende[0].ort}, D in ${teilA.helfende[3].plz} ${teilA.helfende[3].ort}. Die Einsätze sind echte Abläufe über die Schnittstelle: Anfrage, Anfragen der Person, Zusage, Abschluss mit Auftragswert CHF ${teilA.auftragswertChf}, danach die Bewertung durch die anfragende Person. Nach jedem Schritt erfasst ein weiteres Konto eine neue Anfrage und liest die drei Vorschläge.`, '');
md.push('| Schritt | Vorher | Anfrage | Rang 1 | Rang 2 | Rang 3 | Erwartet | Ergebnis |', '|---|---|---|---|---|---|---|---|');
for (const e of teilAErgebnisse) {
  const vorher = verlauf.filter((v) => v.schritt === e.s.nr)
    .map((v) => `${v.helfende}: ${v.einsaetze ? `${v.einsaetze} Einsätze` : ''}${v.einsaetze && v.sterne.length ? ', ' : ''}${v.sterne.length ? `Sterne ${v.sterne.join(', ')}` : ''}`).join('; ') || '–';
  const rang = (i) => (e.zeilen[i] ? `${e.zeilen[i].kennung} (${zahl(e.zeilen[i].punktzahl, 3)})` : '–');
  md.push(`| ${e.s.nr} | ${vorher} | ${e.s.plz} ${mdZelle(e.s.ort)}, ${DRINGLICHKEIT[e.s.prioritaet]}, ${e.suchradius} km | ${rang(0)} | ${rang(1)} | ${rang(2)} | ${e.s.erwartet.map((g) => g.join(' = ')).join(' > ')} | ${e.passt ? 'wie erwartet' : 'abweichend'} |`);
}
md.push('', 'In Klammern die Punktzahl. «=» bedeutet gleiche Punktzahl; dann entscheidet die Distanz und danach die Kennung des Profils.', '');

md.push('### Teilpunkte je Schritt', '');
md.push('| Schritt | Rang | Helfende | Distanz | Einsätze | Sterne (Anzahl) | Teilpunkte Distanz | Teilpunkte Bewertung | Teilpunkte Erfahrung | Punktzahl |', '|---|---|---|---|---|---|---|---|---|---|');
for (const e of teilAErgebnisse) {
  for (const z of e.zeilen) {
    md.push(`| ${e.s.nr} | ${z.rang} | ${z.kennung} | ${z.distanz} m | ${z.einsaetze} | ${sterneText(z)} | ${zahl(z.tDistanz)} | ${zahl(z.tBewertung)} | ${zahl(z.tErfahrung)} | ${zahl(z.punktzahl, 3)} |`);
  }
}
md.push('', 'Fähigkeit und Verfügbarkeit geben allen vier die vollen Teilpunkte und sind darum nicht aufgeführt.', '');

md.push('### Schritte und Begründungen', '');
for (const e of teilAErgebnisse) {
  md.push(`**${e.s.nr}: ${mdZelle(e.s.titel)}**`, '');
  for (const z of e.zeilen) {
    md.push(`${z.rang}. ${z.kennung}: ${mdZelle(z.begruendung)}`);
  }
  md.push('');
}

md.push('## Teil B: Antwortzeit über das Sprachmodell', '');
md.push(`Texte aus der Messung der Verständniskette vom 14.12.2026 (\`${teilB.quelle}\`), die dort das Sprachmodell erreicht haben. Je Text ein vollständiger Ablauf wie in der Oberfläche: Verständnis, Anfrage erfassen in ${teilB.plz} ${teilB.ort} mit Matching, Vorschläge laden. Liefert die Kette keine sichere Kategorie, wählt die Person eine aus den Vorschlägen; gemessen wird nur die Zeit der Plattform, nicht die Zeit der Person.`, '');
md.push(`Weg der Einordnung: ${Object.entries(wege).map(([w, n]) => `${w} ${n}`).join(', ')}.`, '');
md.push('| Schritt | Fälle | Median ms | 90 % bis ms | höchstens ms |', '|---|---|---|---|---|');
for (const [schritt, text] of [['verstehen', 'Verständnis mit Sprachmodell'], ['erfassen', 'Erfassen mit Matching'], ['vorschlaege', 'Vorschläge laden'], ['gesamt', 'Gesamt je Fall']]) {
  const liste = teilBErgebnisse.map((e) => e.zeiten[schritt]).filter((x) => x !== undefined);
  md.push(`| ${text} | ${liste.length} | ${liste.length ? median(liste) : '–'} | ${liste.length ? perzentil(liste, 90) : '–'} | ${liste.length ? Math.max(...liste) : '–'} |`);
}
md.push('');
md.push('| Nr. | Sprache | Text | Weg | Kategorie | Verständnis ms | Erfassen ms | Vorschläge ms | Gesamt ms | Vorschläge | Im Zielbereich |', '|---|---|---|---|---|---|---|---|---|---|---|');
for (const e of teilBErgebnisse) {
  const kategorie = e.v.code ?? (e.gewaehlt ? `${e.f.wahlOhneKategorie} (gewählt)` : '–');
  md.push(`| ${e.f.nr} | ${e.f.sprache} | ${mdZelle(e.f.freitext)} | ${e.weg} | ${kategorie} | ${e.zeiten.verstehen} | ${e.zeiten.erfassen ?? '–'} | ${e.zeiten.vorschlaege ?? '–'} | ${e.zeiten.gesamt} | ${e.vorschlaege} | ${e.imZiel ? '✓' : '✗'} |`);
}
md.push('', `Vom Sprachmodell entschieden: ${entschieden}; ohne sichere Kategorie, Person wählt: ${offen}; von ${teilB.faelle.length} Fällen.`, '');

md.push('## Messumgebung', '');
md.push('| Angabe | Wert |', '|---|---|');
md.push(`| Gerät | ${mdZelle(os.cpus()[0]?.model ?? 'unbekannt')}, ${os.cpus().length} logische Kerne, ${Math.round(os.totalmem() / 1024 ** 3)} GB Arbeitsspeicher |`);
md.push(`| Betriebssystem | ${os.type()} ${os.release()} (${os.arch()}) |`);
md.push(`| Node.js | ${process.version} |`);
md.push(`| Schnittstelle | ${BASIS}, ${mdZelle(info?.name ?? '')} ${mdZelle(info?.version ?? '')} |`);
md.push(`| Stand des Codes | ${stand()} |`);
md.push(`| Sprachmodell | ${mdZelle(await sprachmodell())} |`);
md.push(`| Gewichte des Matchings | ${gewichte} |`);
md.push(`| Daten | nur fiktive Konten auf \`beispiel.invalid\`; nach der Messung: ${anfragen.length} Anfragen abgebrochen, ${geloescht} von ${konten.length} Konten gelöscht |`, '');

// CSV für die Auswertung in einer Tabellenkalkulation
const csv = [['Teil', 'Schritt', 'Rang', 'Helfende', 'DistanzM', 'Einsaetze', 'Bewertungen', 'Schnitt', 'TeilDistanz', 'TeilBewertung', 'TeilErfahrung', 'Punktzahl', 'WieErwartet',
  'Nr', 'Sprache', 'Weg', 'Kategorie', 'ZeitVerstehenMs', 'ZeitErfassenMs', 'ZeitVorschlaegeMs', 'ZeitGesamtMs', 'ImZielbereich']];
for (const e of teilAErgebnisse) {
  for (const z of e.zeilen) {
    csv.push(['A', e.s.nr, z.rang, z.kennung, z.distanz, z.einsaetze, z.bewertungen, z.schnitt, z.tDistanz, z.tBewertung, z.tErfahrung, z.punktzahl, e.passt ? 1 : 0,
      '', '', '', '', '', '', '', '', '']);
  }
}
for (const e of teilBErgebnisse) {
  csv.push(['B', '', '', '', '', '', '', '', '', '', '', '', '',
    e.f.nr, e.f.sprache, e.weg, e.v.code ?? (e.gewaehlt ? e.f.wahlOhneKategorie : ''), e.zeiten.verstehen, e.zeiten.erfassen ?? '', e.zeiten.vorschlaege ?? '', e.zeiten.gesamt, e.imZiel ? 1 : 0]);
}

const ordner = path.resolve(process.env.MESSPROTOKOLL_ORDNER ?? path.join(wurzel, 'docs', 'messprotokolle'));
fs.mkdirSync(ordner, { recursive: true });
const basis = path.join(ordner, `r3-matching-${stempel(jetzt)}`);
fs.writeFileSync(`${basis}.md`, md.join('\n') + '\n', 'utf8');
// Mit BOM, damit Tabellenkalkulationen die Umlaute erkennen; Zeilenenden wie im Repository (LF)
fs.writeFileSync(`${basis}.csv`, '\uFEFF' + csv.map((z) => z.map(csvZelle).join(';')).join('\n') + '\n', 'utf8');

console.log('');
console.log(`Teil A: ${teilAErgebnisse.filter((e) => e.passt).length} von ${teilA.schritte.length} Schritten wie erwartet`);
console.log(`Teil B: ${kennzahl(zeitenB)}, ${teilBErgebnisse.filter((e) => e.imZiel).length} von ${teilB.faelle.length} im Zielbereich; Sprachmodell entschieden ${entschieden}, Person wählt ${offen}`);
console.log(`Protokoll: ${basis}.md`);
console.log(`Tabelle:   ${basis}.csv`);
process.exitCode = teilAErfuellt && teilBErfuellt ? 0 : 1;
