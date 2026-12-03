<script setup>
/// Sterne einer Bewertung: zum Lesen als Bild mit Text für Bildschirmleser, zum Wählen als Gruppe von Optionsfeldern
/// (1 bis 5). Mit der Tastatur wechseln die Pfeiltasten die Wahl, wie bei jedem Optionsfeld.
import { ref } from 'vue';
import { useI18n } from 'vue-i18n';
import Ikone from './Ikone.vue';

const props = defineProps({
  modelValue: { type: Number, default: null },
  // Ohne «waehlbar» zeigt die Komponente nur die Sterne an.
  waehlbar: { type: Boolean, default: false },
  name: { type: String, default: 'sterne' },
  groesse: { type: Number, default: 22 }
});
const emit = defineEmits(['update:modelValue']);
const { t } = useI18n();

// Beim Zeigen mit der Maus die Sterne bis zur Maus hervorheben
const vorschau = ref(null);
const voll = (stern) => stern <= (vorschau.value ?? props.modelValue ?? 0);
const bezeichnung = (sterne) => t('abschluss.sterneVon5', { sterne }, sterne);
</script>

<template>
  <span
    v-if="!waehlbar"
    class="inline-flex items-center gap-0.5 text-[#c98a12]"
    role="img"
    :aria-label="bezeichnung(modelValue ?? 0)"
    data-test="sterne"
  >
    <Ikone v-for="stern in 5" :key="stern" name="star" :groesse="groesse" :gefuellt="voll(stern)" />
  </span>

  <div v-else class="flex items-center gap-1" @mouseleave="vorschau = null">
    <!-- Das Optionsfeld liegt unsichtbar über dem Stern: Klick, Tastatur und Bildschirmleser treffen dasselbe Feld -->
    <label
      v-for="stern in 5"
      :key="stern"
      class="relative cursor-pointer rounded-md p-0.5 text-[#c98a12] has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-tanne"
      @mouseenter="vorschau = stern"
    >
      <input
        type="radio"
        class="absolute inset-0 m-0 h-full w-full cursor-pointer appearance-none opacity-0"
        :name="name"
        :value="stern"
        :checked="modelValue === stern"
        :aria-label="bezeichnung(stern)"
        @change="emit('update:modelValue', stern)"
      />
      <Ikone name="star" :groesse="groesse" :gefuellt="voll(stern)" />
    </label>
  </div>
</template>
