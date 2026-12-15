// Oberflächentests: Arbeitsplatz der Koordination. Eine Beanstandung erscheint ohne Neuladen im Handlungsbedarf, mit
// den Kontakten beider Seiten, und wird als geklärt markiert; die Koordination sperrt einen Betrieb mit Grund, der
// Betrieb sieht den Grund, danach hebt die Koordination die Sperre auf. Vorbereitet wird über die Schnittstelle; die
// Anfrage liegt in 3114 Wichtrach, Kategorie Kleine Reparatur, die dort kein anderer Test verwendet.

import { test, expect } from '@playwright/test';
import {
  anmelden, konsoleBeobachten, erwarteKeineFehler, kontoUeberSchnittstelle, betriebUeberSchnittstelle, wegziehen, mitToken,
  OHNE_TESTPASSWORT, TESTPASSWORT, TESTKENNWORT
} from './hilfen.mjs';

const ort = { plz: '3114', ort: 'Wichtrach' };
const preise = { anfahrtChf: 30, stundenansatzChf: 85 };

test('Koordination: Beanstandung klären, Betrieb sperren und Sperre aufheben', { tag: '@testdaten' }, async ({ page, browser, request }) => {
  test.skip(OHNE_TESTPASSWORT, 'Die Koordination stammt aus den Testdaten');
  const betriebsname = `Reparaturdienst Wichtrach ${Date.now()}`;
  const helfer = await betriebUeberSchnittstelle(request, {
    betriebsname, skill: 'kleine-reparatur', ort, preise, telefon: '031 555 31 40', adresse: 'Werkstattweg 4'
  });

  try {
    // Abgeschlossener Einsatz über die Schnittstelle
    const suchende = await kontoUeberSchnittstelle(request, 0, 'Oberfläche Koordinationsfall', '031 555 31 41');
    const kategorien = await (await request.get('/api/kategorien')).json();
    const erfasst = await request.post('/api/anfragen', {
      ...mitToken(suchende.token),
      data: { kategorieId: kategorien.find((k) => k.code === 'kleine-reparatur').id, prioritaet: 1, ...ort }
    });
    expect(erfasst.status()).toBe(201);
    const anfrageId = (await erfasst.json()).id;
    const vorschlaege = await (await request.get(`/api/anfragen/${anfrageId}/vorschlaege`, mitToken(suchende.token))).json();
    const vorschlag = vorschlaege.find((v) => v.betriebsname === betriebsname);
    expect((await request.post(`/api/anfragen/${anfrageId}/vorschlaege/${vorschlag.id}/anfragen`, mitToken(suchende.token))).status()).toBe(200);
    expect((await request.post(`/api/vorschlaege/${vorschlag.id}/annehmen`, mitToken(helfer.token))).status()).toBe(200);
    expect((await request.post(`/api/einsaetze/${anfrageId}/erledigt`, { ...mitToken(helfer.token), data: { auftragswert: 310 } })).status()).toBe(204);

    // Koordination auf ihrem Arbeitsplatz
    const fehler = konsoleBeobachten(page);
    await anmelden(page, 'dora.probe@beispiel.invalid', TESTPASSWORT);
    await expect(page).toHaveURL(/\/koordination$/);
    await expect(page.locator('[data-test=kennzahlen]')).toContainText('Beanstandete Beträge');
    const fall = page.locator('[data-test=beanstandung]', { hasText: betriebsname });
    await expect(fall).toHaveCount(0);

    // Beanstandung über die Schnittstelle: Sie erscheint ohne Neuladen, mit Hinweis
    expect((await request.post(`/api/anfragen/${anfrageId}/beanstandung`, {
      ...mitToken(suchende.token), data: { grund: 'Vereinbart waren CHF 250.' }
    })).status()).toBe(204);
    await expect(page.locator('[data-test=echtzeit-hinweis]', { hasText: 'Betrag beanstandet' })).toBeVisible();
    await expect(fall).toContainText('Auftragswert CHF 310.00 · Vermittlungsgebühr CHF 31.00 (10 %)');
    await expect(fall).toContainText('«Vereinbart waren CHF 250.»');
    await expect(fall).toContainText('Oberfläche Koordinationsfall');
    await expect(fall.getByRole('link', { name: '031 555 31 41' })).toHaveAttribute('href', 'tel:0315553141');
    await expect(fall.getByRole('link', { name: '031 555 31 40' })).toBeVisible();

    await fall.getByRole('button', { name: 'Als geklärt markieren' }).click();
    await expect(page.getByRole('status')).toHaveText('Die Beanstandung ist als geklärt markiert.');
    await expect(fall).toHaveCount(0);

    // Sperre: ohne Grund nicht möglich, mit Grund und Bestätigung
    await page.getByLabel('Name, Postleitzahl oder Ort suchen').fill(betriebsname);
    const profil = page.locator('[data-test=helferprofil]', { hasText: betriebsname });
    await expect(profil).toContainText('verifiziert');
    await profil.getByRole('button', { name: 'Profil sperren' }).click();
    await expect(profil).toContainText(`Profil von ${betriebsname} wirklich sperren?`);
    await profil.getByRole('button', { name: 'Ja, sperren' }).click();
    await expect(page.getByRole('alert')).toHaveText('Bitte nennen Sie den Grund der Sperre (mindestens 5 Zeichen).');
    await profil.getByLabel('Grund der Sperre').fill('Mehrere Meldungen über nicht eingehaltene Termine.');
    await profil.getByRole('button', { name: 'Ja, sperren' }).click();
    await expect(page.getByRole('status')).toHaveText(`Das Profil von ${betriebsname} ist gesperrt.`);
    await expect(profil).toContainText('gesperrt');
    await expect(profil).toContainText('Grund: Mehrere Meldungen über nicht eingehaltene Termine.');
    await expect(page.locator('table')).toContainText('Profil.Gesperrt');

    // Der Betrieb sieht die Sperre mit Grund, direkt nach der Anmeldung in «Helfen»
    const helferKontext = await browser.newContext();
    const helferSeite = await helferKontext.newPage();
    const helferFehler = konsoleBeobachten(helferSeite);
    await anmelden(helferSeite, helfer.eMail, TESTKENNWORT);
    await expect(helferSeite).toHaveURL(/\/helfen$/);
    const sperre = helferSeite.locator('[data-test=sperre]');
    await expect(sperre).toContainText('Ihr Profil ist gesperrt.');
    await expect(sperre).toContainText('Grund: Mehrere Meldungen über nicht eingehaltene Termine.');

    // Rollen: Helfende öffnen die Seiten der Anfragenden nicht
    await helferSeite.goto('/anfragen');
    await expect(helferSeite).toHaveURL(/\/$/);
    await helferSeite.goto(`/anfragen/${anfrageId}`);
    await expect(helferSeite).toHaveURL(/\/$/);

    // Sperre aufheben: wieder verifiziert
    await profil.getByRole('button', { name: 'Sperre aufheben' }).click();
    await expect(page.getByRole('status')).toHaveText(`Die Sperre von ${betriebsname} ist aufgehoben.`);
    await expect(profil).toContainText('verifiziert');
    await expect(profil.getByRole('button', { name: 'Profil sperren' })).toBeVisible();
    await helferSeite.goto('/helfen');
    await expect(helferSeite.locator('[data-test=profilstand]')).toBeVisible();
    await expect(helferSeite.locator('[data-test=sperre]')).toHaveCount(0);

    // Die Beanstandung ist geklärt: Der Betrieb sieht beim Einsatz, wann die Koordination sie geklärt hat
    await expect(helferSeite.locator('[data-test=beanstandung-stand]')).toHaveText(/^Die Koordination hat den Betrag am .+ geklärt\.$/);

    await erwarteKeineFehler(fehler);
    await erwarteKeineFehler(helferFehler);
    await helferKontext.close();
  } finally {
    // Auch nach einem Abbruch: Sperre aufheben (falls noch gesperrt) und wegziehen; andere Tests finden den Betrieb nicht
    const koordination = (await (await request.post('/api/auth/anmeldung', {
      data: { eMail: 'dora.probe@beispiel.invalid', passwort: TESTPASSWORT }
    })).json()).token;
    const profilId = (await (await request.get('/api/helferprofil', mitToken(helfer.token))).json()).id;
    await request.delete(`/api/koordination/helferprofile/${profilId}/sperre`, mitToken(koordination));
    await wegziehen(request, helfer, { betriebsname, preise });
  }
});
