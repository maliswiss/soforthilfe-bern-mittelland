// Oberflächentests: Schutz der Standortdaten. Die abgeschlossene Anfrage der Testdaten ist älter als die Frist: Die
// helfende Person sieht keine Kontaktdaten und keine Adresse mehr, nur den Hinweis. Beim Erfassen erklärt ein
// Hinweis, wer die Adresse wie lange sieht; die Seite Datenschutz nennt die Frist und alle Aufbewahrungsfristen.

import { test, expect } from '@playwright/test';
import { anmelden, konsoleBeobachten, erwarteKeineFehler, OHNE_TESTPASSWORT, TESTPASSWORT } from './hilfen.mjs';

test('Nach Ablauf der Frist keine Kontaktdaten mehr beim Einsatz', { tag: '@testdaten' }, async ({ page }) => {
  test.skip(OHNE_TESTPASSWORT, 'Die abgeschlossene Anfrage stammt aus den Testdaten');
  const fehler = konsoleBeobachten(page);

  // Nach der Anmeldung landen Helfende auf «Helfen»
  await anmelden(page, 'clara.fiktiv@beispiel.invalid', TESTPASSWORT);
  await expect(page).toHaveURL(/\/helfen$/);
  // Die abgeschlossene Anfrage der Testdaten in 3110 Münsingen; ihr Text kann nach der Bereinigung fehlen
  const einsatz = page.locator('[data-test=einsatz]', { hasText: '3110 Münsingen' });
  await expect(einsatz.locator('[data-test=kontakt-bis]')).toContainText('nicht mehr sichtbar; die Adresse wird gelöscht.');
  await expect(einsatz.getByText('Anna Beispiel')).toHaveCount(0);
  await expect(einsatz.getByText('Beispielweg 7')).toHaveCount(0);
  await erwarteKeineFehler(fehler);
});

test('Hinweis zur Adresse beim Erfassen und Frist im Datenschutz', { tag: '@testdaten' }, async ({ page }) => {
  test.skip(OHNE_TESTPASSWORT, 'Die hilfesuchende Person stammt aus den Testdaten');
  const fehler = konsoleBeobachten(page);

  await anmelden(page, 'anna.beispiel@beispiel.invalid', TESTPASSWORT);
  await expect(page.getByRole('link', { name: 'Meine Anfragen' })).toBeVisible();
  await page.goto('/');
  await page.getByRole('button', { name: /^Nachbarschaftshilfe/ }).click();
  await page.getByRole('button', { name: 'Hilfe finden' }).click();
  await expect(page.getByLabel('Strasse und Nummer')).toHaveAccessibleDescription(
    'Nur die Person, die zusagt, sieht die Adresse, bis 7 Tage nach dem Abschluss. Danach wird sie gelöscht.'
  );

  await page.goto('/datenschutz');
  await expect(page.locator('[data-test=datenschutz]')).toContainText('noch 7 Tage sichtbar');
  // Aufbewahrungsfristen aus der Schnittstelle
  const fristen = page.locator('[data-test=fristen]');
  await expect(fristen.getByRole('row', { name: /Genaue Adresse und Kontaktdaten nach dem Abschluss/ })).toContainText('7 Tage');
  await expect(fristen.getByRole('row', { name: /Protokoll sicherheitsrelevanter Vorgänge/ })).toContainText('365 Tage');
  await expect(fristen.getByRole('row', { name: /Auftragswert und Vermittlungsgebühr/ })).toContainText('10 Jahre');
  await erwarteKeineFehler(fehler);
});
