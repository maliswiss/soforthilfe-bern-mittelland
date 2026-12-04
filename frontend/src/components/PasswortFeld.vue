<script setup>
/// Passwortfeld mit Auge-Knopf: Ein Klick zeigt die Eingabe im Klartext, ein zweiter verbirgt sie wieder. Das hilft
/// besonders älteren Personen, Tippfehler zu sehen. Die Beschriftung des Knopfs nennt die Eingabe, nicht das Passwort,
/// damit das Feld über sein Etikett eindeutig bleibt.
import { ref } from 'vue';
import { useI18n } from 'vue-i18n';
import Ikone from './Ikone.vue';

defineProps({
  kennung: { type: String, required: true },
  autocomplete: { type: String, default: 'current-password' },
  minlength: { type: [Number, String], default: undefined }
});
const wert = defineModel({ type: String, default: '' });
const { t } = useI18n();
const sichtbar = ref(false);
</script>

<template>
  <div class="relative">
    <input
      :id="kennung"
      v-model="wert"
      :type="sichtbar ? 'text' : 'password'"
      class="feld pr-12"
      :autocomplete="autocomplete"
      :minlength="minlength"
      autocapitalize="off"
      spellcheck="false"
      required
    />
    <button
      type="button"
      class="absolute inset-y-0 right-0 grid w-12 place-items-center rounded-r-xl text-grau hover:text-tanne focus-visible:outline-2 focus-visible:outline-tanne"
      :aria-label="sichtbar ? t('passwort.verbergen') : t('passwort.anzeigen')"
      :aria-pressed="sichtbar"
      :aria-controls="kennung"
      data-test="passwort-auge"
      @click="sichtbar = !sichtbar"
    >
      <Ikone :name="sichtbar ? 'eye-off' : 'eye'" :groesse="20" />
    </button>
  </div>
</template>
