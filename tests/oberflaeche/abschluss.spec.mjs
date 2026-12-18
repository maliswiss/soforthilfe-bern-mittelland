// Oberflächentests: Abschluss mit Auftragswert und Vermittlungsgebühr, Beanstandung und Bewertung. Der Betrieb meldet
// den Abschluss in «Helfen» mit Vorschau der Gebühr; die anfragende Person sieht den Betrag ohne Neuladen,
// beanstandet ihn und bewertet den Einsatz, und der Betrieb sieht beides ebenfalls ohne Neuladen. Vorbereitet wird
// über die Schnittstelle; die Anfrage liegt in 3127 Mühlethurnen, Kategorie Pannenhilfe, die dort kein anderer Test
// verwendet.

import { test, expect } from '@playwright/test';
import {
  anmelden, konsoleBeobachten, erwarteKeineFehler, kontoUeberSchnittstelle, betriebUeberSchnittstelle, wegziehen, mitToken,
  OHNE_TESTPASSWORT, TESTKENNWORT
} from './hilfen.mjs';

const ort = { plz: '3127', ort: 'Mühlethurnen' };
const preise = { anfahrtChf: 45, stundenansatzChf: 110 };

test('Abschluss mit Gebühr, Beanstandung und Bewertung, ohne Neuladen auf beiden Seiten', { tag: '@testdaten' }, async ({ page, browser, request }) => {
  test.skip(OHNE_TESTPASSWORT, 'Die Freigabe des Betriebs braucht die Koordination aus den Testdaten');
  const betriebsname = `Pannendienst Abschluss ${Date.now()}`;
  const helfer = await betriebUeberSchnittstelle(request, {
    betriebsname, skill: 'pannenhilfe', ort, preise, telefon: '031 555 08 08', adresse: 'Garagenweg 3'
  });

  try {
    // Anfrage, Anfrage an den Betrieb und Zusage über die Schnittstelle
    const suchende = await kontoUeberSchnittstelle(request, 0, 'Oberfläche Abschluss', '031 555 09 09');
    const kategorien = await (await request.get('/api/kategorien')).json();
    const erfasst = await request.post('/api/anfragen', {
      ...mitToken(suchende.token),
      data: { kategorieId: kategorien.find((k) => k.code === 'pannenhilfe').id, prioritaet: 1, ...ort, freitext: 'Das Auto springt nicht an' }
    });
    expect(erfasst.status()).toBe(201);
    const anfrageId = (await erfasst.json()).id;
    const vorschlaege = await (await request.get(`/api/anfragen/${anfrageId}/vorschlaege`, mitToken(suchende.token))).json();
    const vorschlag = vorschlaege.find((v) => v.betriebsname === betriebsname);
    expect((await request.post(`/api/anfragen/${anfrageId}/vorschlaege/${vorschlag.id}/anfragen`, mitToken(suchende.token))).status()).toBe(200);
    expect((await request.post(`/api/vorschlaege/${vorschlag.id}/annehmen`, mitToken(helfer.token))).status()).toBe(200);

    // Anfragende Person auf der Seite ihrer Anfrage: zugesagt, noch kein Abschluss
    const fehler = konsoleBeobachten(page);
    await anmelden(page, suchende.eMail, TESTKENNWORT);
    await expect(page.getByRole('link', { name: 'Meine Anfragen' })).toBeVisible();
    await page.goto(`/anfragen/${anfrageId}`);
    await expect(page.getByRole('status').filter({ hasText: 'hat zugesagt' })).toBeVisible();
    await expect(page.locator('[data-test=abschluss]')).toHaveCount(0);

    // Betrieb in einem zweiten Browserfenster: Abschluss melden mit Vorschau der Gebühr
    const helferKontext = await browser.newContext();
    const helferSeite = await helferKontext.newPage();
    const helferFehler = konsoleBeobachten(helferSeite);
    await anmelden(helferSeite, helfer.eMail, TESTKENNWORT);
    await expect(helferSeite.getByRole('link', { name: 'Helfen', exact: true })).toBeVisible();
    await helferSeite.getByRole('link', { name: 'Helfen', exact: true }).click();
    const einsatz = helferSeite.locator('[data-test=einsatz]', { hasText: 'Oberfläche Abschluss' });
    await einsatz.getByRole('button', { name: 'Erledigt' }).click();
    const formular = einsatz.locator('[data-test=abschluss-melden]');
    await expect(formular).toContainText('Vermittlungsgebühr 10 %:');

    // Ohne gültigen Betrag kein Abschluss; die Vorschau rechnet mit, auch mit Komma
    await formular.getByRole('button', { name: 'Abschluss melden' }).click();
    await expect(formular).toContainText('Bitte geben Sie den Auftragswert in Franken ein');
    await formular.getByLabel('Auftragswert in Franken').fill('180,50');
    await expect(formular.locator('[data-test=gebuehr-vorschau]')).toContainText('CHF 18.05');
    await formular.getByRole('button', { name: 'Abschluss melden' }).click();
    await expect(helferSeite.getByText('Der Einsatz ist abgeschlossen. Die anfragende Person wurde informiert.')).toBeVisible();
    const abrechnung = einsatz.locator('[data-test=abschluss]');
    await expect(abrechnung).toContainText('Auftragswert CHF 180.50 · Vermittlungsgebühr CHF 18.05 (10 %)');
    await expect(einsatz.getByRole('button', { name: 'Erledigt' })).toHaveCount(0);

    // Ohne Neuladen bei der anfragenden Person: Hinweis, gemeldeter Betrag, keine Gebühr
    await expect(page.locator('[data-test=echtzeit-hinweis]', { hasText: 'Einsatz erledigt' })).toBeVisible();
    const abschluss = page.locator('[data-test=abschluss]');
    await expect(abschluss.locator('[data-test=auftragswert]')).toHaveText(`CHF 180.50, gemeldet von ${betriebsname}`);
    await expect(page.getByRole('status').filter({ hasText: 'abgeschlossen' }))
      .toContainText(`${betriebsname} meldet einen Auftragswert von CHF 180.50.`);
    await expect(page.getByText('Vermittlungsgebühr')).toHaveCount(0);

    // Ohne Nachrichten lädt der geschlossene Chat nicht mehr zum Schreiben ein
    const chat = page.locator('[data-test=chat]');
    await expect(chat).toContainText('In diesem Einsatz wurden keine Nachrichten geschrieben.');
    await expect(chat).not.toContainText('Schreiben Sie zum Beispiel');

    // Beanstandung: zu kurzer Grund wird abgewiesen, danach erfasst
    await abschluss.getByRole('button', { name: 'Betrag beanstanden' }).click();
    await abschluss.getByLabel('Was stimmt am Betrag nicht?').fill('zu');
    await abschluss.getByRole('button', { name: 'Beanstandung senden' }).click();
    await expect(page.getByText('Bitte beschreiben Sie kurz, was am Betrag nicht stimmt')).toBeVisible();
    await abschluss.getByLabel('Was stimmt am Betrag nicht?').fill('Vereinbart waren CHF 150.');
    await abschluss.getByRole('button', { name: 'Beanstandung senden' }).click();
    await expect(page.getByText('Ihre Beanstandung ist erfasst. Die Koordination prüft den Betrag.')).toBeVisible();
    await expect(abschluss.locator('[data-test=beanstandung]')).toContainText('«Vereinbart waren CHF 150.»');
    await expect(abschluss.getByRole('button', { name: 'Betrag beanstanden' })).toHaveCount(0);

    // Bewertung mit vier Sternen und Anmerkung
    const bewerten = page.locator('[data-test=bewerten]');
    await expect(bewerten).toContainText(`Wie zufrieden waren Sie mit ${betriebsname}?`);
    await bewerten.getByRole('button', { name: 'Bewertung speichern' }).click();
    await expect(page.getByText('Bitte wählen Sie 1 bis 5 Sterne.')).toBeVisible();
    await bewerten.getByLabel('4 von 5 Sternen').check();
    await bewerten.getByLabel('Anmerkung (freiwillig)').fill('Schnell da und freundlich.');
    await bewerten.getByRole('button', { name: 'Bewertung speichern' }).click();
    await expect(page.getByText('Vielen Dank, die Bewertung ist gespeichert.')).toBeVisible();
    const ihre = page.locator('[data-test=ihre-bewertung]');
    await expect(ihre.getByRole('img', { name: '4 von 5 Sternen' })).toBeVisible();
    await expect(ihre).toContainText('«Schnell da und freundlich.»');

    // Ohne Neuladen beim Betrieb: Hinweise, Beanstandung mit Grund und Bewertung
    await expect(helferSeite.locator('[data-test=echtzeit-hinweis]', { hasText: 'Betrag beanstandet' })).toBeVisible();
    await expect(helferSeite.locator('[data-test=echtzeit-hinweis]', { hasText: 'Neue Bewertung' })).toBeVisible();
    await expect(abrechnung.locator('[data-test=beanstandung]')).toContainText('«Vereinbart waren CHF 150.»');
    await expect(abrechnung.locator('[data-test=bewertung]').getByRole('img', { name: '4 von 5 Sternen' })).toBeVisible();
    await expect(abrechnung.locator('[data-test=bewertung]')).toContainText('«Schnell da und freundlich.»');
    // Der Betrieb sieht die eigene Bewertung auch im Stand seines Profils
    await expect(helferSeite.locator('[data-test=leistung]')).toContainText('Bewertung 4.0 von 5 (1 Bewertung)');

    await erwarteKeineFehler(fehler);
    await erwarteKeineFehler(helferFehler);
    await helferKontext.close();
  } finally {
    // Der Betrieb zieht weg und ist danach wieder in Prüfung; andere Tests finden ihn nicht.
    await wegziehen(request, helfer, { betriebsname, preise });
  }
});
