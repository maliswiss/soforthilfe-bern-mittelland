<script setup>
/// Datenschutz in Kürze: welche Grundsätze die Plattform heute umsetzt. Die ausführliche Datenschutzerklärung mit
/// Auskunft, Löschung und Aufbewahrungsfristen ergänzt diese Seite.
import { useI18n } from 'vue-i18n';
import { supportAdresse } from '../api/kontakt';

const { t } = useI18n();
const punkte = ['sparsam', 'kontakt', 'standort', 'befristung', 'auskunft', 'ausweis', 'protokoll', 'koordination', 'auswertung'];
</script>

<template>
  <article class="max-w-lesen">
    <h1 class="text-3xl">{{ t('datenschutz.titel') }}</h1>
    <p class="mt-2">{{ t('datenschutz.einleitung') }}</p>
    <ul class="mt-4 list-disc space-y-2 pl-5" data-test="datenschutz">
      <li v-for="punkt in punkte" :key="punkt">{{ t(`datenschutz.${punkt}`) }}</li>
    </ul>
    <p class="mt-4 text-sm text-grau">{{ t('datenschutz.ergaenzung') }}</p>
    <p class="mt-2">{{ t('datenschutz.fragen') }} <a :href="`mailto:${supportAdresse}`" class="underline underline-offset-2">{{ supportAdresse }}</a></p>
  </article>
</template>
