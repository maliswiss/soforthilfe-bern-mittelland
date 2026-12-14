<script setup>
/// Unbekannte Adresse: kurzer Hinweis statt stiller Weiterleitung, mit Weg zurück zur Startseite.
import { RouterLink } from 'vue-router';
import { useI18n } from 'vue-i18n';

const { t } = useI18n();
</script>

<template>
  <section class="karte max-w-2xl">
    <h1 class="text-3xl">{{ t('nichtGefunden.titel') }}</h1>
    <p class="mt-4 text-grau">{{ t('nichtGefunden.text') }}</p>
    <RouterLink :to="{ name: 'startseite' }" class="knopf mt-6 inline-flex">{{ t('nichtGefunden.startseite') }}</RouterLink>
  </section>
</template>
