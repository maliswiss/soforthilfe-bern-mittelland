// Oberflächentests: Verwaltung durch Plattformbetrieb und Mandantenadministration. Regionen anlegen, aus- und wieder
// einschalten; Konten und Rollen mit Rückfrage, die eigene Rolle bleibt gesperrt; Fehlermeldungen der Schnittstelle in
// der französischen Oberfläche.

import { test, expect } from '@playwright/test';
import { anmelden, konsoleBeobachten, erwarteKeineFehler, neueAdresse, OHNE_TESTPASSWORT, TESTPASSWORT, TESTKENNWORT } from './hilfen.mjs';

test('Plattformbetrieb: Regionen verwalten, Konten und Rollen aller Regionen', { tag: '@testdaten' }, async ({ page, request }) => {
  test.skip(OHNE_TESTPASSWORT, 'Der Plattformbetrieb stammt aus den Testdaten');
  const fehler = konsoleBeobachten(page);
  const kennung = `ui-${Date.now()}`;

  await anmelden(page, 'hans.betrieb@beispiel.invalid', TESTPASSWORT);
  await expect(page).toHaveURL(/\/regionen$/);
  await expect(page.getByRole('banner')).toContainText('Alle Regionen');
  await expect(page.locator('[data-test=region]', { hasText: 'Bern/Mittelland' })).toContainText('74 Gemeinden');

  // Neue Region: Pflichtangaben, dann anlegen
  await page.getByRole('button', { name: 'Region anlegen' }).click();
  await expect(page.getByRole('alert')).toHaveText('Bitte eine Kennung aus Kleinbuchstaben, Ziffern und Bindestrichen angeben.');
  await page.getByLabel('Kennung').fill(kennung);
  await page.getByLabel('Name', { exact: true }).fill('Oberfläche Testregion');
  await page.getByRole('button', { name: 'Region anlegen' }).click();
  await expect(page.getByRole('status')).toHaveText('Die Region Oberfläche Testregion ist angelegt und aktiv.');
  const region = page.locator('[data-test=region]', { hasText: kennung });
  await expect(region).toContainText('aktiv');
  await region.getByRole('button', { name: 'Ausschalten' }).click();
  await expect(page.getByRole('status')).toHaveText('Oberfläche Testregion ist ausgeschaltet.');
  await expect(region).toContainText('ausgeschaltet');
  await region.getByRole('button', { name: 'Einschalten' }).click();
  await expect(page.getByRole('status')).toHaveText('Oberfläche Testregion ist eingeschaltet.');

  // Konten und Rollen: neues Konto in Biel/Seeland wird Koordination
  const eMail = neueAdresse();
  expect((await request.post('/api/auth/registrierung', {
    data: { eMail, passwort: TESTKENNWORT, anzeigename: 'Oberfläche Rollenwechsel', kontoart: 1, mandant: 'biel-seeland' }
  })).status()).toBe(200);
  await page.getByRole('link', { name: 'Konten und Rollen' }).click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Konten und Rollen aller Regionen');
  await page.getByLabel('Name oder E-Mail-Adresse suchen').fill(eMail);
  const konto = page.locator('[data-test=konto]', { hasText: eMail });
  await expect(konto).toContainText('Biel/Seeland');
  await konto.getByLabel('Rolle von Oberfläche Rollenwechsel').selectOption('Koordination');
  await expect(konto).toContainText('Rolle von Oberfläche Rollenwechsel von «Helfende» zu «Koordination» ändern?');
  await konto.getByRole('button', { name: 'Ja, Rolle ändern' }).click();
  await expect(page.getByRole('status')).toHaveText('Oberfläche Rollenwechsel hat jetzt die Rolle «Koordination».');
  await expect(konto.getByLabel('Rolle von Oberfläche Rollenwechsel')).toHaveValue('Koordination');

  // Das eigene Konto ist nicht änderbar
  await page.getByLabel('Name oder E-Mail-Adresse suchen').fill('hans.betrieb@beispiel.invalid');
  await expect(page.locator('[data-test=konto]').getByRole('combobox')).toBeDisabled();
  await erwarteKeineFehler(fehler);
});

test('Mandantenadministration: nur die eigene Region, eigene Rolle gesperrt', { tag: '@testdaten' }, async ({ page }) => {
  test.skip(OHNE_TESTPASSWORT, 'Die Mandantenadministration stammt aus den Testdaten');
  await anmelden(page, 'greta.muster@beispiel.invalid', TESTPASSWORT);
  await expect(page).toHaveURL(/\/konten$/);
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Konten und Rollen Biel/Seeland');
  await expect(page.getByLabel('Region')).toHaveCount(0);
  // Der Plattformbetrieb gehört zu keiner Region und steht darum nicht im Rollenfilter
  await expect(page.locator('#kontorolle option')).toHaveText(['Alle Rollen', 'Hilfesuchende', 'Helfende', 'Koordination', 'Mandantenadministration']);
  await expect(page.locator('[data-test=konto]', { hasText: 'anna.beispiel@beispiel.invalid' })).toHaveCount(0);
  await page.getByLabel('Name oder E-Mail-Adresse suchen').fill('greta.muster');
  await expect(page.locator('[data-test=konto]')).toContainText('Ihr Konto');
  await expect(page.locator('[data-test=konto]').getByRole('combobox')).toBeDisabled();
  await expect(page.getByRole('link', { name: 'Regionen' })).toHaveCount(0);
});

test('Fehlermeldungen der Schnittstelle erscheinen in der französischen Oberfläche auf Französisch', async ({ page }) => {
  const fehler = konsoleBeobachten(page, [401]);
  await page.goto('/anmeldung');
  await page.getByRole('button', { name: 'fr', exact: true }).click();
  await page.getByLabel('Adresse e-mail').fill(neueAdresse());
  await page.getByLabel('Mot de passe', { exact: true }).fill('falsches-passwort');
  await page.locator('form button[type=submit]').click();
  await expect(page.getByRole('alert')).toHaveText('L’adresse e-mail ou le mot de passe est incorrect.');

  // Nach dem Wechsel zurück verschwindet die alte Meldung, eine neue erscheint auf Deutsch
  await page.getByRole('button', { name: 'de', exact: true }).click();
  await expect(page.getByRole('alert')).toHaveCount(0);
  await page.locator('form button[type=submit]').click();
  await expect(page.getByRole('alert')).toHaveText('E-Mail-Adresse oder Passwort ist falsch.');
  await erwarteKeineFehler(fehler);
});
