<script setup>
/// Status einer Anfrage als Marke (Zahlenwert der Schnittstelle, Text aus den Sprachdateien).
import { computed } from 'vue';
import { useI18n } from 'vue-i18n';

const props = defineProps({
  wert: { type: Number, required: true }
});

const { t, te } = useI18n();

// offen und mit Vorschlägen: in Arbeit; angenommen und unterwegs: erfolgreich; Abbruch und Notfall: rot
const farbe = computed(() => {
  if (props.wert === 3 || props.wert === 4) {
    return 'bg-erfolg-blass text-erfolg';
  }
  if (props.wert === 6 || props.wert === 7) {
    return 'bg-[#fbedee] text-notruf';
  }
  if (props.wert === 5) {
    return 'bg-[#f1f3f0] text-grau';
  }
  return 'bg-warten-blass text-warten';
});
</script>

<template>
  <span class="chip text-xs sm:text-sm" :class="farbe">
    {{ te(`status.${wert}`) ? t(`status.${wert}`) : t('allgemein.unbekannt') }}
  </span>
</template>
