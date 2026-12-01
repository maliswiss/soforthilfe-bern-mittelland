<script setup>
/// Umschalter der Sprache in der Kopfzeile. Zeigt die mitgelieferten und die aktiven importierten Sprachen
/// als Kurzzeichen.
import { useI18n } from 'vue-i18n';
import { sprachen, spracheSetzen } from '../i18n';

const { t, locale } = useI18n();
</script>

<template>
  <div class="flex items-center gap-0.5 text-sm" role="group" :aria-label="t('kopf.sprache')">
    <button
      v-for="eintrag in sprachen"
      :key="eintrag.code"
      type="button"
      class="rounded-full px-2.5 py-1 font-semibold"
      :class="eintrag.code === locale
        ? 'bg-tanne text-white'
        : 'text-tanne hover:bg-tanne-blass'"
      :lang="eintrag.code"
      :title="eintrag.name"
      :aria-pressed="eintrag.code === locale"
      @click="spracheSetzen(eintrag.code)"
    >
      {{ eintrag.code }}
    </button>
  </div>
</template>
