// Oberflächentests: Auswahl, Zusage, Status und Hinweise in Echtzeit. Die anfragende Person fragt einen
// vorgeschlagenen Betrieb an; die helfende Person sieht die Anfrage ohne Neuladen, sagt zu und meldet sich als
// unterwegs, und die anfragende Person erhält Zusage, Kontaktdaten und neuen Stand ebenfalls ohne Neuladen.
// Vorbereitet wird über die Schnittstelle; die Anfrage liegt in 3088 Rüeggisberg, Kategorie Kleine Reparatur, die
// sonst kein Oberflächentest verwendet.

import { test, expect } from '@playwright/test';
import {
  anmelden, konsoleBeobachten, erwarteKeineFehler, kontoUeberSchnittstelle, betriebUeberSchnittstelle, wegziehen, mitToken,
  OHNE_TESTPASSWORT, TESTKENNWORT as passwort
} from './hilfen.mjs';

const ort = { plz: '3088', ort: 'Rüeggisberg' };
const preise = { anfahrtChf: 35, stundenansatzChf: 80 };

// Verifizierter Betrieb mit der Fähigkeit «Kleine Reparatur» in Rüeggisberg
const betrieb = (request, betriebsname) => betriebUeberSchnittstelle(request, {
  betriebsname, skill: 'kleine-reparatur', ort, preise, telefon: '031 555 03 03', adresse: 'Werkstattweg 1'
});
const konto = kontoUeberSchnittstelle;

test('Anfragen, Zusage und Unterwegs in Echtzeit mit Kontaktdaten beider Seiten', { tag: '@testdaten' }, async ({ page, browser, request }) => {
  test.skip(OHNE_TESTPASSWORT, 'Die Freigabe des Betriebs braucht die Koordination aus den Testdaten');
  const betriebsname = `Reparatur Echtzeit ${Date.now()}`;
  const helfer = await betrieb(request, betriebsname);

  try {
    // Anfrage der hilfesuchenden Person, erfasst über die Schnittstelle
    const suchende = await konto(request, 0, 'Oberfläche Anfragende', '031 555 04 04');
    const kategorien = await (await request.get('/api/kategorien')).json();
    const erfasst = await request.post('/api/anfragen', {
      ...mitToken(suchende.token),
      data: { kategorieId: kategorien.find((k) => k.code === 'kleine-reparatur').id, prioritaet: 1, ...ort, adresse: 'Testweg 9', freitext: 'Die Tür klemmt' }
    });
    expect(erfasst.status()).toBe(201);
    const anfrageId = (await erfasst.json()).id;

    // Helfende Person in einem zweiten Browserfenster: noch keine Anfrage
    const helferKontext = await browser.newContext();
    const helferSeite = await helferKontext.newPage();
    const helferFehler = konsoleBeobachten(helferSeite);
    await anmelden(helferSeite, helfer.eMail, passwort);
    await expect(helferSeite.getByRole('link', { name: 'Helfen', exact: true })).toBeVisible();
    await helferSeite.getByRole('link', { name: 'Helfen', exact: true }).click();
    await expect(helferSeite.getByText('Zurzeit wartet keine Anfrage auf Ihre Antwort.')).toBeVisible();

    // Anfragende Person fragt den Betrieb an; ihre Echtzeit-Verbindungen werden mitgeschrieben
    const fehler = konsoleBeobachten(page);
    const verbindungen = [];
    page.on('websocket', (ws) => verbindungen.push(ws.url()));
    await anmelden(page, suchende.eMail, passwort);
    await expect(page.getByRole('link', { name: 'Meine Anfragen' })).toBeVisible();
    await page.goto(`/anfragen/${anfrageId}`);
    const karte = page.locator('[data-test=vorschlag]', { hasText: betriebsname });
    await expect(karte.locator('[data-test=stand]')).toHaveText('noch nicht angefragt');
    await karte.getByRole('button', { name: 'Diesen Betrieb anfragen' }).click();
    await expect(karte.locator('[data-test=stand]')).toHaveText('angefragt, Antwort ausstehend');
    await expect(page.getByText(`Angefragt: ${betriebsname}.`)).toBeVisible();

    // Ohne Neuladen: Hinweis und Anfrage bei der helfenden Person, ohne Namen und Adresse der anfragenden Person
    const hinweis = helferSeite.locator('[data-test=echtzeit-hinweis]', { hasText: 'Neue Anfrage' });
    await expect(hinweis).toBeVisible();
    const offen = helferSeite.locator('[data-test=offene-anfrage]');
    await expect(offen).toHaveCount(1);
    await expect(offen).toContainText('Kleine Reparatur');
    await expect(offen).toContainText('Die Tür klemmt');
    await expect(offen).not.toContainText('Oberfläche Anfragende');
    await expect(offen).not.toContainText('Testweg 9');

    await offen.getByRole('button', { name: 'Annehmen' }).click();
    const einsatz = helferSeite.locator('[data-test=einsatz]');
    await expect(einsatz).toContainText('Oberfläche Anfragende');
    await expect(einsatz).toContainText('031 555 04 04');
    await expect(einsatz).toContainText('Testweg 9');

    // Ohne Neuladen: Zusage mit den Kontaktdaten des Betriebs bei der anfragenden Person
    await expect(page.locator('[data-test=echtzeit-hinweis]', { hasText: 'Zusage erhalten' })).toBeVisible();
    await expect(page.getByRole('status').filter({ hasText: 'hat zugesagt' })).toContainText(`${betriebsname} hat zugesagt.`);
    await expect(karte.locator('[data-test=stand]')).toHaveText('hat zugesagt');
    await expect(karte.locator('[data-test=kontakt]')).toContainText('031 555 03 03');
    await expect(karte.locator('[data-test=kontakt]')).toContainText('Werkstattweg 1');

    // Unterwegs: Hinweis, neuer Stand und Eintrag im Verlauf bei der anfragenden Person, ohne Neuladen
    await einsatz.getByRole('button', { name: 'Ich bin unterwegs' }).click();
    await expect(einsatz).toContainText('unterwegs');
    await expect(page.locator('[data-test=echtzeit-hinweis]', { hasText: 'Unterwegs' })).toBeVisible();
    await expect(page.getByRole('status').filter({ hasText: 'unterwegs' })).toContainText(`${betriebsname} ist unterwegs zu Ihnen.`);
    const verlauf = page.locator('[data-test=verlauf] li');
    await expect(verlauf).toHaveCount(4);
    await expect(verlauf.last()).toContainText('unterwegs');
    await expect(verlauf.last()).toContainText('durch die helfende Person');

    // Die Echtzeit läuft über WebSocket, ohne Token in der Adresse
    expect(verbindungen.some((adresse) => adresse.includes('/api/echtzeit'))).toBe(true);
    expect(verbindungen.filter((adresse) => /token/i.test(adresse))).toEqual([]);

    await erwarteKeineFehler(fehler);
    await erwarteKeineFehler(helferFehler);
    await helferKontext.close();
  } finally {
    // Der Betrieb zieht weg und ist danach wieder in Prüfung; andere Tests finden ihn nicht.
    await wegziehen(request, helfer, { betriebsname, preise });
  }
});
