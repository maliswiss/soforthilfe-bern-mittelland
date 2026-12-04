<script setup>
/// Hinweis für Helfende, deren Profil die Koordination gesperrt hat, mit dem Grund der Sperre.
import { useI18n } from 'vue-i18n';
import Ikone from './Ikone.vue';

defineProps({
  grund: { type: String, default: '' }
});

const { t } = useI18n();
</script>

<template>
  <div class="karte flex gap-3 border-l-[5px] border-l-notruf" role="status" data-test="sperre">
    <span class="grid h-9 w-9 shrink-0 place-items-center rounded-full bg-[#fbedee] text-notruf">
      <Ikone name="lock" :groesse="18" />
    </span>
    <div>
      <h2 class="text-xl text-notruf">{{ t('sperre.titel') }}</h2>
      <p v-if="grund" class="mt-1">{{ t('sperre.grund', { grund }) }}</p>
      <p class="mt-1 text-grau">{{ t('sperre.text') }}</p>
    </div>
  </div>
</template>
