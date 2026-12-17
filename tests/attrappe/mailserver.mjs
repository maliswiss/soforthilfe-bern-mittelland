// Attrappe eines Mailservers für die CI, wie Mailpit auf der Plattform: Sie nimmt E-Mails über SMTP an, sendet nichts
// weiter und zeigt die angenommenen E-Mails über HTTP, damit die Schnittstellentests die E-Mail-Benachrichtigung prüfen.
//
// Start:     node tests/attrappe/mailserver.mjs   (SMTP auf MAILSERVER_SMTP_PORT, Standard 2525; HTTP auf
//            MAILSERVER_HTTP_PORT, Standard 2526; beide nur auf diesem Rechner)
// Anbindung: die Schnittstelle mit SMTP_HOST=localhost und SMTP_PORT=2525 starten
// Prüfung:   GET /nachrichten?an=<adresse> liefert die E-Mails an diese Adresse: an, betreff, text

import http from 'node:http';
import net from 'node:net';

const SMTP_PORT = Number(process.env.MAILSERVER_SMTP_PORT ?? 2525);
const HTTP_PORT = Number(process.env.MAILSERVER_HTTP_PORT ?? 2526);
const MAX_NACHRICHTEN = 10_000;
const nachrichten = [];

/** Inhalt nach Content-Transfer-Encoding (base64 oder quoted-printable) als Text. */
function entschluesseln(kopf, rumpf) {
  const art = /content-transfer-encoding:\s*([\w-]+)/i.exec(kopf)?.[1]?.toLowerCase();
  if (art === 'base64') return Buffer.from(rumpf.replace(/\s+/g, ''), 'base64').toString('utf8');
  if (art === 'quoted-printable') {
    const bytes = rumpf.replace(/=\r?\n/g, '').replace(/=([0-9A-F]{2})/gi, (_, h) => String.fromCharCode(parseInt(h, 16)));
    return Buffer.from(bytes, 'latin1').toString('utf8');
  }
  return rumpf;
}

/** Betreff, auch in der Form =?utf-8?B?…?= oder =?utf-8?Q?…?=. */
function betreffLesen(kopf) {
  const roh = /^subject:\s*(.*(?:\r?\n[ \t].*)*)/im.exec(kopf)?.[1] ?? '';
  return roh.replace(/\r?\n[ \t]/g, ' ').replace(/=\?utf-8\?([BQ])\?([^?]*)\?=\s*/gi, (_, art, inhalt) =>
    art.toUpperCase() === 'B'
      ? Buffer.from(inhalt, 'base64').toString('utf8')
      : Buffer.from(inhalt.replace(/_/g, ' ').replace(/=([0-9A-F]{2})/gi, (__, h) => String.fromCharCode(parseInt(h, 16))), 'latin1').toString('utf8'));
}

const smtp = net.createServer((verbindung) => {
  let puffer = '';
  let empfaenger = [];
  let imInhalt = false;
  const antworten = (zeile) => verbindung.write(`${zeile}\r\n`);
  antworten('220 attrappe ESMTP');
  verbindung.on('data', (teil) => {
    puffer += teil.toString('latin1');
    for (;;) {
      if (imInhalt) {
        const ende = puffer.indexOf('\r\n.\r\n');
        if (ende < 0) return;
        const roh = puffer.slice(0, ende).replace(/^\.\./gm, '.');
        puffer = puffer.slice(ende + 5);
        imInhalt = false;
        const trenner = roh.search(/\r?\n\r?\n/);
        const kopf = roh.slice(0, trenner);
        const rumpf = roh.slice(trenner).replace(/^\r?\n\r?\n/, '');
        for (const an of empfaenger) {
          if (nachrichten.length < MAX_NACHRICHTEN) nachrichten.push({ an, betreff: betreffLesen(kopf), text: entschluesseln(kopf, rumpf) });
        }
        empfaenger = [];
        antworten('250 angenommen');
        continue;
      }
      const ende = puffer.indexOf('\r\n');
      if (ende < 0) return;
      const zeile = puffer.slice(0, ende);
      puffer = puffer.slice(ende + 2);
      const befehl = zeile.slice(0, 4).toUpperCase();
      if (befehl === 'EHLO' || befehl === 'HELO') antworten('250 attrappe');
      else if (befehl === 'MAIL') { empfaenger = []; antworten('250 ok'); }
      else if (befehl === 'RCPT') { empfaenger.push(/<([^>]*)>/.exec(zeile)?.[1] ?? ''); antworten('250 ok'); }
      else if (befehl === 'DATA') { imInhalt = true; antworten('354 Inhalt senden'); }
      else if (befehl === 'QUIT') { antworten('221 tschuess'); verbindung.end(); return; }
      else antworten('250 ok');
    }
  });
  verbindung.on('error', () => {});
});

const anzeige = http.createServer((anfrage, antwort) => {
  const adresse = new URL(anfrage.url, 'http://localhost');
  if (anfrage.method !== 'GET' || adresse.pathname !== '/nachrichten') {
    antwort.writeHead(404).end();
    return;
  }
  const an = adresse.searchParams.get('an');
  antwort.writeHead(200, { 'Content-Type': 'application/json; charset=utf-8' });
  antwort.end(JSON.stringify(an ? nachrichten.filter((n) => n.an === an) : nachrichten));
});

smtp.listen(SMTP_PORT, '127.0.0.1', () => console.log(`Mailserver-Attrappe: SMTP auf ${SMTP_PORT}`));
anzeige.listen(HTTP_PORT, '127.0.0.1', () => console.log(`Mailserver-Attrappe: Nachrichten auf http://localhost:${HTTP_PORT}/nachrichten`));
