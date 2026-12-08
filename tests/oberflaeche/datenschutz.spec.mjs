// Oberflächentests: Datenschutzerklärung. Die Seite nennt verantwortliche Stelle, bearbeitete Daten, Empfänger,
// Fristen, Rechte und Schutzmassnahmen, auf Deutsch und auf Französisch. Die Verweise führen zum Impressum und zu
// «Meine Daten», ohne Anmeldung über die Anmeldung.

import { test, expect } from '@playwright/test';
import { konsoleBeobachten, erwarteKeineFehler } from './hilfen.mjs';

const abschnitt = (seite, id) => seite.locator(`[data-test=abschnitt-${id}]`);

test('Datenschutzerklärung auf Deutsch und Französisch', async ({ page }) => {
  const fehler = konsoleBeobachten(page);
  await page.goto('/datenschutz');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Datenschutzerklärung');
  for (const titel of ['In Kürze', 'Verantwortliche Stelle', 'Welche Daten die Plattform bearbeitet', 'Wofür die Daten gebraucht werden',
    'Wer Ihre Daten sieht', 'Aufbewahrungsfristen', 'Ihre Rechte', 'Wie Ihre Daten geschützt werden']) {
    await expect(page.getByRole('heading', { level: 2, name: titel })).toBeVisible();
  }
  await expect(abschnitt(page, 'verantwortlich')).toContainText('Soforthilfe Bern/Mittelland, Musterstrasse 1, 3000 Bern');
  await expect(abschnitt(page, 'verantwortlich').getByRole('link', { name: 'support@soforthilfe.example' }))
    .toHaveAttribute('href', 'mailto:support@soforthilfe.example');
  await expect(abschnitt(page, 'freitext')).toContainText('Der Text geht an keinen externen Dienst.');
  await expect(abschnitt(page, 'weitergabe')).toContainText('nicht an Dritte weitergegeben');
  await expect(abschnitt(page, 'rechte')).toContainText('EDÖB');
  await expect(page.locator('[data-test=fristen]')).toContainText('7 Tage');

  await page.getByRole('button', { name: 'fr', exact: true }).click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Déclaration de protection des données');
  await expect(page.getByRole('heading', { level: 2, name: 'Vos droits' })).toBeVisible();
  await expect(abschnitt(page, 'freitext')).toContainText('n’est transmis à aucun service externe');
  await expect(abschnitt(page, 'rechte')).toContainText('PFPDT');
  await expect(page.locator('[data-test=fristen]')).toContainText('7 jours');

  await page.getByRole('button', { name: 'de', exact: true }).click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Datenschutzerklärung');
  await erwarteKeineFehler(fehler);
});

test('Verweise zum Impressum und zu «Meine Daten»', async ({ page }) => {
  const fehler = konsoleBeobachten(page);
  await page.goto('/datenschutz');
  await abschnitt(page, 'verantwortlich').getByRole('link', { name: 'Weitere Angaben im Impressum' }).click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Impressum');

  // «Meine Daten» braucht eine Anmeldung; danach geht es dorthin zurück
  await page.goto('/datenschutz');
  await abschnitt(page, 'rechte').getByRole('link', { name: 'Zu «Meine Daten»' }).click();
  await expect(page).toHaveURL(/\/anmeldung\?weiter=(%2F|\/)meine-daten$/);
  await erwarteKeineFehler(fehler);
});
