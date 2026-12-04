// Oberflächentests: Auswertung auf Klick. Die Koordination erstellt den Bericht der Woche mit einem erledigten Einsatz,
// sieht Zusammenfassung, Zahlen und Tabellen und lädt die CSV-Datei herunter; der Plattformbetrieb sieht alle
// Regionen und filtert auf eine. Vorbereitet wird über die Schnittstelle; die Anfrage liegt in 3122 Kehrsatz,
// Kategorie Transport- und Umzugshilfe, die dort kein anderer Test verwendet.

import { readFile } from 'node:fs/promises';
import { test, expect } from '@playwright/test';
import {
  anmelden, konsoleBeobachten, erwarteKeineFehler, kontoUeberSchnittstelle, betriebUeberSchnittstelle, wegziehen, mitToken,
  OHNE_TESTPASSWORT, TESTPASSWORT
} from './hilfen.mjs';

const ort = { plz: '3122', ort: 'Kehrsatz' };
const preise = { anfahrtChf: 40, stundenansatzChf: 100 };

test('Auswertung: Bericht der Woche mit CSV, Plattformbetrieb mit allen Regionen und Filter', { tag: '@testdaten' }, async ({ page, request }) => {
  test.skip(OHNE_TESTPASSWORT, 'Koordination und Plattformbetrieb stammen aus den Testdaten');
  const betriebsname = `Transporte Kehrsatz ${Date.now()}`;
  const helfer = await betriebUeberSchnittstelle(request, {
    betriebsname, skill: 'transporthilfe', ort, preise, telefon: '031 555 31 60', adresse: 'Lagerweg 2'
  });

  try {
    // Erledigter Einsatz über die Schnittstelle
    const suchende = await kontoUeberSchnittstelle(request, 0, 'Oberfläche Auswertung', '031 555 31 61');
    const kategorien = await (await request.get('/api/kategorien')).json();
    const erfasst = await request.post('/api/anfragen', {
      ...mitToken(suchende.token),
      data: { kategorieId: kategorien.find((k) => k.code === 'transporthilfe').id, prioritaet: 1, ...ort }
    });
    const anfrageId = (await erfasst.json()).id;
    const vorschlaege = await (await request.get(`/api/anfragen/${anfrageId}/vorschlaege`, mitToken(suchende.token))).json();
    const vorschlag = vorschlaege.find((v) => v.betriebsname === betriebsname);
    expect((await request.post(`/api/anfragen/${anfrageId}/vorschlaege/${vorschlag.id}/anfragen`, mitToken(suchende.token))).status()).toBe(200);
    expect((await request.post(`/api/vorschlaege/${vorschlag.id}/annehmen`, mitToken(helfer.token))).status()).toBe(200);
    expect((await request.post(`/api/einsaetze/${anfrageId}/erledigt`, { ...mitToken(helfer.token), data: { auftragswert: 640 } })).status()).toBe(204);

    // Koordination: Auswertung über die Navigation
    const fehler = konsoleBeobachten(page);
    await anmelden(page, 'dora.probe@beispiel.invalid', TESTPASSWORT);
    await page.getByRole('link', { name: 'Auswertung' }).click();
    await expect(page).toHaveURL(/\/auswertung$/);
    await expect(page.getByRole('heading', { level: 1 })).toHaveText('Auswertung Bern/Mittelland');
    await expect(page.getByLabel('Region')).toHaveCount(0);

    await page.getByLabel('Zeitraum').selectOption('woche');
    await page.getByRole('button', { name: 'Bericht erstellen' }).click();
    const bericht = page.locator('[data-test=bericht]');
    await expect(bericht.getByRole('heading', { level: 2 })).toContainText('Bericht für die Woche vom');
    await expect(bericht.locator('[data-test=zusammenfassung]')).toContainText('Auftragswert der erledigten Einsätze: CHF');
    await expect(bericht.locator('[data-test=zusammenfassung]')).toContainText('Stand jetzt:');
    await expect(bericht.locator('[data-test=auswertung-zahlen]')).toContainText('Vermittlungsgebühren (10 %)');
    const zeile = bericht.locator('[data-test=auftrag]', { hasText: betriebsname });
    await expect(zeile).toContainText('Transport- und Umzugshilfe');
    await expect(zeile).toContainText('3122 Kehrsatz');
    await expect(zeile).toContainText('640.00');
    await expect(zeile).toContainText('64.00');
    await expect(bericht.locator('[data-test=anbieter]')).toContainText(betriebsname);
    await expect(bericht).not.toContainText('Oberfläche Auswertung');

    // CSV: Semikolon, Kopfzeile in der Sprache der Oberfläche, Byte-Order-Mark für die Umlaute
    const [download] = await Promise.all([page.waitForEvent('download'), bericht.getByRole('button', { name: 'CSV herunterladen' }).click()]);
    expect(download.suggestedFilename()).toMatch(/^auswertung-woche-\d{4}-\d{2}-\d{2}\.csv$/);
    const csv = await readFile(await download.path(), 'utf8');
    expect(csv.charCodeAt(0)).toBe(0xfeff);
    expect(csv).toContain('Region;Erfasst;Kategorie;Ort;Dringlichkeit;Status;Helfende;Zugesagt;Erledigt;Auftragswert (CHF);Vermittlungsgebühr (CHF);Beanstandung');
    expect(csv).toContain(`${betriebsname};`);
    expect(csv).toContain(';640.00;64.00;');
    await page.getByRole('button', { name: 'Abmelden' }).click();

    // Plattformbetrieb: alle Regionen mit Übersicht, dann nur Biel/Seeland
    await anmelden(page, 'hans.betrieb@beispiel.invalid', TESTPASSWORT);
    await page.getByRole('link', { name: 'Auswertung' }).click();
    await expect(page.getByRole('heading', { level: 1 })).toHaveText('Auswertung aller Regionen');
    await page.getByRole('button', { name: 'Bericht erstellen' }).click();
    await expect(bericht.locator('[data-test=regionen]')).toContainText('Bern/Mittelland');
    await expect(bericht.locator('[data-test=auftrag]', { hasText: betriebsname })).toBeVisible();
    await page.getByLabel('Region').selectOption({ label: 'Biel/Seeland' });
    await page.getByRole('button', { name: 'Bericht erstellen' }).click();
    await expect(bericht).toContainText('nur Region Biel/Seeland');
    await expect(bericht.locator('[data-test=regionen]')).toHaveCount(0);
    await expect(bericht.locator('[data-test=auftrag]', { hasText: betriebsname })).toHaveCount(0);

    await erwarteKeineFehler(fehler);
  } finally {
    await wegziehen(request, helfer, { betriebsname, preise });
  }
});
