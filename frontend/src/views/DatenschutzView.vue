<script setup>
/// Datenschutzerklärung nach revDSG: oben die Grundsätze in Kürze, danach verantwortliche Stelle, bearbeitete Daten,
/// Zwecke, Empfänger, Speicherung im Browser, Aufbewahrungsfristen, Rechte und Schutzmassnahmen. Die Fristen kommen
/// von der Schnittstelle, damit die Seite immer die eingestellten Werte nennt.
import { computed, onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { holen } from '../api/klient';
import { supportAdresse } from '../api/kontakt';

const { t } = useI18n();
const punkte = ['sparsam', 'kontakt', 'standort', 'befristung', 'auskunft', 'ausweis', 'protokoll', 'koordination', 'auswertung'];

// Abschnitte vor und nach den Aufbewahrungsfristen; «punkte» erscheinen als Liste, «text» als Absatz
const abschnitteVorher = [
  { id: 'daten', punkte: ['konto', 'anfrage', 'helferprofil', 'nachweise', 'einsatz', 'protokoll'] },
  { id: 'zwecke', punkte: ['vermittlung', 'kontakt', 'benachrichtigung', 'abrechnung', 'klaerung', 'sicherheit'] },
  { id: 'freitext', text: true },
  { id: 'weitergabe', punkte: ['vorschau', 'vorZusage', 'gegenseite', 'koordination', 'mandant', 'betrieb'], nachsatz: true },
  { id: 'browser', text: true }
];
const abschnitteNachher = [
  { id: 'sicherheit', punkte: ['verbindung', 'passwort', 'trennung', 'bereinigung', 'tests'] },
  { id: 'aenderungen', text: true }
];
const rechte = ['auskunft', 'berichtigung', 'loeschung', 'fragen'];

// Aufbewahrungsfristen: ohne Verbindung bleibt die Tabelle weg, die übrigen Abschnitte stehen trotzdem. Die Werte
// werden bei jedem Sprachwechsel neu formatiert, darum als berechnete Liste.
const werte = ref(null);
const fristen = computed(() => {
  const f = werte.value;
  if (!f) {
    return null;
  }
  return [
    ['adresse', t('datenschutz.tage', { anzahl: f.adresseTage }, f.adresseTage)],
    ['inhalt', t('datenschutz.tage', { anzahl: f.inhaltTage }, f.inhaltTage)],
    ['nachweis', t('datenschutz.tage', { anzahl: f.nachweisTage }, f.nachweisTage)],
    ['protokoll', t('datenschutz.tage', { anzahl: f.protokollTage }, f.protokollTage)],
    ['abrechnung', t('datenschutz.jahre', { anzahl: f.abrechnungJahre }, f.abrechnungJahre)]
  ];
});
onMounted(async () => {
  try {
    werte.value = await holen('/aufbewahrung/fristen');
  } catch {
    werte.value = null;
  }
});
</script>

<template>
  <article class="max-w-lesen-breit" data-test="erklaerung">
    <h1 class="text-3xl">{{ t('datenschutz.titel') }}</h1>
    <p class="mt-1 text-sm text-grau" data-test="stand">{{ t('datenschutz.stand') }}</p>
    <p class="mt-3">{{ t('datenschutz.einleitung') }}</p>

    <section class="mt-6" aria-labelledby="kurz-titel">
      <h2 id="kurz-titel" class="text-2xl">{{ t('datenschutz.kurzTitel') }}</h2>
      <ul class="mt-3 list-disc space-y-2 pl-5" data-test="datenschutz">
        <li v-for="punkt in punkte" :key="punkt">{{ t(`datenschutz.${punkt}`) }}</li>
      </ul>
    </section>

    <section class="mt-6" aria-labelledby="abschnitt-verantwortlich" data-test="abschnitt-verantwortlich">
      <h2 id="abschnitt-verantwortlich" class="text-2xl">{{ t('datenschutz.abschnitte.verantwortlich.titel') }}</h2>
      <p class="mt-2">{{ t('datenschutz.abschnitte.verantwortlich.text', { betreiber: t('impressum.betreiber'), adresse: t('impressum.adresse') }) }}</p>
      <p class="mt-2">
        {{ t('datenschutz.abschnitte.verantwortlich.kontakt') }}
        <a :href="`mailto:${supportAdresse}`" class="underline underline-offset-2">{{ supportAdresse }}</a>
      </p>
      <p class="mt-2">
        <RouterLink :to="{ name: 'impressum' }" class="underline underline-offset-2">{{ t('datenschutz.abschnitte.verantwortlich.impressum') }}</RouterLink>
      </p>
    </section>

    <section v-for="abschnitt in abschnitteVorher" :key="abschnitt.id" class="mt-6"
      :aria-labelledby="`abschnitt-${abschnitt.id}`" :data-test="`abschnitt-${abschnitt.id}`">
      <h2 :id="`abschnitt-${abschnitt.id}`" class="text-2xl">{{ t(`datenschutz.abschnitte.${abschnitt.id}.titel`) }}</h2>
      <p v-if="abschnitt.text" class="mt-2">{{ t(`datenschutz.abschnitte.${abschnitt.id}.text`) }}</p>
      <ul v-if="abschnitt.punkte" class="mt-3 list-disc space-y-2 pl-5">
        <li v-for="punkt in abschnitt.punkte" :key="punkt">{{ t(`datenschutz.abschnitte.${abschnitt.id}.punkte.${punkt}`) }}</li>
      </ul>
      <p v-if="abschnitt.nachsatz" class="mt-3">{{ t(`datenschutz.abschnitte.${abschnitt.id}.nachsatz`) }}</p>
    </section>

    <section v-if="fristen" class="mt-6" aria-labelledby="fristen-titel">
      <h2 id="fristen-titel" class="text-2xl">{{ t('datenschutz.fristenTitel') }}</h2>
      <p class="mt-1">{{ t('datenschutz.fristenEinleitung') }}</p>
      <table class="mt-3 w-full border-collapse text-left text-[15px]" data-test="fristen">
        <thead>
          <tr class="border-b border-tanne/20">
            <th scope="col" class="py-2 pr-4 font-titel">{{ t('datenschutz.spalteDaten') }}</th>
            <th scope="col" class="py-2 font-titel whitespace-nowrap">{{ t('datenschutz.spalteFrist') }}</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="[art, frist] in fristen" :key="art" class="border-b border-tanne/10">
            <td class="py-2 pr-4">{{ t(`datenschutz.fristen.${art}`) }}</td>
            <td class="py-2 whitespace-nowrap">{{ frist }}</td>
          </tr>
        </tbody>
      </table>
    </section>

    <section class="mt-6" aria-labelledby="abschnitt-rechte" data-test="abschnitt-rechte">
      <h2 id="abschnitt-rechte" class="text-2xl">{{ t('datenschutz.abschnitte.rechte.titel') }}</h2>
      <ul class="mt-3 list-disc space-y-2 pl-5">
        <li v-for="punkt in rechte" :key="punkt">{{ t(`datenschutz.abschnitte.rechte.punkte.${punkt}`) }}</li>
      </ul>
      <p class="mt-3 flex flex-wrap gap-x-5 gap-y-1">
        <RouterLink :to="{ name: 'meine-daten' }" class="underline underline-offset-2">{{ t('datenschutz.abschnitte.rechte.meineDaten') }}</RouterLink>
        <a :href="`mailto:${supportAdresse}`" class="underline underline-offset-2">{{ supportAdresse }}</a>
      </p>
    </section>

    <section v-for="abschnitt in abschnitteNachher" :key="abschnitt.id" class="mt-6"
      :aria-labelledby="`abschnitt-${abschnitt.id}`" :data-test="`abschnitt-${abschnitt.id}`">
      <h2 :id="`abschnitt-${abschnitt.id}`" class="text-2xl">{{ t(`datenschutz.abschnitte.${abschnitt.id}.titel`) }}</h2>
      <p v-if="abschnitt.text" class="mt-2">{{ t(`datenschutz.abschnitte.${abschnitt.id}.text`) }}</p>
      <ul v-if="abschnitt.punkte" class="mt-3 list-disc space-y-2 pl-5">
        <li v-for="punkt in abschnitt.punkte" :key="punkt">{{ t(`datenschutz.abschnitte.${abschnitt.id}.punkte.${punkt}`) }}</li>
      </ul>
    </section>
  </article>
</template>
