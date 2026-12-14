// Oberflächentests: Startseite, Notfallband, Fusszeile und Region aus der Postleitzahl.

import { test, expect } from '@playwright/test';
import { konsoleBeobachten, erwarteKeineFehler, registrieren, OHNE_TESTPASSWORT } from './hilfen.mjs';

test('Notfallband mit 144 steht auf jeder Seite', async ({ page }) => {
  for (const pfad of ['/', '/anmeldung', '/registrierung', '/so-funktioniert-es']) {
    await page.goto(pfad);
    const anruf = page.getByRole('link', { name: 'Jetzt 144 anrufen' });
    await expect(anruf, pfad).toBeVisible();
    await expect(anruf, pfad).toHaveAttribute('href', 'tel:144');
  }
});

test('Eine unbekannte Adresse zeigt «Seite nicht gefunden» mit Weg zur Startseite', async ({ page }) => {
  await page.goto('/gibt-es-nicht');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Seite nicht gefunden');
  await page.getByRole('link', { name: 'Zur Startseite' }).click();
  await expect(page).toHaveURL(/\/$/);
});

test('Startseite zeigt zehn Kategorien, kostenlose sind gekennzeichnet', async ({ page }) => {
  const fehler = konsoleBeobachten(page);
  await page.goto('/');

  await expect(page.getByRole('heading', { level: 1 })).toContainText('Passende Hilfe finden.');
  // Nur die Kacheln im Inhalt; der Sprachumschalter in der Kopfzeile zählt nicht
  const kacheln = page.locator('main [aria-pressed]');
  await expect(kacheln).toHaveCount(10);
  await expect(page.getByRole('button', { name: /Nachbarschaftshilfe/ })).toContainText('kostenlos');
  await expect(page.getByRole('button', { name: /^Schlüsseldienst$/ })).not.toContainText('kostenlos');
  await erwarteKeineFehler(fehler);
});

test('Ohne Auswahl oder mit zu kurzem Text erscheint ein Hinweis', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: 'Hilfe finden' }).click();
  await expect(page.getByRole('alert')).toHaveText('Bitte wählen Sie eine Kategorie.');

  await page.getByRole('tab', { name: 'Frei beschreiben' }).click();
  await page.getByLabel('Beschreiben Sie Ihr Anliegen in eigenen Worten').fill('Hilfe');
  await page.getByRole('button', { name: 'Hilfe finden' }).click();
  await expect(page.getByRole('alert')).toHaveText('Bitte beschreiben Sie Ihr Anliegen in einem kurzen Satz.');
});

test('Keine Regionswahl: die Region folgt aus der Postleitzahl der Registrierung', { tag: '@testdaten' }, async ({ page }) => {
  test.skip(OHNE_TESTPASSWORT, 'Die Region Biel/Seeland kommt mit den Testdaten');
  await page.goto('/');
  await expect(page.getByRole('combobox')).toHaveCount(0);

  await page.goto('/registrierung');
  await registrieren(page, { plz: '2502', ort: 'Biel/Bienne' });
  await expect(page).toHaveURL(/\/anfragen$/);
  await expect(page.getByRole('banner')).toContainText('Biel/Seeland');
  await page.getByRole('button', { name: 'Abmelden' }).click();
});

test('Postleitzahl ausserhalb der Regionen wird bei der Registrierung erklärt', async ({ page }) => {
  await page.goto('/registrierung');
  await registrieren(page, { plz: '8001', ort: 'Zürich' });
  await expect(page.getByRole('alert')).toHaveText('Für die Postleitzahl 8001 gibt es noch keine Region auf der Plattform.');
  await expect(page).toHaveURL(/\/registrierung/);
});

test('Fusszeile: Support mit Platzhaltern, Notfall-Support getrennt von 144, Rechtliches und Quellen im Impressum', async ({ page }) => {
  await page.goto('/');
  const fuss = page.getByRole('contentinfo');
  const support = fuss.locator('[data-test=support]');
  await expect(support.getByRole('link', { name: 'support@soforthilfe.example' })).toHaveAttribute('href', 'mailto:support@soforthilfe.example');
  await expect(support).toContainText('Störung der Plattform ausserhalb der Servicezeiten: 031 000 00 99');
  await expect(support).toContainText('Kein Notruf: Bei einem medizinischen Notfall 144 anrufen.');
  await expect(page.locator('section[aria-label="Vertrauen und Schutz"]')).toContainText('Keine versteckten Kosten');

  // Kein zweiter Notruf in der Fusszeile, das Notfallband steht oben auf jeder Seite
  await expect(fuss).not.toContainText('Medizinischer Notfall: 144');

  // Die Quellen der Orte, Fotos und Ikonen stehen im Impressum
  await fuss.getByRole('link', { name: 'Impressum' }).click();
  await expect(page).toHaveURL(/\/impressum$/);
  await expect(page.getByRole('contentinfo')).not.toContainText('Medizinischer Notfall: 144');
  const quellen = page.locator('[data-test=quellen]');
  await expect(quellen).toContainText('Amtliches Ortschaftenverzeichnis © swisstopo');
  await expect(quellen).toContainText('Unsplash');
  await expect(quellen).toContainText('3dicons (CC0)');
  await expect(quellen).toContainText('Lucide (ISC-Lizenz)');
  await expect(page.locator('[data-test=platzhalter]')).toContainText('Platzhalter');

  await page.getByRole('contentinfo').getByRole('link', { name: 'Nutzungsbedingungen' }).click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Nutzungsbedingungen');
  await expect(page.locator('[data-test=nutzungsbedingungen]')).toContainText('Vermittlungsgebühr von 10 Prozent');
  await page.getByRole('contentinfo').getByRole('link', { name: 'Datenschutz' }).click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Datenschutzerklärung');
});

test('Passwort mit Auge-Knopf ein- und ausblenden', async ({ page }) => {
  await page.goto('/anmeldung');
  const feld = page.getByLabel('Passwort', { exact: true });
  await feld.fill('geheimes-wort');
  await expect(feld).toHaveAttribute('type', 'password');
  await page.getByRole('button', { name: 'Eingabe anzeigen' }).click();
  await expect(feld).toHaveAttribute('type', 'text');
  await expect(page.getByRole('button', { name: 'Eingabe verbergen' })).toHaveAttribute('aria-pressed', 'true');
  await page.getByRole('button', { name: 'Eingabe verbergen' }).click();
  await expect(feld).toHaveAttribute('type', 'password');
});

test('Geschützte Seiten führen zur Anmeldung und merken sich das Ziel', async ({ page }) => {
  await page.goto('/anfragen');
  await expect(page).toHaveURL(/\/anmeldung\?weiter=%2Fanfragen|\/anmeldung\?weiter=\/anfragen/);
  await expect(page.getByRole('heading', { name: 'Anmelden' })).toBeVisible();
});
