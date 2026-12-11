<script setup>
/// Nutzungsbedingungen in Kürze: was die Plattform leistet und was nicht, Preise, Vermittlungsgebühr, Beanstandung,
/// Bewertungen und Sperre.
import { useI18n } from 'vue-i18n';

const { t } = useI18n();
const punkte = ['vermittlung', 'notfall', 'preise', 'gebuehr', 'beanstandung', 'bewertungen', 'sperre', 'daten'];
</script>

<template>
  <article class="max-w-lesen-breit">
    <h1 class="text-3xl">{{ t('nutzung.titel') }}</h1>
    <p class="mt-2 text-grau">{{ t('nutzung.einleitung') }}</p>
    <ol class="mt-5 space-y-4" data-test="nutzungsbedingungen">
      <li v-for="(punkt, nummer) in punkte" :key="punkt" class="flex gap-3">
        <span class="grid h-8 w-8 shrink-0 place-items-center rounded-full bg-tanne-blass font-titel font-bold text-tanne">{{ nummer + 1 }}</span>
        <span>
          <b class="block font-titel text-tanne">{{ t(`nutzung.${punkt}Titel`) }}</b>
          <span class="mt-0.5 block">{{ t(`nutzung.${punkt}`) }}</span>
        </span>
      </li>
    </ol>
  </article>
</template>
