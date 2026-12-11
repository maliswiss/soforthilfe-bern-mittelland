<script setup>
/// Impressum mit Betreiberin, Kontakt, Rolle der Plattform, Haftung sowie Quellen und Lizenzen der verwendeten Daten,
/// Bilder und Ikonen. Adresse, Telefonnummern und Support-Adresse sind Platzhalter, solange kein Betrieb läuft.
import { useI18n } from 'vue-i18n';
import { notfallSupportTelefon, supportAdresse, supportTelefon } from '../api/kontakt';

const { t } = useI18n();
const quellen = ['ortsdaten', 'foto', 'fotoEigen', 'kategorieIkonen', 'ikonen', 'code'];
</script>

<template>
  <article class="max-w-lesen-breit">
    <h1 class="text-3xl">{{ t('impressum.titel') }}</h1>

    <h2 class="mt-6 text-xl">{{ t('impressum.betreiberTitel') }}</h2>
    <p class="mt-2">{{ t('impressum.betreiber') }}<br />{{ t('impressum.adresse') }}</p>

    <h2 class="mt-6 text-xl">{{ t('impressum.kontaktTitel') }}</h2>
    <p class="mt-2">
      <a :href="`mailto:${supportAdresse}`" class="underline underline-offset-2">{{ supportAdresse }}</a><br />
      {{ supportTelefon }} · {{ t('fuss.servicezeiten') }}<br />
      {{ t('fuss.notfallSupport') }} {{ notfallSupportTelefon }} – {{ t('fuss.notfallSupportHinweis') }}
    </p>
    <p class="mt-2 text-sm text-grau" data-test="platzhalter">{{ t('impressum.platzhalter') }}</p>

    <h2 class="mt-6 text-xl">{{ t('impressum.rolleTitel') }}</h2>
    <p class="mt-2">{{ t('impressum.rolle') }}</p>
    <p class="mt-2 font-semibold text-notruf">{{ t('impressum.notfall') }}</p>

    <h2 class="mt-6 text-xl">{{ t('impressum.haftungTitel') }}</h2>
    <p class="mt-2">{{ t('impressum.haftung') }}</p>

    <h2 id="quellen" class="mt-6 scroll-mt-6 text-xl">{{ t('impressum.quellenTitel') }}</h2>
    <ul class="mt-2 list-disc space-y-1 pl-5" data-test="quellen">
      <li v-for="quelle in quellen" :key="quelle">{{ t(`impressum.quelle.${quelle}`) }}</li>
    </ul>
  </article>
</template>
