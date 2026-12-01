<script setup>
/// Dringlichkeit einer Anfrage; «hoch» erscheint in der Farbe für dringende Fälle.
import { useI18n } from 'vue-i18n';
import Ikone from './Ikone.vue';

defineProps({
  wert: { type: Number, required: true }
});

const { t } = useI18n();
</script>

<template>
  <span class="chip text-xs sm:text-sm" :class="wert === 2 ? 'bg-[#fbeee6] text-rost' : 'bg-tanne-blass text-tanne'">
    <Ikone :name="wert === 2 ? 'zap' : 'gauge'" :groesse="14" />
    {{ t('prioritaet.marke', { stufe: t(`prioritaet.${wert}`) }) }}
  </span>
</template>
