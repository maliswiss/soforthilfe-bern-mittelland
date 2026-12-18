// Oberflächentests: Meine Daten. Der eigene Name in der Kopfzeile führt zur Auskunft; die Angaben stehen auf der
// Seite und lassen sich als JSON-Datei herunterladen. Gelöscht wird erst mit Bestätigung und Passwort; danach ist die
// Person abgemeldet, sieht einen Hinweis und kann sich nicht mehr anmelden. Vorbereitet wird über die Schnittstelle.

import { test, expect } from '@playwright/test';
import { anmelden, konsoleBeobachten, erwarteKeineFehler, kontoUeberSchnittstelle, TESTKENNWORT } from './hilfen.mjs';

test('Meine Daten: Auskunft herunterladen und Konto löschen', async ({ page, request }) => {
  const fehler = konsoleBeobachten(page);
  const { eMail } = await kontoUeberSchnittstelle(request, 0, 'Oberfläche Auskunft', '031 555 31 26');

  await anmelden(page, eMail, TESTKENNWORT);
  await page.locator('[data-test=meine-daten]').click();
  await expect(page.getByRole('heading', { level: 1, name: 'Meine Daten' })).toBeVisible();
  const kontoDaten = page.locator('[data-test=konto]');
  await expect(kontoDaten).toContainText('Oberfläche Auskunft');
  await expect(kontoDaten).toContainText(eMail);
  await expect(kontoDaten).toContainText('031 555 31 26');
  await expect(kontoDaten).toContainText('Hilfesuchende');
  // Die Region mit ihrem Kurznamen, wie in der Kopfzeile
  await expect(kontoDaten).toContainText('Bern/Mittelland');
  await expect(kontoDaten).not.toContainText('Soforthilfe Bern/Mittelland');
  await expect(page.locator('[data-test=umfang]')).toContainText('keine Anfrage');

  // Herunterladen: eine JSON-Datei mit denselben Angaben
  const [datei] = await Promise.all([page.waitForEvent('download'), page.locator('[data-test=herunterladen]').click()]);
  expect(datei.suggestedFilename()).toMatch(/^meine-daten-\d{4}-\d{2}-\d{2}\.json$/);
  const inhalt = JSON.parse(await (await datei.createReadStream()).toArray().then((teile) => Buffer.concat(teile).toString('utf8')));
  expect(inhalt.konto.eMail).toBe(eMail);
  expect(inhalt.anfragen).toEqual([]);

  // Ohne Bestätigung und mit falschem Passwort wird nichts gelöscht
  const knopf = page.locator('[data-test=konto-loeschen]');
  await knopf.click();
  await expect(page.getByRole('alert')).toHaveText('Bitte bestätigen Sie, dass Sie Ihr Konto löschen möchten.');
  await page.getByLabel('Ich möchte mein Konto endgültig löschen.').check();
  await page.getByLabel('Passwort zur Bestätigung').fill('falsches-passwort');
  await knopf.click();
  await expect(page.getByRole('alert')).toHaveText('Das Passwort stimmt nicht.');

  await page.getByLabel('Passwort zur Bestätigung').fill(TESTKENNWORT);
  await knopf.click();
  await expect(page.getByRole('status')).toHaveText('Ihr Konto ist gelöscht. Danke, dass Sie die Plattform genutzt haben.');
  await expect(page.getByRole('link', { name: 'Anmelden' })).toBeVisible();

  // Die Anmeldung ist nicht mehr möglich
  await anmelden(page, eMail, TESTKENNWORT);
  await expect(page.getByRole('alert')).toBeVisible();
  await expect(page).toHaveURL(/\/anmeldung/);
  await erwarteKeineFehler(fehler);
});
