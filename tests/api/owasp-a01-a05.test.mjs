// Sicherheitsprüfung nach den OWASP Top 10 (Ausgabe 2025), Kategorien A01 bis A05.
// Geprüft werden die laufende Schnittstelle (API_URL) und die Einstellungen im Repository. Die Zuordnung aller
// Prüfungen zu den Kategorien steht in docs/sicherheit.md.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createHmac } from 'node:crypto';
import { readdirSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import {
  aufruf, BASIS, BERN, HELFENDE, neueAdresse, neuesKonto, neuesPasswort, OHNE_TESTPASSWORT, testkonto, tokenInhalt,
} from './hilfen.mjs';

const wurzel = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const lesen = (pfad) => readFileSync(join(wurzel, pfad), 'utf8');
const NULL_ID = '00000000-0000-0000-0000-000000000001';

// ---------------------------------------------------------------------------------------------------------------------
// Endpunkte aus dem Code: Methode, Pfad und Berechtigung jeder Aktion in den Controllern.

function konstanten(text) {
  const werte = {};
  for (const [, name, ausdruck] of text.matchAll(/const string (\w+) = ([^;]+);/g)) {
    werte[name] = ausdruck;
  }
  return werte;
}

const ROLLEN_DATEI = konstanten(lesen('backend/src/Soforthilfe.Dienste/Konten/Rollen.cs'));

/** Löst einen Ausdruck wie «Rollen.Koordination + "," + Rollen.Plattformbetrieb» in Rollennamen auf. */
function rollenAufloesen(ausdruck, lokal) {
  return ausdruck.split('+').map((teil) => teil.trim()).flatMap((teil) => {
    if (teil.startsWith('"')) {
      return teil.replace(/"/g, '').split(',').filter(Boolean);
    }
    const name = teil.replace(/^Rollen\./, '');
    const quelle = teil.startsWith('Rollen.') ? ROLLEN_DATEI[name] : (lokal[name] ?? ROLLEN_DATEI[name]);
    assert.ok(quelle, `Rolle oder Rollengruppe «${teil}» nicht gefunden`);
    return rollenAufloesen(quelle, lokal);
  });
}

/** Zugriff aus einem Attribut: «oeffentlich», «angemeldet» oder die Liste der erlaubten Rollen. */
function zugriff(attribut, lokal) {
  if (!attribut || attribut.startsWith('[AllowAnonymous')) {
    return 'oeffentlich';
  }
  const rollen = attribut.match(/Roles = (.+)\)\]$/);
  return rollen ? rollenAufloesen(rollen[1], lokal) : 'angemeldet';
}

function endpunkte() {
  const ordner = join(wurzel, 'backend/src/Soforthilfe.Api/Controllers');
  const liste = [];
  for (const datei of readdirSync(ordner).filter((d) => d.endsWith('.cs'))) {
    const text = readFileSync(join(ordner, datei), 'utf8');
    const lokal = konstanten(text);
    let route = '';
    let klasse = null;
    let attribute = [];
    let inKlasse = false;
    for (const zeile of text.split('\n').map((z) => z.trim())) {
      if (zeile.startsWith('[')) {
        attribute.push(zeile);
      } else if (zeile.startsWith('public') && /\bclass\b/.test(zeile)) {
        route = attribute.map((a) => a.match(/^\[Route\("([^"]*)"\)\]/)?.[1]).find(Boolean) ?? '';
        klasse = attribute.find((a) => /^\[(Authorize|AllowAnonymous)/.test(a)) ?? null;
        attribute = [];
        inKlasse = true;
      } else if (inKlasse && zeile.startsWith('public') && zeile.includes('(')) {
        const http = attribute.map((a) => a.match(/^\[Http(Get|Post|Put|Delete|Patch)(?:\("([^"]*)"\))?\]/)).find(Boolean);
        if (http) {
          const teil = http[2] ?? '';
          const pfad = teil.startsWith('api/') ? `/${teil}` : `/${[route, teil].filter(Boolean).join('/')}`;
          const eigenes = attribute.find((a) => /^\[(Authorize|AllowAnonymous)/.test(a));
          liste.push({ methode: http[1].toUpperCase(), pfad, zugriff: zugriff(eigenes ?? klasse, lokal) });
        }
        attribute = [];
      }
    }
  }
  return liste;
}

/** Setzt für Platzhalter im Pfad gültige, aber nicht vorhandene Werte ein. */
const aufrufbar = (pfad) => pfad
  .replace(/\{\w+:guid\}/g, NULL_ID)
  .replace('{code}', 'it')
  .replace('{schluessel}', 'thun-oberland');

const ENDPUNKTE = endpunkte();

// Bewusst ohne Anmeldung erreichbar: Registrierung, Anmeldung, Verständnis und Vorschau ohne Personendaten sowie
// Stammdaten für die Oberfläche. Ein neuer öffentlicher Endpunkt muss hier ausdrücklich ergänzt werden.
const OEFFENTLICH = [
  'GET /api/aufbewahrung/fristen',
  'GET /api/info',
  'GET /api/kategorien',
  'GET /api/mandanten',
  'GET /api/orte',
  'GET /api/skills',
  'GET /api/sprachen',
  'GET /api/sprachen/{code}/texte',
  'POST /api/anfragen/verstehen',
  'POST /api/anfragen/vorschau',
  'POST /api/auth/anmeldung',
  'POST /api/auth/registrierung',
  'POST /api/orte/umgebung',
  'POST /api/preise/richtpreis',
];

// ---------------------------------------------------------------------------------------------------------------------
// A01 Fehlerhafte Zugriffskontrolle

test('A01: Jeder Endpunkt ist ausdrücklich öffentlich oder verlangt eine Anmeldung', () => {
  assert.ok(ENDPUNKTE.length >= 60, `nur ${ENDPUNKTE.length} Endpunkte gefunden`);
  const oeffentlich = ENDPUNKTE.filter((e) => e.zugriff === 'oeffentlich').map((e) => `${e.methode} ${e.pfad}`).sort();
  assert.deepEqual(oeffentlich, [...OEFFENTLICH].sort());
});

test('A01: Ohne Token antwortet jeder geschützte Endpunkt mit 401', async () => {
  const geschuetzt = ENDPUNKTE.filter((e) => e.zugriff !== 'oeffentlich');
  const abweichend = [];
  for (const { methode, pfad } of geschuetzt) {
    const { status } = await aufruf(methode, aufrufbar(pfad), { daten: methode === 'GET' || methode === 'DELETE' ? undefined : {} });
    if (status !== 401) abweichend.push(`${methode} ${pfad}: ${status}`);
  }
  // Echtzeit: Cookie nur mit gültigem Token
  const echtzeit = await aufruf('POST', '/api/echtzeit-anmeldung');
  if (echtzeit.status !== 401) abweichend.push(`POST /api/echtzeit-anmeldung: ${echtzeit.status}`);
  assert.deepEqual(abweichend, []);
});

test('A01: Mit einer Rolle ohne Berechtigung antwortet jeder Endpunkt mit 403', { skip: OHNE_TESTPASSWORT }, async () => {
  const tokens = {
    Hilfesuchende: await testkonto('anna.beispiel@beispiel.invalid'),
    Helfende: await testkonto('bruno.muster@beispiel.invalid'),
    Koordination: await testkonto('dora.probe@beispiel.invalid'),
    Mandantenadministration: await testkonto('greta.muster@beispiel.invalid'),
    Plattformbetrieb: await testkonto('hans.betrieb@beispiel.invalid'),
  };
  const abweichend = [];
  let geprueft = 0;
  for (const { methode, pfad, zugriff: erlaubt } of ENDPUNKTE.filter((e) => Array.isArray(e.zugriff))) {
    for (const [rolle, token] of Object.entries(tokens).filter(([r]) => !erlaubt.includes(r))) {
      const { status } = await aufruf(methode, aufrufbar(pfad), { token, daten: methode === 'GET' || methode === 'DELETE' ? undefined : {} });
      geprueft++;
      if (status !== 403) abweichend.push(`${methode} ${pfad} als ${rolle}: ${status}`);
    }
  }
  assert.ok(geprueft >= 150, `nur ${geprueft} Aufrufe geprüft`);
  assert.deepEqual(abweichend, []);
});

test('A01: Fremde Anfragen bleiben verborgen, für andere Hilfesuchende und unbeteiligte Helfende', async () => {
  const eigentuemer = await neuesKonto();
  const fremd = await neuesKonto();
  const helfer = await neuesKonto(BERN, HELFENDE);
  const kategorie = (await aufruf('GET', '/api/kategorien')).inhalt.find((k) => k.code === 'kleine-reparatur');
  const erfasst = await aufruf('POST', '/api/anfragen', {
    token: eigentuemer.token, daten: { kategorieId: kategorie.id, prioritaet: 1, plz: '3011', ort: 'Bern' },
  });
  assert.equal(erfasst.status, 201);
  const id = erfasst.inhalt.id;
  assert.equal((await aufruf('GET', `/api/anfragen/${id}`, { token: eigentuemer.token })).status, 200);

  const versuche = [
    [fremd, 'GET', `/api/anfragen/${id}`],
    [fremd, 'GET', `/api/anfragen/${id}/verlauf`],
    [fremd, 'GET', `/api/anfragen/${id}/vorschlaege`],
    [fremd, 'GET', `/api/anfragen/${id}/nachrichten`],
    [fremd, 'POST', `/api/anfragen/${id}/nachrichten`, { text: 'Hallo' }],
    [fremd, 'POST', `/api/anfragen/${id}/abbrechen`, {}],
    [fremd, 'POST', `/api/anfragen/${id}/suche-erweitern`, {}],
    [fremd, 'POST', `/api/anfragen/${id}/vorschlaege/alle-anfragen`, {}],
    [fremd, 'POST', `/api/anfragen/${id}/beanstandung`, { grund: 'Vereinbart war weniger.' }],
    [fremd, 'POST', `/api/anfragen/${id}/bewertung`, { sterne: 5 }],
    [helfer, 'GET', `/api/anfragen/${id}/nachrichten`],
    [helfer, 'POST', `/api/einsaetze/${id}/unterwegs`, {}],
    [helfer, 'POST', `/api/einsaetze/${id}/erledigt`, { auftragswert: 100 }],
  ];
  const abweichend = [];
  for (const [konto, methode, pfad, daten] of versuche) {
    const { status } = await aufruf(methode, pfad, { token: konto.token, daten });
    if (status !== 404) abweichend.push(`${methode} ${pfad.replace(id, '{id}')}: ${status}`);
  }
  assert.deepEqual(abweichend, []);

  // Die Anfrage ist unverändert offen
  const danach = (await aufruf('GET', `/api/anfragen/${id}`, { token: eigentuemer.token })).inhalt;
  assert.equal(danach.beanstandetAm, null);
  assert.equal(danach.bewertungSterne, null);
});

test('A01: Eine Rolle im Text der Registrierung wird nicht übernommen', async () => {
  const antwort = await aufruf('POST', '/api/auth/registrierung', {
    daten: {
      eMail: neueAdresse(), passwort: neuesPasswort(), anzeigename: 'Test Person', kontoart: 0, mandant: BERN,
      rolle: 'Plattformbetrieb', role: 'Plattformbetrieb', rollen: ['Plattformbetrieb'],
    },
  });
  assert.equal(antwort.status, 200);
  assert.equal(tokenInhalt(antwort.inhalt.token).role, 'Hilfesuchende');
  assert.deepEqual(antwort.inhalt.benutzer.rollen, ['Hilfesuchende']);
});

test('A01: Kein Eingabemodell nimmt eine Adresse (URL) entgegen, die der Server aufrufen würde', () => {
  const ordner = join(wurzel, 'backend/src/Soforthilfe.Api/Modelle');
  const treffer = readdirSync(ordner)
    .filter((d) => d.endsWith('.cs'))
    .flatMap((d) => [...readFileSync(join(ordner, d), 'utf8').matchAll(/\b(Uri|\w*Url)\b\??\s+\w+/g)].map((m) => `${d}: ${m[0]}`));
  assert.deepEqual(treffer, []);
});

// ---------------------------------------------------------------------------------------------------------------------
// A02 Sicherheitsrelevante Fehlkonfiguration

async function roh(pfad, init = {}) {
  const antwort = await fetch(`${BASIS}${pfad}`, init);
  return { status: antwort.status, koepfe: antwort.headers, text: await antwort.text() };
}

test('A02: Antworten nennen weder Server noch Laufzeit', async () => {
  for (const pfad of ['/api/info', '/api/kategorien', '/api/gibt-es-nicht', '/health/live']) {
    const { koepfe } = await roh(pfad);
    for (const kopf of ['server', 'x-powered-by', 'x-aspnet-version', 'x-aspnetmvc-version']) {
      assert.equal(koepfe.get(kopf), null, `${pfad}: Kopf ${kopf}`);
    }
  }
});

test('A02: Fehler antworten einheitlich ohne Stacktrace und ohne interne Meldungen', async () => {
  const faelle = [
    await roh('/api/gibt-es-nicht', { headers: { Accept: 'application/json' } }),
    await roh('/api/anfragen/keine-kennung', { headers: { Accept: 'application/json' } }),
    await roh('/api/info', { method: 'DELETE' }),
    await roh('/api/auth/anmeldung', { method: 'POST', headers: { 'Content-Type': 'text/plain' }, body: 'hallo' }),
  ];
  for (const { status, koepfe, text } of faelle) {
    assert.ok(status >= 400 && status < 500, `Status ${status}`);
    assert.match(koepfe.get('content-type') ?? '', /application\/problem\+json/);
    const inhalt = JSON.parse(text);
    assert.ok(inhalt.fehler, 'Text für die Oberfläche');
    assert.ok(inhalt.code, 'Kennung für die Übersetzung');
    assert.doesNotMatch(text, /Exception|StackTrace|   at |Npgsql|Microsoft\.|Soforthilfe\./);
  }
});

test('A02: Keine Entwicklungs- und Verwaltungsoberflächen, keine Konfigurationsdateien erreichbar', async () => {
  for (const pfad of ['/swagger', '/swagger/index.html', '/swagger/v1/swagger.json', '/openapi/v1.json', '/.env', '/appsettings.json', '/api/../appsettings.json']) {
    assert.equal((await roh(pfad)).status, 404, pfad);
  }
});

test('A02: Fremde Ursprünge erhalten keine CORS-Freigabe', async () => {
  const fremd = { Origin: 'https://fremde-seite.example' };
  assert.equal((await roh('/api/kategorien', { headers: fremd })).koepfe.get('access-control-allow-origin'), null);
  const vorab = await roh('/api/auth/anmeldung', { method: 'OPTIONS', headers: { ...fremd, 'Access-Control-Request-Method': 'POST' } });
  assert.equal(vorab.koepfe.get('access-control-allow-origin'), null);
});

test('A02: Lastverteiler: nur HTTPS, Sicherheitsköpfe, nur /api und /health an die Schnittstelle', () => {
  const statisch = lesen('deploy/traefik/traefik.yml');
  assert.match(statisch, /web:\s+address: ":80"\s+http:\s+redirections:\s+entryPoint:\s+to: websecure\s+scheme: https/);
  const dynamisch = lesen('deploy/traefik/dynamisch.yml');
  assert.match(dynamisch, /rule: "PathPrefix\(`\/api`\) \|\| PathPrefix\(`\/health`\)"/);
  assert.doesNotMatch(dynamisch, /metrics/);
  for (const einstellung of ['stsSeconds: 31536000', 'contentTypeNosniff: true', 'frameDeny: true', 'referrerPolicy: "strict-origin-when-cross-origin"']) {
    assert.ok(dynamisch.includes(einstellung), einstellung);
  }
  assert.equal(dynamisch.match(/middlewares: \[sicherheitskopf/g)?.length, 2, 'Sicherheitsköpfe für Schnittstelle und Oberfläche');
});

test('A02: Oberfläche: strenge Content-Security-Policy, keine Versionsangabe von nginx', () => {
  const koepfe = lesen('frontend/nginx-sicherheit.conf');
  const csp = koepfe.match(/Content-Security-Policy "([^"]+)"/)[1];
  for (const regel of ["default-src 'self'", "script-src 'self'", "style-src 'self'", "object-src 'none'", "frame-ancestors 'none'", "base-uri 'self'"]) {
    assert.ok(csp.includes(regel), regel);
  }
  assert.doesNotMatch(csp, /unsafe-inline|unsafe-eval|\*/);
  assert.match(koepfe, /X-Content-Type-Options "nosniff"/);
  const nginx = lesen('frontend/nginx.conf');
  assert.match(nginx, /server_tokens off;/);
  // Jeder Block bindet die Sicherheitsköpfe ein, weil nginx add_header nicht vererbt
  assert.equal(nginx.match(/location /g).length, nginx.match(/include \/etc\/nginx\/sicherheit\.conf;/g).length);
});

test('A02: Container ohne Administratorrechte, Verwaltungsports nur auf dem eigenen Rechner', () => {
  assert.match(lesen('backend/Dockerfile'), /^USER \$APP_UID$/m);
  assert.match(lesen('frontend/Dockerfile'), /^FROM nginxinc\/nginx-unprivileged:/m);

  const compose = lesen('docker-compose.yml');
  const ports = [...compose.matchAll(/^\s+- "([^"]+:\d+)"$/gm)].map((m) => m[1]).filter((p) => /:\d+$/.test(p) && !p.startsWith('./'));
  const offen = ports.filter((p) => !p.startsWith('127.0.0.1:'));
  // Nur HTTP und HTTPS des Lastverteilers sind von aussen erreichbar
  assert.deepEqual(offen, ['${HTTP_PORT:-80}:80', '${HTTPS_PORT:-443}:443']);

  // Schnittstelle und Oberfläche haben keine eigenen Ports, sie sind nur über den Lastverteiler erreichbar
  for (const dienst of ['api-1', 'frontend']) {
    const block = compose.split(/\n  (?=[\w-]+:[^\n]*\n)/).find((b) => b.startsWith(`${dienst}:`));
    assert.ok(block, dienst);
    assert.doesNotMatch(block, /^\s+ports:/m, dienst);
  }
});

// ---------------------------------------------------------------------------------------------------------------------
// A03 Fehler in der Software-Lieferkette

test('A03: npm-Pakete mit fester Version und Sperrdatei, installiert genau nach Sperrdatei', () => {
  for (const ordner of ['frontend', 'tests/oberflaeche']) {
    const paket = JSON.parse(lesen(`${ordner}/package.json`));
    const versionen = { ...paket.dependencies, ...paket.devDependencies };
    const offen = Object.entries(versionen).filter(([, v]) => !/^\d+\.\d+\.\d+$/.test(v)).map(([n, v]) => `${n}@${v}`);
    assert.deepEqual(offen, [], `${ordner}/package.json`);
    assert.ok(JSON.parse(lesen(`${ordner}/package-lock.json`)).lockfileVersion >= 3, `${ordner}/package-lock.json`);
  }
  assert.doesNotMatch(lesen('.github/workflows/ci.yml'), /npm install/);
  assert.match(lesen('frontend/Dockerfile'), /^RUN npm ci$/m);
});

test('A03: NuGet-Pakete mit fester Version', () => {
  const projekte = ['backend/src/Soforthilfe.Api/Soforthilfe.Api.csproj', 'backend/src/Soforthilfe.Dienste/Soforthilfe.Dienste.csproj',
    'backend/src/Soforthilfe.Datenzugriff/Soforthilfe.Datenzugriff.csproj', 'backend/tests/Soforthilfe.Tests/Soforthilfe.Tests.csproj'];
  const offen = [];
  for (const projekt of projekte) {
    for (const [, name, version] of lesen(projekt).matchAll(/<PackageReference Include="([^"]+)" Version="([^"]+)"/g)) {
      if (!/^\d+\.\d+\.\d+$/.test(version)) offen.push(`${name}@${version}`);
    }
  }
  assert.deepEqual(offen, []);
});

test('A03: Container-Images mit Versionsangabe, nie «latest»', () => {
  const images = [
    ...[...lesen('docker-compose.yml').matchAll(/image: (\S+)/g)].map((m) => m[1]),
    ...[...lesen('backend/Dockerfile').matchAll(/^FROM (\S+)/gm)].map((m) => m[1]),
    ...[...lesen('frontend/Dockerfile').matchAll(/^FROM (\S+)/gm)].map((m) => m[1]),
  ];
  assert.ok(images.length >= 10);
  const ohneVersion = images.filter((i) => !/:[\w.-]+$/.test(i) || /:latest$/.test(i));
  assert.deepEqual(ohneVersion, []);
});

test('A03: CI nur mit Aktionen von GitHub, Gitleaks mit Prüfsumme, Dependabot für alle Paketquellen', () => {
  const ci = lesen('.github/workflows/ci.yml');
  const fremd = [...ci.matchAll(/uses: (\S+)/g)].map((m) => m[1]).filter((a) => !a.startsWith('actions/'));
  assert.deepEqual(fremd, []);
  assert.match(ci, /sha256sum --check --ignore-missing pruefsummen\.txt/);

  const dependabot = lesen('.github/dependabot.yml');
  for (const quelle of ['nuget', 'npm', 'github-actions', 'docker']) {
    assert.match(dependabot, new RegExp(`package-ecosystem: "${quelle}"`), quelle);
  }
  assert.match(lesen('.githooks/pre-commit'), /gitleaks git --pre-commit --staged/);
});

// ---------------------------------------------------------------------------------------------------------------------
// A04 Kryptografische Fehler

/** Sucht rekursiv nach Feldern, deren Name auf ein Passwort oder einen Hash hinweist. */
function passwortFelder(wert, pfad = '$') {
  if (Array.isArray(wert)) return wert.flatMap((w, i) => passwortFelder(w, `${pfad}[${i}]`));
  if (wert && typeof wert === 'object') {
    return Object.entries(wert).flatMap(([name, w]) => [
      ...(/passwort|password|hash/i.test(name) ? [`${pfad}.${name}`] : []),
      ...passwortFelder(w, `${pfad}.${name}`),
    ]);
  }
  return [];
}

test('A04: Passwörter verlassen die Schnittstelle nie, auch nicht als Hash', { skip: OHNE_TESTPASSWORT }, async () => {
  const konto = await neuesKonto();
  const antworten = {
    registrierung: { token: konto.token, benutzer: konto.konto },
    ich: (await aufruf('GET', '/api/auth/ich', { token: konto.token })).inhalt,
    auskunft: (await aufruf('GET', '/api/konten/ich/daten', { token: konto.token })).inhalt,
    konten: (await aufruf('GET', '/api/konten', { token: await testkonto('hans.betrieb@beispiel.invalid') })).inhalt,
  };
  assert.deepEqual(passwortFelder(antworten), []);
  assert.ok(!JSON.stringify(antworten).includes(konto.passwort), 'Passwort im Klartext');
});

test('A04: Tokens mit HS256 signiert und höchstens 60 Minuten gültig', async () => {
  const { token } = await neuesKonto();
  const kopf = JSON.parse(Buffer.from(token.split('.')[0], 'base64url').toString('utf8'));
  assert.equal(kopf.alg, 'HS256');
  const inhalt = tokenInhalt(token);
  assert.ok(inhalt.exp - inhalt.iat <= 3600, `Laufzeit ${inhalt.exp - inhalt.iat} s`);
  assert.ok(inhalt.exp > Date.now() / 1000);
});

const JWT_KEY = process.env.JWT_KEY;

/** Token mit dem Schlüssel der Schnittstelle signieren, um Ablauf, Herausgeber und Zielgruppe gezielt zu prüfen. */
function signieren(inhalt) {
  const teil = (wert) => Buffer.from(JSON.stringify(wert)).toString('base64url');
  const ungesigniert = `${teil({ alg: 'HS256', typ: 'JWT' })}.${teil(inhalt)}`;
  return `${ungesigniert}.${createHmac('sha256', JWT_KEY).update(ungesigniert).digest('base64url')}`;
}

test('A04: Abgelaufene Tokens, fremder Herausgeber und fremde Zielgruppe werden abgewiesen', { skip: JWT_KEY ? false : 'JWT_KEY ist nicht gesetzt' }, async () => {
  const echt = tokenInhalt((await neuesKonto()).token);
  const jetzt = Math.floor(Date.now() / 1000);
  const ich = (token) => aufruf('GET', '/api/auth/ich', { token });

  // Gegenprobe: mit denselben Angaben selbst signiert gilt das Token
  assert.equal((await ich(signieren({ ...echt, iat: jetzt, nbf: jetzt, exp: jetzt + 300 }))).status, 200);

  assert.equal((await ich(signieren({ ...echt, iat: jetzt - 7200, nbf: jetzt - 7200, exp: jetzt - 3600 }))).status, 401, 'abgelaufen');
  assert.equal((await ich(signieren({ ...echt, iss: 'fremd', exp: jetzt + 300 }))).status, 401, 'Herausgeber');
  assert.equal((await ich(signieren({ ...echt, aud: 'fremd', exp: jetzt + 300 }))).status, 401, 'Zielgruppe');
});

test('A04: Schlüssel und Passwörter nur in der lokalen .env, die Vorlage enthält Platzhalter', () => {
  const ignoriert = lesen('.gitignore').split('\n');
  assert.ok(ignoriert.includes('.env'));
  const vorlage = lesen('.env.example');
  for (const name of ['POSTGRES_PASSWORD', 'TESTDATEN_PASSWORT', 'JWT_KEY']) {
    assert.match(vorlage, new RegExp(`^${name}=<[^>]+>$`, 'm'), name);
  }
  // Ohne Datenbankpasswort startet die Plattform nicht
  assert.match(lesen('docker-compose.yml'), /POSTGRES_PASSWORD: \$\{POSTGRES_PASSWORD:\?/);
  // Ohne ausreichend langen Schlüssel startet die Schnittstelle nicht (HS256 braucht mindestens 256 Bit)
  assert.match(lesen('backend/src/Soforthilfe.Api/Anmeldung/JwtEinstellungen.cs'), /GetByteCount\(schluessel\) < 32/);
});

// ---------------------------------------------------------------------------------------------------------------------
// A05 Injektion

test('A05: SQL in Anmeldung, Filtern und Suchfeldern wirkt nicht', { skip: OHNE_TESTPASSWORT }, async () => {
  const sql = ["' OR '1'='1", 'x\'; DROP TABLE "Konten"; --', '" OR 1=1 --'];
  for (const eingabe of sql) {
    assert.equal((await aufruf('POST', '/api/auth/anmeldung', { daten: { eMail: eingabe, passwort: eingabe } })).status, 401, eingabe);
  }

  const hans = await testkonto('hans.betrieb@beispiel.invalid');
  for (const eingabe of sql) {
    const protokoll = await aufruf('GET', `/api/protokoll?aktion=${encodeURIComponent(eingabe)}`, { token: hans });
    assert.equal(protokoll.status, 200);
    assert.deepEqual(protokoll.inhalt, [], 'kein Eintrag mit dieser Aktion');
    assert.equal((await aufruf('GET', `/api/auswertung?zeitraum=tag&region=${encodeURIComponent(eingabe)}`, { token: hans })).status, 400);
    assert.equal((await aufruf('GET', `/api/orte?plz=${encodeURIComponent(eingabe)}`)).status, 400);
  }

  // Die Daten sind unverändert vorhanden
  assert.equal((await aufruf('GET', '/api/kategorien')).inhalt.length, 10);
  assert.ok((await aufruf('GET', '/api/konten', { token: hans })).inhalt.length >= 8);
});

test('A05: Freitext mit SQL wird als Text gespeichert und unverändert zurückgegeben', async () => {
  const konto = await neuesKonto();
  const freitext = '\'; DROP TABLE "Anfragen"; -- Mein Schlüssel ist abgebrochen, Abstand < 5 m, Kind <3 Jahre';
  const erfasst = await aufruf('POST', '/api/anfragen', { token: konto.token, daten: { freitext, prioritaet: 1, plz: '3011', ort: 'Bern' } });
  assert.equal(erfasst.status, 201);
  const gelesen = (await aufruf('GET', `/api/anfragen/${erfasst.inhalt.id}`, { token: konto.token })).inhalt;
  assert.equal(gelesen.freitext, freitext);
  assert.equal(gelesen.kategorieCode, 'schluesseldienst');
});

test('A05: Freitext, Adresse und Zeitfenster mit HTML-Code ergeben 400 mit dem Feld', async () => {
  const konto = await neuesKonto();
  const grund = { freitext: 'Mein Schlüssel ist abgebrochen', plz: '3011', ort: 'Bern' };
  for (const [feld, code] of [['freitext', '<script>alert(1);</script>'], ['adresse', 'Weg 1 <img src=x onerror=alert(1)>'], ['zeitfenster', 'ab 18 Uhr </b>']]) {
    const { status, inhalt } = await aufruf('POST', '/api/anfragen', { token: konto.token, daten: { ...grund, [feld]: code } });
    assert.equal(status, 400, feld);
    assert.equal(inhalt.feld, feld);
    assert.equal(inhalt.code, 'eingaben-pruefen');
  }
  const verstehen = await aufruf('POST', '/api/anfragen/verstehen', { daten: { freitext: 'Hilfe <!-- Kommentar -->' } });
  assert.equal(verstehen.status, 400);
  assert.equal(verstehen.inhalt.feld, 'freitext');
});

test('A05: Die Oberfläche setzt nie HTML aus Daten ein', () => {
  const treffer = [];
  const durchsuchen = (ordner) => {
    for (const eintrag of readdirSync(join(wurzel, ordner), { withFileTypes: true })) {
      const pfad = `${ordner}/${eintrag.name}`;
      if (eintrag.isDirectory()) durchsuchen(pfad);
      else if (/\.(vue|js)$/.test(eintrag.name) && /v-html|innerHTML|outerHTML|insertAdjacentHTML|document\.write|\beval\(|new Function\(/.test(lesen(pfad))) treffer.push(pfad);
    }
  };
  durchsuchen('frontend/src');
  assert.deepEqual(treffer, []);
});

test('A05: Eigenes SQL nur an geprüften Stellen, mit Parametern oder festen Texten', () => {
  const stellen = [];
  const durchsuchen = (ordner) => {
    for (const eintrag of readdirSync(join(wurzel, ordner), { withFileTypes: true })) {
      const pfad = `${ordner}/${eintrag.name}`;
      if (eintrag.isDirectory() && !['bin', 'obj', 'Migrations'].includes(eintrag.name)) durchsuchen(pfad);
      else if (eintrag.name.endsWith('.cs') && /FromSql|ExecuteSql|SqlQuery|new NpgsqlCommand/.test(lesen(pfad))) stellen.push(pfad.replace('backend/src/', ''));
    }
  };
  durchsuchen('backend/src');
  // Startsperre und Echtzeit: feste Texte mit Parametern; Ortschaften: feste Sperre; Verteilung: Parameter über $"…"
  assert.deepEqual(stellen.sort(), [
    'Soforthilfe.Dienste/Echtzeit/EchtzeitEmpfang.cs',
    'Soforthilfe.Dienste/Echtzeit/EchtzeitVerteilung.cs',
    'Soforthilfe.Dienste/Orte/OrtschaftenErweiterungen.cs',
    'Soforthilfe.Dienste/Startsperre.cs',
  ]);
  // Keine Rohfassung mit zusammengesetztem Text
  assert.doesNotMatch(lesen('backend/src/Soforthilfe.Dienste/Orte/OrtschaftenErweiterungen.cs'), /ExecuteSqlRawAsync\(\$/);
  assert.match(lesen('backend/src/Soforthilfe.Dienste/Echtzeit/EchtzeitVerteilung.cs'), /ExecuteSqlAsync\(\$"SELECT pg_notify\(\{Echtzeitkanal\.Name\}, \{inhalt\}\)"/);
});
