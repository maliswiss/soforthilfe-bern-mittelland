<script setup>
/// Datenschutz in Kürze: welche Grundsätze die Plattform heute umsetzt und wie lange sie welche Daten aufbewahrt. Die
/// Fristen kommen von der Schnittstelle, damit die Seite immer die eingestellten Werte nennt. Die ausführliche
/// Datenschutzerklärung ergänzt diese Seite.
import { onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { holen } from '../api/klient';
import { supportAdresse } from '../api/kontakt';

const { t } = useI18n();
const punkte = ['sparsam', 'kontakt', 'standort', 'befristung', 'auskunft', 'ausweis', 'protokoll', 'koordination', 'auswertung'];

// Aufbewahrungsfristen: ohne Verbindung bleibt die Tabelle weg, die Grundsätze stehen trotzdem
const fristen = ref(null);
onMounted(async () => {
  try {
    const f = await holen('/aufbewahrung/fristen');
    fristen.value = [
      ['adresse', t('datenschutz.tage', { anzahl: f.adresseTage }, f.adresseTage)],
      ['inhalt', t('datenschutz.tage', { anzahl: f.inhaltTage }, f.inhaltTage)],
      ['nachweis', t('datenschutz.tage', { anzahl: f.nachweisTage }, f.nachweisTage)],
      ['protokoll', t('datenschutz.tage', { anzahl: f.protokollTage }, f.protokollTage)],
      ['abrechnung', t('datenschutz.jahre', { anzahl: f.abrechnungJahre }, f.abrechnungJahre)]
    ];
  } catch {
    fristen.value = null;
  }
});
</script>

<template>
  <article class="max-w-lesen">
    <h1 class="text-3xl">{{ t('datenschutz.titel') }}</h1>
    <p class="mt-2">{{ t('datenschutz.einleitung') }}</p>
    <ul class="mt-4 list-disc space-y-2 pl-5" data-test="datenschutz">
      <li v-for="punkt in punkte" :key="punkt">{{ t(`datenschutz.${punkt}`) }}</li>
    </ul>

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

    <p class="mt-4 text-sm text-grau">{{ t('datenschutz.ergaenzung') }}</p>
    <p class="mt-2">{{ t('datenschutz.fragen') }} <a :href="`mailto:${supportAdresse}`" class="underline underline-offset-2">{{ supportAdresse }}</a></p>
  </article>
</template>
