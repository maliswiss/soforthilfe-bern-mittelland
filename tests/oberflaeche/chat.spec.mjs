// Oberflächentests: Chat je Anfrage. Nach der Zusage schreiben die anfragende Person auf der Seite der Anfrage und
// der Betrieb in «Helfen» miteinander; Nachrichten erscheinen auf der anderen Seite ohne Neuladen. Vorbereitet wird
// über die Schnittstelle; die Anfrage liegt in 3087 Niedermuhlern, Kategorie IT-Soforthilfe, die dort kein anderer
// Test verwendet.

import { test, expect } from '@playwright/test';
import {
  anmelden, konsoleBeobachten, erwarteKeineFehler, kontoUeberSchnittstelle, betriebUeberSchnittstelle, wegziehen, mitToken,
  OHNE_TESTPASSWORT, TESTKENNWORT
} from './hilfen.mjs';

const ort = { plz: '3087', ort: 'Niedermuhlern' };
const preise = { anfahrtChf: 25, stundenansatzChf: 90 };

test('Chat nach der Zusage: beide Seiten schreiben, ohne Neuladen', { tag: '@testdaten' }, async ({ page, browser, request }) => {
  test.skip(OHNE_TESTPASSWORT, 'Die Freigabe des Betriebs braucht die Koordination aus den Testdaten');
  const betriebsname = `Computerhilfe Chat ${Date.now()}`;
  const helfer = await betriebUeberSchnittstelle(request, {
    betriebsname, skill: 'it-soforthilfe', ort, preise, telefon: '031 555 06 06', adresse: 'Netzweg 2'
  });

  try {
    // Anfrage, Anfrage an den Betrieb und Zusage über die Schnittstelle
    const suchende = await kontoUeberSchnittstelle(request, 0, 'Oberfläche Chat', '031 555 07 07');
    const kategorien = await (await request.get('/api/kategorien')).json();
    const erfasst = await request.post('/api/anfragen', {
      ...mitToken(suchende.token),
      data: { kategorieId: kategorien.find((k) => k.code === 'it-soforthilfe').id, prioritaet: 1, ...ort }
    });
    expect(erfasst.status()).toBe(201);
    const anfrageId = (await erfasst.json()).id;
    const vorschlaege = await (await request.get(`/api/anfragen/${anfrageId}/vorschlaege`, mitToken(suchende.token))).json();
    const vorschlag = vorschlaege.find((v) => v.betriebsname === betriebsname);
    expect((await request.post(`/api/anfragen/${anfrageId}/vorschlaege/${vorschlag.id}/anfragen`, mitToken(suchende.token))).status()).toBe(200);
    expect((await request.post(`/api/vorschlaege/${vorschlag.id}/annehmen`, mitToken(helfer.token))).status()).toBe(200);

    // Betrieb in einem zweiten Browserfenster, Chat noch zugeklappt
    const helferKontext = await browser.newContext();
    const helferSeite = await helferKontext.newPage();
    const helferFehler = konsoleBeobachten(helferSeite);
    await anmelden(helferSeite, helfer.eMail, TESTKENNWORT);
    await expect(helferSeite.getByRole('link', { name: 'Helfen', exact: true })).toBeVisible();
    await helferSeite.getByRole('link', { name: 'Helfen', exact: true }).click();
    const einsatz = helferSeite.locator('[data-test=einsatz]', { hasText: 'Oberfläche Chat' });
    await expect(einsatz).toBeVisible();

    // Anfragende Person schreibt auf der Seite der Anfrage
    const fehler = konsoleBeobachten(page);
    await anmelden(page, suchende.eMail, TESTKENNWORT);
    await expect(page.getByRole('link', { name: 'Meine Anfragen' })).toBeVisible();
    await page.goto(`/anfragen/${anfrageId}`);
    const chat = page.locator('[data-test=chat]');
    await expect(chat.getByRole('heading', { name: 'Nachrichten' })).toBeVisible();
    await expect(chat).toContainText('Noch keine Nachrichten.');
    await chat.getByLabel('Nachricht', { exact: true }).fill('Der Drucker zeigt <b>Fehler 42</b>.');
    await chat.getByRole('button', { name: 'Nachricht senden' }).click();
    await expect(chat.locator('[data-test=chat-nachricht]')).toHaveCount(1);
    await expect(chat.locator('[data-test=chat-nachricht]').first()).toContainText('Sie');

    // Beim Betrieb: Hinweis ohne Text, solange der Chat zu ist; danach die Nachricht als Text, nicht als HTML
    await expect(helferSeite.locator('[data-test=echtzeit-hinweis]', { hasText: 'Neue Nachricht' })).toBeVisible();
    await expect(helferSeite.locator('[data-test=echtzeit-hinweis]')).not.toContainText('Fehler 42');
    await einsatz.getByRole('button', { name: 'Nachrichten' }).click();
    const helferChat = einsatz.locator('[data-test=chat]');
    const erste = helferChat.locator('[data-test=chat-nachricht]').first();
    await expect(erste).toContainText('Anfragende Person');
    await expect(erste).toContainText('Der Drucker zeigt <b>Fehler 42</b>.');
    await expect(helferChat.locator('b')).toHaveCount(0);

    // Antwort des Betriebs mit Enter; bei der anfragenden Person ohne Neuladen
    await helferChat.getByLabel('Nachricht', { exact: true }).fill('Ich bin in 15 Minuten bei Ihnen.');
    await helferChat.getByLabel('Nachricht', { exact: true }).press('Enter');
    await expect(helferChat.locator('[data-test=chat-nachricht]')).toHaveCount(2);
    const antwort = chat.locator('[data-test=chat-nachricht]').nth(1);
    // Bei der anfragenden Person steht der Name des Betriebs statt der Rolle
    await expect(antwort).toContainText(betriebsname);
    await expect(antwort).toContainText('Ich bin in 15 Minuten bei Ihnen.');
    // Der Chat ist offen: kein zusätzlicher Hinweis für diese Nachricht
    await expect(page.locator('[data-test=echtzeit-hinweis]', { hasText: 'Neue Nachricht' })).toHaveCount(0);

    // Nach dem Abbruch nur noch lesen
    await page.getByRole('button', { name: 'Anfrage abbrechen' }).click();
    await page.getByRole('button', { name: 'Ja, abbrechen' }).click();
    await expect(chat).toContainText('Der Chat ist geschlossen. Der Verlauf bleibt lesbar.');
    await expect(chat.getByRole('button', { name: 'Nachricht senden' })).toHaveCount(0);
    await expect(chat.locator('[data-test=chat-nachricht]')).toHaveCount(2);

    await erwarteKeineFehler(fehler);
    await erwarteKeineFehler(helferFehler);
    await helferKontext.close();
  } finally {
    await wegziehen(request, helfer, { betriebsname, preise });
  }
});
