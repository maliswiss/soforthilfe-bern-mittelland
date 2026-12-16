<script setup>
/// Auswertung auf Klick: Zeitraum und Tag wählen, «Bericht erstellen». Die Koordination sieht ihre Region, der
/// Plattformbetrieb alle Regionen oder eine gewählte. Der Bericht lässt sich drucken und als CSV herunterladen.
import { computed, onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { kultur, zeitpunkt } from '../i18n';
import { holen } from '../api/klient';
import { betrag, franken, zahl } from '../api/betrag';
import { kategorieName } from '../api/datentexte';
import { useKonto, regionKurzname } from '../stores/konto';
import HinweisFeld from '../components/HinweisFeld.vue';
import Ikone from '../components/Ikone.vue';

const konto = useKonto();
const { t } = useI18n();

// Heutiger Tag im Format des Datumsfelds (JJJJ-MM-TT) in Schweizer Zeit, so wie die Schnittstelle die Tage
// abgrenzt; ein Browser in einer anderen Zeitzone würde zwischen Mitternacht und 1 Uhr sonst den Vortag wählen.
function heute() {
  const teile = new Intl.DateTimeFormat('en', {
    timeZone: 'Europe/Zurich', year: 'numeric', month: '2-digit', day: '2-digit'
  }).formatToParts(new Date());
  const wert = (typ) => teile.find((t) => t.type === typ).value;
  return `${wert('year')}-${wert('month')}-${wert('day')}`;
}

const zeitraum = ref('tag');
const datum = ref(heute());
const region = ref('');
const bericht = ref(null);
const laeuft = ref(false);
const fehler = ref('');

const alleRegionen = computed(() => konto.istPlattformbetrieb);
const titel = computed(() =>
  alleRegionen.value ? t('auswertung.titelAlle') : t('auswertung.titel', { region: konto.regionName })
);

onMounted(() => {
  if (alleRegionen.value && konto.regionen.length === 0) {
    konto.regionenLaden();
  }
});

async function erstellen() {
  fehler.value = '';
  laeuft.value = true;
  try {
    const abfrage = new URLSearchParams({ zeitraum: zeitraum.value, datum: datum.value });
    if (alleRegionen.value && region.value) {
      abfrage.set('region', region.value);
    }
    bericht.value = await holen(`/auswertung?${abfrage}`, konto.token);
  } catch (problem) {
    fehler.value = problem.message;
  } finally {
    laeuft.value = false;
  }
}

const tagFormat = (wert, optionen = { dateStyle: 'medium' }) =>
  new Date(`${wert}T12:00:00`).toLocaleDateString(kultur(), optionen);
const zeit = zeitpunkt;

// Bezeichnung des Zeitraums, zum Beispiel «Woche vom 28.11.2026 bis 04.12.2026»
const bezeichnung = computed(() => {
  const b = bericht.value;
  if (!b) {
    return '';
  }
  if (b.zeitraum === 'monat') {
    return t('auswertung.bezeichnungMonat', { monat: tagFormat(b.von, { month: 'long', year: 'numeric' }) });
  }
  return b.zeitraum === 'woche'
    ? t('auswertung.bezeichnungWoche', { von: tagFormat(b.von), bis: tagFormat(b.bis) })
    : t('auswertung.bezeichnungTag', { tag: tagFormat(b.von, { dateStyle: 'full' }) });
});

const kategorie = (zeile) => (zeile.kategorieCode ? kategorieName(zeile.kategorieCode, zeile.kategorie) : t('meineAnfragen.ohneKategorie'));

// Zusammenfassung in ganzen Sätzen, damit der Bericht auch ohne Tabellen verständlich ist
const saetze = computed(() => {
  const k = bericht.value?.kennzahlen;
  if (!k) {
    return [];
  }
  const liste = [];
  if (k.neueAnfragen === 0 && k.zugesagt === 0 && k.erledigt === 0 && k.abgebrochen === 0) {
    liste.push(t('auswertung.satzKeine'));
  } else {
    liste.push(t('auswertung.satzVerlauf', {
      neu: t('auswertung.anzahlAnfragen', { anzahl: k.neueAnfragen }, k.neueAnfragen),
      zugesagt: k.zugesagt,
      erledigt: k.erledigt,
      abgebrochen: k.abgebrochen
    }));
  }
  if (k.auftragsvolumen > 0) {
    liste.push(t('auswertung.satzVolumen', { volumen: franken(k.auftragsvolumen), gebuehren: franken(k.vermittlungsgebuehren) }));
    if (k.gebuehrenBeanstandet > 0) {
      liste.push(t('auswertung.satzZurueckgestellt', { betrag: franken(k.gebuehrenBeanstandet) }));
    }
  } else if (k.erledigt > 0) {
    liste.push(t('auswertung.satzKostenlos'));
  }
  if (k.medianMinutenBisZusage !== null) {
    liste.push(t('auswertung.satzMedian', { minuten: k.medianMinutenBisZusage }, k.medianMinutenBisZusage));
  }
  liste.push(t('auswertung.satzAktuell', {
    offen: t('auswertung.anzahlOhneZusage', { anzahl: k.aktuellOffen }, k.aktuellOffen),
    koordination: k.aktuellBeiKoordination,
    beanstandet: t('auswertung.anzahlBeanstandungen', { anzahl: k.aktuellBeanstandet }, k.aktuellBeanstandet)
  }));
  return liste;
});

const zahlen = computed(() => {
  const k = bericht.value?.kennzahlen;
  return k
    ? [
        { titel: t('auswertung.neu'), wert: zahl(k.neueAnfragen) },
        { titel: t('auswertung.zugesagt'), wert: zahl(k.zugesagt) },
        { titel: t('auswertung.erledigt'), wert: zahl(k.erledigt) },
        { titel: t('auswertung.abgebrochen'), wert: zahl(k.abgebrochen) },
        { titel: t('auswertung.volumen'), wert: franken(k.auftragsvolumen) },
        { titel: t('auswertung.gebuehren', { satz: zahl(bericht.value.gebuehrensatz) }), wert: franken(k.vermittlungsgebuehren) }
      ]
    : [];
});

// Zelle für die CSV-Datei: Werte, die mit =, +, -, @ oder einem Steuerzeichen beginnen, erhalten ein Hochkomma, damit
// Tabellenprogramme sie nicht als Formel ausführen (CSV-Injection)
function zelle(wert) {
  let text = wert === null || wert === undefined ? '' : String(wert);
  if (/^[=+\-@\t\r]/.test(text)) {
    text = `'${text}`;
  }
  return /[";\n]/.test(text) ? `"${text.replaceAll('"', '""')}"` : text;
}

const drucken = () => window.print();

function csvHerunterladen() {
  const b = bericht.value;
  const kopf = [
    t('auswertung.spalteRegion'), t('auswertung.spalteErfasst'), t('auswertung.spalteKategorie'), t('auswertung.spalteOrt'),
    t('auswertung.spalteDringlichkeit'), t('auswertung.spalteStatus'), t('auswertung.spalteHelfende'),
    t('auswertung.spalteZugesagt'), t('auswertung.spalteErledigt'), t('auswertung.spalteAuftragswert'),
    t('auswertung.spalteGebuehr'), t('auswertung.spalteBeanstandung')
  ];
  const zeilen = b.auftraege.map((a) => [
    regionKurzname(a.regionName), zeit(a.erstelltAm), kategorie(a), `${a.plz} ${a.ort}`, t(`prioritaet.${a.prioritaet}`),
    t(`status.${a.status}`), a.helfende ?? '', zeit(a.zugesagtAm), zeit(a.erledigtAm),
    a.auftragswert === null ? '' : Number(a.auftragswert).toFixed(2),
    a.vermittlungsgebuehr === null ? '' : Number(a.vermittlungsgebuehr).toFixed(2),
    a.beanstandet ? (a.geklaert ? t('auswertung.geklaert') : t('auswertung.offen')) : ''
  ]);
  const text = [kopf, ...zeilen].map((zeile) => zeile.map(zelle).join(';')).join('\r\n');
  // Mit Byte-Order-Mark, damit Tabellenprogramme die Umlaute richtig anzeigen
  const datei = new Blob(['﻿', text], { type: 'text/csv;charset=utf-8' });
  const link = document.createElement('a');
  link.href = URL.createObjectURL(datei);
  link.download = `auswertung-${b.zeitraum}-${b.von}.csv`;
  link.click();
  URL.revokeObjectURL(link.href);
}
</script>

<template>
  <h1 class="text-3xl">{{ titel }}</h1>
  <p class="mt-1 text-grau print:hidden">{{ t('auswertung.einleitung') }}</p>

  <form class="karte mt-5 flex flex-wrap items-end gap-4 print:hidden" @submit.prevent="erstellen">
    <div>
      <label for="zeitraum" class="etikett">{{ t('auswertung.zeitraum') }}</label>
      <select id="zeitraum" v-model="zeitraum" class="feld w-auto">
        <option value="tag">{{ t('auswertung.tag') }}</option>
        <option value="woche">{{ t('auswertung.woche') }}</option>
        <option value="monat">{{ t('auswertung.monat') }}</option>
      </select>
    </div>
    <div>
      <label for="datum" class="etikett">{{ t('auswertung.datum') }}</label>
      <input id="datum" v-model="datum" type="date" class="feld w-auto" required />
    </div>
    <div v-if="alleRegionen">
      <label for="region" class="etikett">{{ t('auswertung.region') }}</label>
      <select id="region" v-model="region" class="feld w-auto">
        <option value="">{{ t('auswertung.alleRegionen') }}</option>
        <option v-for="r in konto.regionen" :key="r.schluessel" :value="r.schluessel">{{ regionKurzname(r.name) }}</option>
      </select>
    </div>
    <button type="submit" class="knopf" :disabled="laeuft">
      <Ikone name="chart-column" :groesse="18" />{{ laeuft ? t('allgemein.laden') : t('auswertung.erstellen') }}
    </button>
  </form>

  <HinweisFeld v-if="fehler" art="fehler" :meldung="fehler" class="mt-4" />

  <section v-if="bericht" class="mt-8" aria-labelledby="bericht-titel" data-test="bericht">
    <div class="flex flex-wrap items-start justify-between gap-3">
      <div>
        <h2 id="bericht-titel" class="text-2xl">{{ bezeichnung }}</h2>
        <p class="mt-1 text-sm text-grau">
          {{ t('auswertung.erstelltAm', { zeit: zeit(bericht.erstelltAm) }) }}<template v-if="bericht.region"> · {{ t('auswertung.nurRegion', { region: regionKurzname(konto.regionen.find((r) => r.schluessel === bericht.region)?.name ?? bericht.region) }) }}</template>
        </p>
      </div>
      <div class="flex flex-wrap gap-3 print:hidden">
        <button type="button" class="knopf-leise" @click="csvHerunterladen"><Ikone name="download" :groesse="18" />{{ t('auswertung.csv') }}</button>
        <button type="button" class="knopf-leise" @click="drucken"><Ikone name="printer" :groesse="18" />{{ t('auswertung.drucken') }}</button>
      </div>
    </div>

    <ul class="mt-4 space-y-1.5" data-test="zusammenfassung">
      <li v-for="satz in saetze" :key="satz" class="flex gap-2"><Ikone name="check" :groesse="18" class="mt-0.5 shrink-0 text-tanne-hell" />{{ satz }}</li>
    </ul>

    <ul class="mt-5 grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-6" data-test="auswertung-zahlen">
      <li v-for="eintrag in zahlen" :key="eintrag.titel" class="rounded-2xl border border-[#eef1ec] bg-white px-4 py-3">
        <span class="block text-sm text-grau">{{ eintrag.titel }}</span>
        <b class="mt-1 block font-titel text-xl text-tanne">{{ eintrag.wert }}</b>
      </li>
    </ul>

    <template v-if="bericht.regionen.length">
      <h3 class="mt-8 text-xl">{{ t('auswertung.regionenTitel') }}</h3>
      <div class="mt-3 overflow-x-auto">
        <table class="w-full border-collapse text-sm" data-test="regionen">
          <thead>
            <tr class="border-b border-kiesel text-left text-grau">
              <th class="py-2 pr-4 font-medium">{{ t('auswertung.spalteRegion') }}</th>
              <th class="py-2 pr-4 text-right font-medium">{{ t('auswertung.neu') }}</th>
              <th class="py-2 pr-4 text-right font-medium">{{ t('auswertung.erledigt') }}</th>
              <th class="py-2 pr-4 text-right font-medium">{{ t('auswertung.spalteAuftragswert') }}</th>
              <th class="py-2 text-right font-medium">{{ t('auswertung.spalteGebuehr') }}</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="r in bericht.regionen" :key="r.region" class="border-b border-kiesel">
              <td class="py-2 pr-4">{{ regionKurzname(r.regionName) }}</td>
              <td class="py-2 pr-4 text-right">{{ r.neueAnfragen }}</td>
              <td class="py-2 pr-4 text-right">{{ r.erledigt }}</td>
              <td class="py-2 pr-4 text-right">{{ betrag(r.auftragsvolumen) }}</td>
              <td class="py-2 text-right">{{ betrag(r.vermittlungsgebuehren) }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </template>

    <h3 class="mt-8 text-xl">{{ t('auswertung.anbieterTitel') }}</h3>
    <p v-if="bericht.anbieter.length === 0" class="mt-2 text-grau">{{ t('auswertung.keineAnbieter') }}</p>
    <div v-else class="mt-3 overflow-x-auto">
      <table class="w-full border-collapse text-sm" data-test="anbieter">
        <thead>
          <tr class="border-b border-kiesel text-left text-grau">
            <th class="py-2 pr-4 font-medium">{{ t('auswertung.spalteHelfende') }}</th>
            <th v-if="alleRegionen" class="py-2 pr-4 font-medium">{{ t('auswertung.spalteRegion') }}</th>
            <th class="py-2 pr-4 text-right font-medium">{{ t('auswertung.erledigt') }}</th>
            <th class="py-2 pr-4 text-right font-medium">{{ t('auswertung.spalteAuftragswert') }}</th>
            <th class="py-2 pr-4 text-right font-medium">{{ t('auswertung.spalteGebuehr') }}</th>
            <th class="py-2 text-right font-medium">{{ t('auswertung.spalteBeanstandung') }}</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="a in bericht.anbieter" :key="`${a.name}-${a.regionName}`" class="border-b border-kiesel">
            <td class="py-2 pr-4">{{ a.name }}</td>
            <td v-if="alleRegionen" class="py-2 pr-4">{{ regionKurzname(a.regionName) }}</td>
            <td class="py-2 pr-4 text-right">{{ a.erledigt }}</td>
            <td class="py-2 pr-4 text-right">{{ betrag(a.auftragsvolumen) }}</td>
            <td class="py-2 pr-4 text-right">{{ betrag(a.vermittlungsgebuehren) }}</td>
            <td class="py-2 text-right">{{ a.beanstandet }}</td>
          </tr>
        </tbody>
      </table>
    </div>

    <h3 class="mt-8 text-xl">{{ t('auswertung.auftraegeTitel') }}</h3>
    <p v-if="bericht.auftraege.length === 0" class="mt-2 text-grau">{{ t('auswertung.keineAuftraege') }}</p>
    <div v-else class="mt-3 overflow-x-auto">
      <table class="w-full border-collapse text-sm" data-test="auftraege">
        <thead>
          <tr class="border-b border-kiesel text-left text-grau">
            <th v-if="alleRegionen" class="py-2 pr-4 font-medium">{{ t('auswertung.spalteRegion') }}</th>
            <th class="py-2 pr-4 font-medium">{{ t('auswertung.spalteErfasst') }}</th>
            <th class="py-2 pr-4 font-medium">{{ t('auswertung.spalteKategorie') }}</th>
            <th class="py-2 pr-4 font-medium">{{ t('auswertung.spalteOrt') }}</th>
            <th class="py-2 pr-4 font-medium">{{ t('auswertung.spalteStatus') }}</th>
            <th class="py-2 pr-4 font-medium">{{ t('auswertung.spalteHelfende') }}</th>
            <th class="py-2 pr-4 text-right font-medium">{{ t('auswertung.spalteAuftragswert') }}</th>
            <th class="py-2 pr-4 text-right font-medium">{{ t('auswertung.spalteGebuehr') }}</th>
            <th class="py-2 font-medium">{{ t('auswertung.spalteBeanstandung') }}</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="a in bericht.auftraege" :key="a.anfrageId" class="border-b border-kiesel" data-test="auftrag">
            <td v-if="alleRegionen" class="py-2 pr-4">{{ regionKurzname(a.regionName) }}</td>
            <td class="py-2 pr-4 whitespace-nowrap text-grau">{{ zeit(a.erstelltAm) }}</td>
            <td class="py-2 pr-4">{{ kategorie(a) }}</td>
            <td class="py-2 pr-4 whitespace-nowrap">{{ a.plz }} {{ a.ort }}</td>
            <td class="py-2 pr-4">{{ t(`status.${a.status}`) }}</td>
            <td class="py-2 pr-4">{{ a.helfende ?? '' }}</td>
            <td class="py-2 pr-4 text-right">{{ a.auftragswert === null ? '' : betrag(a.auftragswert) }}</td>
            <td class="py-2 pr-4 text-right">{{ a.vermittlungsgebuehr === null ? '' : betrag(a.vermittlungsgebuehr) }}</td>
            <td class="py-2">{{ a.beanstandet ? (a.geklaert ? t('auswertung.geklaert') : t('auswertung.offen')) : '' }}</td>
          </tr>
        </tbody>
      </table>
    </div>
    <p class="mt-3 text-xs text-grau">{{ t('auswertung.datenschutz') }}</p>
  </section>
</template>
