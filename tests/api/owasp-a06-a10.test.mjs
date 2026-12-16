// Sicherheitsprüfung nach den OWASP Top 10 (Ausgabe 2025), Kategorien A06 bis A10.
// Geprüft werden die laufende Schnittstelle (API_URL) und die Einstellungen im Repository. Die Zuordnung aller
// Prüfungen zu den Kategorien steht in docs/sicherheit.md.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import {
  aufruf, BASIS, echtzeitAnmelden, neueAdresse, neuesKonto, OHNE_TESTPASSWORT, testkonto, tokenInhalt,
} from './hilfen.mjs';

const wurzel = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const lesen = (pfad) => readFileSync(join(wurzel, pfad), 'utf8');
const kategorieId = async (code) => (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === code).id;

// ---------------------------------------------------------------------------------------------------------------------
// A06 Unsicheres Design

test('A06: Vom Gerät mitgesendete Felder wie Status, Betrag oder Konto übernimmt die Schnittstelle nicht', async () => {
  const konto = await neuesKonto();
  const anderes = await neuesKonto();
  const erfasst = await aufruf('POST', '/api/anfragen', {
    token: konto.token,
    daten: {
      kategorieId: await kategorieId('kleine-reparatur'), prioritaet: 1, plz: '3011', ort: 'Bern',
      id: '00000000-0000-0000-0000-000000000009', status: 5, auftragswert: 1, erledigtAm: '2026-01-01T00:00:00Z',
      kontoId: anderes.konto.id, vermittlungsgebuehr: 0,
    },
  });
  assert.equal(erfasst.status, 201);
  assert.notEqual(erfasst.inhalt.id, '00000000-0000-0000-0000-000000000009');
  assert.ok([1, 2].includes(erfasst.inhalt.status), `Status ${erfasst.inhalt.status}`);
  assert.equal(erfasst.inhalt.auftragswert, null);
  assert.equal(erfasst.inhalt.erledigtAm, null);
  // Die Anfrage gehört dem eigenen Konto, nicht dem mitgesendeten
  assert.ok((await aufruf('GET', '/api/anfragen/meine', { token: konto.token })).inhalt.some((a) => a.id === erfasst.inhalt.id));
  assert.deepEqual((await aufruf('GET', '/api/anfragen/meine', { token: anderes.token })).inhalt, []);
});

test('A06: Anfragen nur mit gültiger Dringlichkeit und nur in der Region des Kontos', async () => {
  const konto = await neuesKonto();
  const id = await kategorieId('kleine-reparatur');
  for (const prioritaet of [99, -1]) {
    const antwort = await aufruf('POST', '/api/anfragen', { token: konto.token, daten: { kategorieId: id, prioritaet, plz: '3011', ort: 'Bern' } });
    assert.equal(antwort.status, 400, `Dringlichkeit ${prioritaet}`);
    assert.equal(antwort.inhalt.code, 'dringlichkeit-ungueltig');
  }
  // Biel/Bienne gehört zur Region Biel/Seeland, das Konto zu Bern/Mittelland
  const fremd = await aufruf('POST', '/api/anfragen', { token: konto.token, daten: { kategorieId: id, prioritaet: 1, plz: '2502', ort: 'Biel/Bienne' } });
  assert.equal(fremd.status, 400);
  assert.deepEqual((await aufruf('GET', '/api/anfragen/meine', { token: konto.token })).inhalt, []);
});

test('A06: Ein Notfall wird auch ohne Oberfläche gestoppt und nicht gespeichert', async () => {
  const konto = await neuesKonto();
  const antwort = await aufruf('POST', '/api/anfragen', {
    token: konto.token,
    daten: { kategorieId: await kategorieId('begleitung'), freitext: 'Mein Vater hat starke Brustschmerzen', prioritaet: 1, plz: '3011', ort: 'Bern' },
  });
  assert.equal(antwort.status, 451);
  assert.match(antwort.inhalt.fehler, /144/);
  assert.deepEqual((await aufruf('GET', '/api/anfragen/meine', { token: konto.token })).inhalt, []);
});

// ---------------------------------------------------------------------------------------------------------------------
// A07 Fehler bei der Authentifizierung

test('A07: Das Cookie der Echtzeit ist kurzlebig und für Skripte und fremde Seiten unzugänglich', async () => {
  const { token } = await neuesKonto();
  const { status, setzen } = await echtzeitAnmelden(token);
  assert.equal(status, 204);
  const teile = setzen.split(';').map((t) => t.trim().toLowerCase());
  assert.ok(teile.includes('httponly'), 'HttpOnly');
  assert.ok(teile.includes('secure'), 'Secure');
  assert.ok(teile.includes('samesite=strict'), 'SameSite=Strict');
  assert.ok(teile.includes('path=/api/echtzeit'), 'nur für die Echtzeit');
  const dauer = Number(teile.find((t) => t.startsWith('max-age='))?.split('=')[1]);
  assert.ok(dauer > 0 && dauer <= 60, `max-age ${dauer}`);
});

test('A07: Nach dem Löschen des Kontos gilt das noch nicht abgelaufene Token nicht mehr', async () => {
  const konto = await neuesKonto();
  assert.equal((await aufruf('GET', '/api/auth/ich', { token: konto.token })).status, 200);
  assert.equal((await aufruf('DELETE', '/api/konten/ich', { token: konto.token, daten: { passwort: konto.passwort } })).status, 204);
  assert.ok(tokenInhalt(konto.token).exp > Date.now() / 1000, 'Token wäre noch gültig');
  assert.equal((await aufruf('GET', '/api/auth/ich', { token: konto.token })).status, 401);
  assert.equal((await aufruf('POST', '/api/auth/anmeldung', { daten: { eMail: konto.adresse, passwort: konto.passwort } })).status, 401);
});

test('A07: Das Token gilt nur im Kopf Authorization, nicht in der Adresse', async () => {
  const { token } = await neuesKonto();
  const antwort = await fetch(`${BASIS}/api/auth/ich?access_token=${encodeURIComponent(token)}`);
  assert.equal(antwort.status, 401);
});

// ---------------------------------------------------------------------------------------------------------------------
// A08 Fehler bei der Integrität von Software und Daten

test('A08: Veränderte, unsignierte und fremd signierte Tokens werden abgewiesen', async () => {
  const { token } = await neuesKonto();
  const [kopf, inhalt, signatur] = token.split('.');
  const teil = (wert) => Buffer.from(JSON.stringify(wert)).toString('base64url');
  const erhoeht = teil({ ...tokenInhalt(token), role: 'Plattformbetrieb', region: null });

  const faelle = {
    'Rolle verändert, alte Signatur': `${kopf}.${erhoeht}.${signatur}`,
    'Verfahren «none» ohne Signatur': `${teil({ alg: 'none', typ: 'JWT' })}.${erhoeht}.`,
    'Signatur entfernt': `${kopf}.${inhalt}.`,
    'Signatur eines anderen Tokens': `${kopf}.${erhoeht}.${(await neuesKonto()).token.split('.')[2]}`,
  };
  for (const [fall, falsch] of Object.entries(faelle)) {
    assert.equal((await aufruf('GET', '/api/mandanten/verwaltung', { token: falsch })).status, 401, fall);
    assert.equal((await aufruf('GET', '/api/auth/ich', { token: falsch })).status, 401, fall);
  }
  // Gegenprobe: das echte Token gilt
  assert.equal((await aufruf('GET', '/api/auth/ich', { token })).status, 200);
});

test('A08: Sicherungen werden bei jedem Lauf mit einer Wiederherstellungsprobe geprüft', () => {
  const skript = lesen('deploy/sicherung/sicherung.sh');
  assert.match(skript, /pg_restore --exit-on-error --no-owner --dbname="\$PROBE"/);
  assert.match(skript, /if \[ "\$original" != "\$probe" \]; then/);
  // Eine beschädigte Sicherung ersetzt die Datenbank nie: zuerst die Probe, dann die Wiederherstellung
  const wiederherstellen = skript.slice(skript.indexOf('wiederherstellen() {'));
  assert.ok(wiederherstellen.indexOf('"$PROBE" "$datei"') < wiederherstellen.indexOf('dropdb --force "$PGDATABASE"'));
});

// ---------------------------------------------------------------------------------------------------------------------
// A09 Fehler bei Protokollierung und Alarmierung

test('A09: Gesperrte Anmeldung, Rollenwechsel und Löschung stehen im Protokoll, ohne Adressen', { skip: OHNE_TESTPASSWORT }, async () => {
  const hans = await testkonto('hans.betrieb@beispiel.invalid');
  const neueste = async () => (await aufruf('GET', '/api/protokoll?anzahl=1', { token: hans })).inhalt[0]?.id ?? 0;
  const seit = await neueste();

  // Fünf Fehlversuche mit einer unbekannten Adresse
  const adresse = neueAdresse('gesperrt');
  for (let i = 0; i < 5; i++) {
    await aufruf('POST', '/api/auth/anmeldung', { daten: { eMail: adresse, passwort: 'falsches-passwort' } });
  }
  // Rollenwechsel durch den Plattformbetrieb
  const konto = await neuesKonto();
  assert.equal((await aufruf('PUT', `/api/konten/${konto.konto.id}/rolle`, { token: hans, daten: { rolle: 'Helfende' } })).status, 204);
  // Löschung eines Kontos
  const geloescht = await neuesKonto();
  assert.equal((await aufruf('DELETE', '/api/konten/ich', { token: geloescht.token, daten: { passwort: geloescht.passwort } })).status, 204);

  const eintraege = (await aufruf('GET', '/api/protokoll?anzahl=500', { token: hans })).inhalt.filter((e) => e.id > seit);
  const aktionen = eintraege.map((e) => e.aktion);
  for (const aktion of ['Anmeldung.Begrenzt', 'Konto.RolleGeaendert', 'Konto.Geloescht']) {
    assert.ok(aktionen.includes(aktion), aktion);
  }
  const text = JSON.stringify(eintraege);
  for (const verboten of [adresse, konto.adresse, geloescht.adresse, '@beispiel.invalid']) {
    assert.ok(!text.includes(verboten), `Protokoll enthält ${verboten}`);
  }
});

test('A09: Alarme für Ausfall, Fehlerrate und Überwachung, mit Weiterleitung an den Betrieb', () => {
  const regeln = lesen('deploy/prometheus/regeln.yml');
  const alarme = [...regeln.matchAll(/- alert: (\w+)/g)].map((m) => m[1]);
  assert.deepEqual(alarme, ['SchnittstelleNichtErreichbar', 'InstanzAusgefallen', 'HoheFehlerrate', 'UeberwachungsZielNichtErreichbar']);
  const alertmanager = lesen('deploy/alertmanager/alertmanager.yml');
  assert.match(alertmanager, /telegram_configs:/);
  assert.match(alertmanager, /send_resolved: true/);
  // Die Regeln sind mit eigenen Testfällen abgedeckt (promtool test rules in der CI)
  assert.ok(lesen('deploy/prometheus/regeln.test.yml').length > 0);
  assert.match(lesen('.github/workflows/ci.yml'), /promtool prometheus test rules \/etc\/prometheus\/regeln\.test\.yml/);
});

// ---------------------------------------------------------------------------------------------------------------------
// A10 Fehlerhafter Umgang mit Ausnahmesituationen

/** Rohaufruf mit beliebigem Inhalt; liefert Status, Inhaltstyp und Text. */
async function senden(pfad, inhalt, typ = 'application/json') {
  const antwort = await fetch(`${BASIS}${pfad}`, { method: 'POST', headers: { 'Content-Type': typ, Accept: 'application/json' }, body: inhalt });
  return { status: antwort.status, typ: antwort.headers.get('content-type') ?? '', text: await antwort.text() };
}

test('A10: Ungültige, leere, verschachtelte und zu grosse Eingaben ergeben eine klare Antwort, nie einen Serverfehler', async () => {
  const faelle = [
    ['/api/auth/anmeldung', '{"eMail": ', 400],
    ['/api/auth/anmeldung', '{"eMail":"a@beispiel.invalid","passwort":123}', 400],
    ['/api/anfragen/verstehen', 'null', 400],
    ['/api/anfragen/verstehen', '[1,2,3]', 400],
    ['/api/anfragen/verstehen', `{"freitext":${'['.repeat(500)}${']'.repeat(500)}}`, 400],
    ['/api/anfragen/verstehen', JSON.stringify({ freitext: 'x'.repeat(5000) }), 400],
    ['/api/anfragen/verstehen', JSON.stringify({ freitext: 'a'.repeat(50_000_000) }), 413],
    ['/api/auth/anmeldung', 'eMail=a', 415, 'application/x-www-form-urlencoded'],
  ];
  for (const [pfad, inhalt, erwartet, typ] of faelle) {
    const antwort = await senden(pfad, inhalt, typ);
    assert.equal(antwort.status, erwartet, `${pfad} ${inhalt.slice(0, 40)}`);
    assert.match(antwort.typ, /application\/problem\+json/);
    const fehler = JSON.parse(antwort.text);
    assert.ok(fehler.fehler && fehler.code, 'Text und Kennung für die Oberfläche');
  }
});

test('A10: Fehler beim Lesen der Eingaben nennen keine internen Typen und keine englischen Prüftexte', async () => {
  const faelle = [
    ['/api/auth/anmeldung', '{"eMail": '],
    ['/api/auth/anmeldung', '{"eMail":"a@beispiel.invalid","passwort":123}'],
    ['/api/auth/registrierung', '{"eMail":"a@beispiel.invalid","passwort":"kurz","anzeigename":"A","kontoart":0}'],
    ['/api/anfragen/verstehen', '[1,2,3]'],
  ];
  for (const [pfad, inhalt] of faelle) {
    const antwort = await senden(pfad, inhalt);
    assert.equal(antwort.status, 400, `${pfad} ${inhalt}`);
    assert.doesNotMatch(antwort.text, /Soforthilfe\.|System\.|The JSON|The field|could not be converted/, `${pfad} ${inhalt}`);
    const fehler = JSON.parse(antwort.text);
    assert.equal(fehler.fehler, 'Bitte prüfen Sie die Eingaben.');
    assert.deepEqual(fehler.errors ?? {}, {}, 'keine Prüftexte der Bibliothek');
  }
});

test('A10: Steuerzeichen wie das Nullzeichen ergeben 400, nie einen Serverfehler', async () => {
  const { token } = await neuesKonto();
  const faelle = [
    ['/api/auth/anmeldung', { eMail: 'a\u0000@beispiel.invalid', passwort: 'x', mandant: 'bern-mittelland' }, 'eMail'],
    ['/api/anfragen/verstehen', { freitext: 'Wasser\u0000hahn tropft' }, 'freitext'],
    ['/api/anfragen', { freitext: 'Einkauf\u0000', plz: '3011', ort: 'Bern' }, 'freitext'],
    ['/api/anfragen', { freitext: 'Einkauf', plz: '3011', ort: 'Bern', adresse: 'Weg\u00001' }, 'adresse'],
  ];
  for (const [pfad, daten, feld] of faelle) {
    const { status, inhalt } = await aufruf('POST', pfad, { token, daten });
    assert.equal(status, 400, `${pfad} ${feld}`);
    assert.equal(inhalt.feld, feld);
    assert.equal(inhalt.code, 'eingaben-pruefen');
  }
  // Tabulator und Zeilenumbruch bleiben erlaubt
  assert.equal((await aufruf('POST', '/api/anfragen/verstehen', { daten: { freitext: 'Der Wasserhahn\ttropft.\nBitte kommen.' } })).status, 200);
});

test('A10: Unbekannte Kennungen und Pfade ergeben 404, falsche Methoden 405', async () => {
  for (const pfad of ['/api/anfragen/keine-kennung', '/api/gibt-es-nicht', '/api/anfragen/00000000-0000-0000-0000-000000000001/gibt-es-nicht']) {
    const { status, inhalt } = await aufruf('GET', pfad);
    assert.ok(status === 404 || status === 401, `${pfad}: ${status}`);
    assert.ok(inhalt.code, pfad);
  }
  const methode = await aufruf('DELETE', '/api/kategorien');
  assert.equal(methode.status, 405);
  assert.equal(methode.inhalt.code, 'status-405');
});

test('A10: Die zentrale Fehlerbehandlung fängt jeden unerwarteten Fehler ab', () => {
  const programm = lesen('backend/src/Soforthilfe.Api/Program.cs');
  assert.match(programm, /AddExceptionHandler<ZentraleFehlerbehandlung>\(\)/);
  assert.match(programm, /app\.UseExceptionHandler\(\);/);
  // Die Antwort auf einen unerwarteten Fehler nennt nur eine Kennung zur Nachverfolgung, keine Details
  const behandlung = lesen('backend/src/Soforthilfe.Api/Fehlerbehandlung/ZentraleFehlerbehandlung.cs');
  assert.doesNotMatch(behandlung, /ausnahme\.(Message|StackTrace|ToString\(\))/);
});
