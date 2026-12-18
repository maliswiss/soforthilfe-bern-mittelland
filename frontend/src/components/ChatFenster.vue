<script setup>
/// Chat je Anfrage zwischen der anfragenden und der zusagenden Person. Der Verlauf kommt über die Schnittstelle,
/// neue Nachrichten in Echtzeit; gesendet wird über die Schnittstelle. Texte erscheinen als Text, nie als HTML.
import { nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { holen, senden } from '../api/klient';
import { zeitpunkt } from '../i18n';
import { useKonto } from '../stores/konto';
import { useHinweise } from '../stores/hinweise';
import HinweisFeld from './HinweisFeld.vue';
import Ikone from './Ikone.vue';

const props = defineProps({
  anfrageId: { type: String, required: true },
  // Zwischen Zusage und Abschluss; danach bleibt der Verlauf lesbar
  schreibbar: { type: Boolean, default: false },
  // Name der anderen Seite, zum Beispiel der Betrieb; ohne Namen steht ihre Rolle
  gegenueber: { type: String, default: null }
});

const hoechstlaenge = 1000;
const { t } = useI18n();
const konto = useKonto();
const hinweise = useHinweise();

const nachrichten = ref([]);
const text = ref('');
const fehler = ref('');
const laeuft = ref(false);
const liste = ref(null);
const feldId = `chat-text-${props.anfrageId}`;

// Neue Nachricht nur einmal aufnehmen: die eigene kommt als Antwort und zusätzlich in Echtzeit
function aufnehmen(nachricht) {
  if (!nachrichten.value.some((n) => n.id === nachricht.id)) {
    nachrichten.value.push(nachricht);
    nachUnten();
  }
}

async function nachUnten() {
  await nextTick();
  if (liste.value) {
    liste.value.scrollTop = liste.value.scrollHeight;
  }
}

async function laden() {
  try {
    nachrichten.value = await holen(`/anfragen/${props.anfrageId}/nachrichten`, konto.token);
    nachUnten();
  } catch (problem) {
    fehler.value = problem.message;
  }
}

async function abschicken() {
  if (!text.value.trim() || laeuft.value) {
    return;
  }
  fehler.value = '';
  laeuft.value = true;
  try {
    aufnehmen(await senden(`/anfragen/${props.anfrageId}/nachrichten`, { text: text.value }, konto.token));
    text.value = '';
  } catch (problem) {
    fehler.value = problem.message;
  } finally {
    laeuft.value = false;
  }
}

// Enter sendet, Umschalt+Enter beginnt eine neue Zeile
function taste(ereignis) {
  if (ereignis.key === 'Enter' && !ereignis.shiftKey && !ereignis.isComposing) {
    ereignis.preventDefault();
    abschicken();
  }
}

const absender = (nachricht) =>
  nachricht.eigene ? t('chat.sie') : (props.gegenueber ?? t(`chat.seite.${nachricht.seite}`));
const zeit = zeitpunkt;

watch(
  () => hinweise.letzteNachricht,
  (nachricht) => {
    if (nachricht?.anfrageId === props.anfrageId) {
      aufnehmen(nachricht);
    }
  }
);

onMounted(() => {
  hinweise.chatOeffnen(props.anfrageId);
  laden();
});

onBeforeUnmount(() => hinweise.chatSchliessen(props.anfrageId));
</script>

<template>
  <section class="karte p-0" :aria-labelledby="`${feldId}-titel`" data-test="chat">
    <h2 :id="`${feldId}-titel`" class="flex items-center gap-2 border-b border-tanne/10 px-5 py-3.5 text-lg">
      <Ikone name="message-circle" :groesse="19" />{{ t('chat.titel') }}
    </h2>

    <ol ref="liste" class="max-h-80 space-y-3 overflow-y-auto px-5 py-4" role="log" aria-live="polite" data-test="chat-verlauf">
      <li v-if="nachrichten.length === 0" class="text-sm text-grau">{{ schreibbar ? t('chat.leer') : t('chat.leerGeschlossen') }}</li>
      <li
        v-for="nachricht in nachrichten"
        :key="nachricht.id"
        class="flex flex-col"
        :class="nachricht.eigene ? 'items-end' : 'items-start'"
        data-test="chat-nachricht"
      >
        <span class="mb-0.5 text-xs text-grau">{{ absender(nachricht) }} · {{ zeit(nachricht.gesendetAm) }}</span>
        <p
          class="max-w-[85%] rounded-2xl px-3.5 py-2 text-[15px] break-words whitespace-pre-line"
          :class="nachricht.eigene ? 'rounded-br-md bg-tanne text-white' : 'rounded-bl-md border border-kiesel bg-white text-tinte'"
        >{{ nachricht.text }}</p>
      </li>
    </ol>

    <HinweisFeld v-if="fehler" art="fehler" :meldung="fehler" class="mx-5 mb-3 rounded-xl" />

    <form v-if="schreibbar" class="border-t border-tanne/10 px-5 py-3.5" @submit.prevent="abschicken">
      <label :for="feldId" class="sr-only">{{ t('chat.eingabe') }}</label>
      <div class="flex items-end gap-2.5">
        <textarea
          :id="feldId"
          v-model="text"
          rows="2"
          :maxlength="hoechstlaenge"
          class="feld resize-none"
          :placeholder="t('chat.platzhalter')"
          @keydown="taste"
        ></textarea>
        <button type="submit" class="knopf px-4" :disabled="laeuft || !text.trim()" :aria-label="t('chat.senden')">
          <Ikone name="send" :groesse="18" />
        </button>
      </div>
      <p class="mt-1 text-right text-xs text-grau">{{ t('chat.zeichen', { anzahl: text.length, hoechstens: hoechstlaenge }) }}</p>
    </form>
    <p v-else class="border-t border-tanne/10 px-5 py-3 text-sm text-grau">{{ t('chat.geschlossen') }}</p>
  </section>
</template>
