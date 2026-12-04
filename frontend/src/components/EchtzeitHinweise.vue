<script setup>
/// Eingeblendete Hinweise in Echtzeit, unten rechts. Titel und Text kommen aus den Sprachdateien nach der Art des
/// Hinweises; der Link führt zur Seite, auf der die Person weiterarbeitet.
import { RouterLink } from 'vue-router';
import { useI18n } from 'vue-i18n';
import { useHinweise } from '../stores/hinweise';
import { useKonto } from '../stores/konto';
import Ikone from './Ikone.vue';

const { t, te } = useI18n();
const hinweise = useHinweise();
const konto = useKonto();

// Die Koordination erhält «an-koordination» und «beanstandet» mit eigenem Text und dem Ziel «Koordination».
const fuerKoordination = ['an-koordination', 'beanstandet'];
const schluessel = (art) => (fuerKoordination.includes(art) && konto.istKoordination ? `${art}-koordination` : art);
const titel = (art) => (te(`echtzeit.${schluessel(art)}.titel`) ? t(`echtzeit.${schluessel(art)}.titel`) : t('echtzeit.unbekannt'));
const text = (art) => (te(`echtzeit.${schluessel(art)}.text`) ? t(`echtzeit.${schluessel(art)}.text`) : '');

const ikone = {
  'neue-anfrage': 'bell-ring',
  zugesagt: 'circle-check',
  abgesagt: 'x',
  'nicht-mehr-offen': 'user-round-check',
  'suche-erweitert': 'radar',
  erinnerung: 'clock',
  'an-koordination': 'users',
  unterwegs: 'car',
  nachricht: 'message-circle',
  abgebrochen: 'x',
  erledigt: 'circle-check',
  beanstandet: 'flag',
  bewertet: 'star'
};

function ziel(hinweis) {
  if (konto.istKoordination) {
    return { name: 'koordination' };
  }
  // Nachrichten: Helfende arbeiten in «Helfen», Anfragende auf der Seite der Anfrage
  if (['neue-anfrage', 'nicht-mehr-offen', 'abgebrochen', 'beanstandet', 'bewertet'].includes(hinweis.art) || (hinweis.art === 'nachricht' && konto.istHelfende)) {
    return { name: 'helfen' };
  }
  return { name: 'anfrage', params: { id: hinweis.anfrageId } };
}
</script>

<template>
  <div
    class="pointer-events-none fixed inset-x-4 bottom-4 z-50 flex flex-col gap-3 sm:inset-x-auto sm:right-6 sm:bottom-6 sm:w-96 print:hidden"
    aria-live="polite"
  >
    <div
      v-for="hinweis in hinweise.sichtbar"
      :key="hinweis.nummer"
      class="pointer-events-auto flex gap-3 rounded-2xl border-l-[5px] border-tanne-hell bg-white px-4 py-3.5 shadow-[0_14px_40px_rgba(19,59,51,0.22)]"
      data-test="echtzeit-hinweis"
    >
      <span class="grid h-9 w-9 shrink-0 place-items-center rounded-full bg-tanne-blass text-tanne-hell">
        <Ikone :name="ikone[hinweis.art] ?? 'bell'" :groesse="18" />
      </span>
      <div class="min-w-0 flex-1">
        <p class="font-titel font-semibold text-tanne">{{ titel(hinweis.art) }}</p>
        <p class="text-sm text-tinte">{{ text(hinweis.art) }}</p>
        <RouterLink :to="ziel(hinweis)" class="mt-1 inline-block text-sm font-semibold text-tanne-hell underline underline-offset-2" @click="hinweise.schliessen(hinweis.nummer)">
          {{ t('echtzeit.ansehen') }}
        </RouterLink>
      </div>
      <button type="button" class="self-start text-grau hover:text-tanne" :aria-label="t('echtzeit.schliessen')" @click="hinweise.schliessen(hinweis.nummer)">
        <Ikone name="x" :groesse="18" />
      </button>
    </div>
  </div>
</template>
