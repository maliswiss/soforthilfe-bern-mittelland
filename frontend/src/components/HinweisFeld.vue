<script setup>
/// Hinweis oder Fehlermeldung als Kasten mit farbigem Rand. Nach einem Sprachwechsel verschwindet die Meldung, weil
/// ihr Text noch in der vorherigen Sprache steht; eine neue Meldung erscheint wieder.
import { ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';

const props = defineProps({
  art: { type: String, default: 'hinweis' },
  meldung: { type: String, required: true }
});

const { locale } = useI18n();
const veraltet = ref(false);
watch(locale, () => {
  veraltet.value = true;
});
watch(
  () => props.meldung,
  () => {
    veraltet.value = false;
  }
);
</script>

<template>
  <p
    v-if="meldung && !veraltet"
    class="border-l-4 px-4 py-3 text-sm"
    :class="art === 'fehler'
      ? 'border-notruf bg-white text-notruf'
      : 'border-tanne bg-tanne-blass text-tinte'"
    :role="art === 'fehler' ? 'alert' : 'status'"
  >
    {{ meldung }}
  </p>
</template>
