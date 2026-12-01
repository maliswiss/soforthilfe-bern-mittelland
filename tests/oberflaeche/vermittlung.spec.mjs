// Oberflächentests: Auswahl, Zusage, Status und Hinweise in Echtzeit. Die anfragende Person fragt einen
// vorgeschlagenen Betrieb an; die helfende Person sieht die Anfrage ohne Neuladen, sagt zu und meldet sich als
// unterwegs, und die anfragende Person erhält Zusage, Kontaktdaten und neuen Stand ebenfalls ohne Neuladen.
// Vorbereitet wird über die Schnittstelle; die Anfrage liegt in 3088 Rüeggisberg, Kategorie Kleine Reparatur, die
// sonst kein Oberflächentest verwendet.

import { test, expect } from '@playwright/test';
import { anmelden, konsoleBeobachten, erwarteKeineFehler, neueAdresse, OHNE_TESTPASSWORT, TESTPASSWORT } from './hilfen.mjs';

const ort = { plz: '3088', ort: 'Rüeggisberg' };
const preise = { anfahrtChf: 35, stundenansatzChf: 80 };
const passwort = 'oberflaeche-passwort-123';
const mitToken = (token) => ({ headers: { Authorization: `Bearer ${token}` } });

async function konto(request, kontoart, anzeigename, telefon) {
  const eMail = neueAdresse();
  const antwort = await request.post('/api/auth/registrierung', {
    data: { eMail, passwort, anzeigename, kontoart, telefon, mandant: 'bern-mittelland' }
  });
  expect(antwort.status()).toBe(200);
  return { eMail, token: (await antwort.json()).token };
}

// Verifizierter Betrieb mit der Fähigkeit «Kleine Reparatur» in Rüeggisberg
async function betrieb(request, betriebsname) {
  const helfer = await konto(request, 1, 'Oberfläche Inhaberin', '031 555 03 03');
  const skills = await (await request.get('/api/skills')).json();
  const skillIds = [skills.find((s) => s.code === 'kleine-reparatur').id];
  const profil = await request.put('/api/helferprofil', {
    ...mitToken(helfer.token),
    data: { typ: 1, betriebsname, ...ort, radiusKm: 10, skillIds, adresse: 'Werkstattweg 1', ...preise }
  });
  expect(profil.status()).toBe(200);

  const koordination = (await (await request.post('/api/auth/anmeldung', {
    data: { eMail: 'dora.probe@beispiel.invalid', passwort: TESTPASSWORT }
  })).json()).token;
  const nachweis = await (await request.post('/api/verifizierungen', { ...mitToken(helfer.token), data: { art: 3, nachweiswert: null } })).json();
  const entscheid = await request.post(`/api/verifizierungen/${nachweis.id}/entscheid`, {
    ...mitToken(koordination),
    data: { freigeben: true, bemerkung: null }
  });
  expect(entscheid.status()).toBe(200);
  return { ...helfer, skillIds };
}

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

    // Anfragende Person fragt den Betrieb an
    const fehler = konsoleBeobachten(page);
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
    await expect(einsatz).toContainText(/031 ?555 ?04 ?04/);
    await expect(einsatz).toContainText('Testweg 9');

    // Ohne Neuladen: Zusage mit den Kontaktdaten des Betriebs bei der anfragenden Person
    await expect(page.locator('[data-test=echtzeit-hinweis]', { hasText: 'Zusage erhalten' })).toBeVisible();
    await expect(page.getByRole('status').filter({ hasText: 'hat zugesagt' })).toContainText(`${betriebsname} hat zugesagt.`);
    await expect(karte.locator('[data-test=stand]')).toHaveText('hat zugesagt');
    await expect(karte.locator('[data-test=kontakt]')).toContainText(/031 ?555 ?03 ?03/);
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

    await erwarteKeineFehler(fehler);
    await erwarteKeineFehler(helferFehler);
    await helferKontext.close();
  } finally {
    // Der Betrieb zieht weg und ist danach wieder in Prüfung; andere Tests finden ihn nicht.
    await request.put('/api/helferprofil', {
      ...mitToken(helfer.token),
      data: { typ: 1, betriebsname, plz: '3011', ort: 'Bern', radiusKm: 10, skillIds: helfer.skillIds, ...preise }
    });
  }
});
