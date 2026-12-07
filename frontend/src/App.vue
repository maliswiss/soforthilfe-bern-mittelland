<script setup>
import { computed, onBeforeUnmount, onMounted, watch } from 'vue';
import { useRoute, useRouter, RouterLink, RouterView } from 'vue-router';
import { useI18n } from 'vue-i18n';
import { notfallSupportTelefon, supportAdresse, supportTelefon } from './api/kontakt';
import { useKonto } from './stores/konto';
import { useHinweise } from './stores/hinweise';
import { sitzungAbgelaufen } from './api/klient';
import { echtzeitStarten, echtzeitBeenden } from './api/echtzeit';
import SprachUmschalter from './components/SprachUmschalter.vue';
import EchtzeitHinweise from './components/EchtzeitHinweise.vue';
import Ikone from './components/Ikone.vue';
import logo from './assets/bilder/logo.webp';
import { spracheName as nameDerSprache } from './i18n';

const konto = useKonto();
const hinweise = useHinweise();
const router = useRouter();
const route = useRoute();
const { t, locale } = useI18n();
konto.wiederherstellen();

const name = computed(() => konto.benutzer?.anzeigename ?? '');
const initialen = computed(() =>
  name.value
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((teil) => teil[0].toUpperCase())
    .join('')
);
const spracheName = computed(() => nameDerSprache(locale.value));

// Der Plattformbetrieb arbeitet regionsübergreifend und sieht in der Kopfzeile «Alle Regionen»
const regionAnzeige = computed(() => (konto.istPlattformbetrieb ? t('kopf.alleRegionen') : konto.regionName));

// Die Startseite hat ein eigenes Titelbild; alle übrigen Seiten liegen auf dem Bild der Wiese. Seiten mit eigener
// Gestaltung (meta.freieFlaeche) ordnen ihre Karten selbst an, die übrigen stehen auf einer Fläche aus Milchglas.
const startseite = computed(() => route.name === 'startseite');
const freieFlaeche = computed(() => Boolean(route.meta.freieFlaeche));

// Lehnt die Schnittstelle das Token ab, führt die Seite zur Anmeldung zurück und merkt sich das Ziel
function sitzungBeendet() {
  if (!konto.angemeldet) {
    return;
  }
  const ziel = route.fullPath;
  konto.abmelden();
  router.push({ name: 'anmeldung', query: { abgelaufen: '1', weiter: ziel } });
}

onMounted(() => {
  konto.regionenLaden();
  window.addEventListener(sitzungAbgelaufen, sitzungBeendet);
});

onBeforeUnmount(() => {
  window.removeEventListener(sitzungAbgelaufen, sitzungBeendet);
  echtzeitBeenden();
});

// Hinweise und Chat-Nachrichten in Echtzeit, solange eine Person angemeldet ist; ein neues Token verbindet neu.
watch(
  () => konto.token,
  (token) => {
    hinweise.leeren();
    if (token) {
      echtzeitStarten(token, {
        hinweis: (hinweis) => hinweise.empfangen(hinweis),
        nachricht: (nachricht) => hinweise.nachrichtEmpfangen(nachricht)
      });
    } else {
      echtzeitBeenden();
    }
  },
  { immediate: true }
);

// Titel des Browserfensters folgt der Region
watch(
  () => konto.regionName,
  (region) => {
    document.title = `Soforthilfe ${region}`;
  },
  { immediate: true }
);

function abmelden() {
  konto.abmelden();
  router.push({ name: 'startseite' });
}

const navLink = 'flex items-center gap-1.5 rounded-full px-3.5 py-2 font-semibold transition-colors hover:bg-white/80';
const navAktiv = 'bg-tanne-blass text-tanne';
</script>

<template>
  <div :class="startseite ? 'seite-start' : 'seite-innen'">
    <a href="#inhalt" class="sr-only focus:not-sr-only focus:block focus:bg-tanne focus:p-3 focus:text-white">
      {{ t('kopf.zumInhalt') }}
    </a>

    <div class="bg-notruf text-white print:hidden">
      <div class="mx-auto flex max-w-seite flex-wrap items-center justify-center gap-x-3 gap-y-1 px-4 py-2 text-sm sm:px-8">
        <span class="font-semibold">{{ t('kopf.notfall') }}</span>
        <span class="hidden sm:inline">{{ t('kopf.notfallText') }}</span>
        <a href="tel:144" class="inline-flex items-center gap-1.5 rounded-full bg-white/20 px-3.5 py-1 font-semibold hover:bg-white/30">
          <Ikone name="phone" :groesse="15" />{{ t('kopf.notfallAnrufen') }}
        </a>
      </div>
    </div>

    <header class="print:hidden">
      <div class="mx-auto flex max-w-seite flex-wrap items-center justify-between gap-x-3 gap-y-3 px-4 py-4 sm:px-8">
        <RouterLink :to="{ name: 'startseite' }" class="flex items-center gap-2.5">
          <img :src="logo" alt="" width="48" height="48" class="h-10 w-10 sm:h-12 sm:w-12 drop-shadow-[0_3px_6px_rgba(0,0,0,0.18)]" />
          <span class="leading-tight">
            <span class="block font-titel text-lg font-bold" :class="startseite ? 'text-tanne' : 'auf-foto'">{{ t('kopf.marke') }}</span>
            <span class="block text-sm" :class="startseite ? 'text-grau' : 'auf-foto'">{{ regionAnzeige }}</span>
          </span>
        </RouterLink>

        <nav
          class="order-3 flex w-full flex-wrap items-center gap-1 rounded-[22px] p-1.5 text-[15px] shadow-[0_2px_10px_rgba(19,59,51,0.08)] md:order-none md:w-auto"
          :class="startseite ? 'bg-white' : 'bg-white/60 backdrop-blur-xl'"
          :aria-label="t('kopf.navigation')"
        >
          <template v-if="konto.angemeldet">
            <RouterLink v-if="konto.istHelfende" :to="{ name: 'helfen' }" :class="navLink" :active-class="navAktiv">
              <Ikone name="hand-heart" :groesse="16" />{{ t('kopf.helfen') }}
            </RouterLink>
            <RouterLink v-if="konto.istHelfende" :to="{ name: 'helferprofil' }" :class="navLink" :active-class="navAktiv">
              <Ikone name="user-round" :groesse="16" />{{ t('kopf.helferprofil') }}
            </RouterLink>
            <RouterLink v-if="konto.istHilfesuchende" :to="{ name: 'meine-anfragen' }" :class="navLink" :active-class="navAktiv">
              <Ikone name="list-checks" :groesse="16" />{{ t('kopf.meineAnfragen') }}
            </RouterLink>
            <RouterLink v-if="konto.istKoordination" :to="{ name: 'koordination' }" :class="navLink" :active-class="navAktiv">
              <Ikone name="users" :groesse="16" />{{ t('kopf.koordination') }}
            </RouterLink>
            <RouterLink v-if="konto.istKoordination || konto.istPlattformbetrieb" :to="{ name: 'auswertung' }" :class="navLink" :active-class="navAktiv">
              <Ikone name="chart-column" :groesse="16" />{{ t('kopf.auswertung') }}
            </RouterLink>
            <RouterLink v-if="konto.istPlattformbetrieb || konto.istMandantenadministration" :to="{ name: 'konten' }" :class="navLink" :active-class="navAktiv">
              <Ikone name="user-cog" :groesse="16" />{{ t('kopf.konten') }}
            </RouterLink>
            <RouterLink v-if="konto.istPlattformbetrieb" :to="{ name: 'regionen' }" :class="navLink" :active-class="navAktiv">
              <Ikone name="map" :groesse="16" />{{ t('kopf.regionen') }}
            </RouterLink>
            <RouterLink v-if="konto.istPlattformbetrieb" :to="{ name: 'sprachen' }" :class="navLink" :active-class="navAktiv">
              <Ikone name="languages" :groesse="16" />{{ t('kopf.sprachen') }}
            </RouterLink>
          </template>
          <RouterLink :to="{ name: 'ablauf' }" :class="navLink" :active-class="navAktiv">
            <Ikone name="info" :groesse="16" />{{ t('kopf.ablauf') }}
          </RouterLink>
          <RouterLink
            v-if="!konto.angemeldet"
            :to="{ name: 'registrierung', query: { konto: 'helfende' } }"
            :class="navLink"
          >
            <Ikone name="hand-heart" :groesse="16" />{{ t('kopf.fuerHelfende') }}
          </RouterLink>
        </nav>

        <div class="order-2 flex flex-wrap items-center gap-2 sm:gap-3 md:order-none">
          <div class="rounded-full p-1" :class="startseite ? 'bg-white' : 'bg-white/60 backdrop-blur-xl'">
            <SprachUmschalter />
          </div>
          <template v-if="konto.angemeldet">
            <!-- Der eigene Name führt zu «Meine Daten»: Auskunft und Löschung des Kontos -->
            <RouterLink
              :to="{ name: 'meine-daten' }"
              class="flex items-center gap-2 rounded-full font-semibold underline-offset-4 hover:underline"
              :class="startseite ? 'text-tanne' : 'auf-foto'"
              :title="t('kopf.meineDaten')"
              data-test="meine-daten"
            >
              <span class="grid h-9 w-9 place-items-center rounded-full bg-white/90 text-sm font-bold text-tanne [text-shadow:none]" aria-hidden="true">
                {{ initialen }}
              </span>
              {{ name }}<span class="sr-only"> · {{ t('kopf.meineDaten') }}</span>
            </RouterLink>
            <button type="button" class="knopf-leise px-4 py-2 text-sm" @click="abmelden">
              <Ikone name="log-out" :groesse="16" />{{ t('kopf.abmelden') }}
            </button>
          </template>
          <RouterLink v-else :to="{ name: 'anmeldung' }" class="knopf px-4 py-2 text-sm sm:px-5 sm:py-2.5 sm:text-base">{{ t('kopf.anmelden') }}</RouterLink>
        </div>
      </div>
    </header>

    <main id="inhalt" class="mx-auto max-w-seite px-4 pb-8 sm:px-8" :class="startseite ? 'pt-4' : 'pt-6'">
      <RouterView v-if="startseite || freieFlaeche" />
      <div v-else class="flaeche glas rounded-[28px] p-5 sm:p-10">
        <RouterView />
      </div>
    </main>

    <!-- Startseite: ausführliche Fusszeile; übrige Seiten: schmale Fusszeile auf dem Foto -->
    <footer v-if="startseite" class="mt-16 bg-tanne text-[#cfe0d8] print:hidden">
      <div class="mx-auto max-w-seite px-4 pt-10 pb-6 sm:px-8">
        <div class="grid gap-8 text-sm sm:grid-cols-2 lg:grid-cols-[1.4fr_1fr_1fr_1fr]">
          <div>
            <h2 class="text-xl text-white">{{ t('kopf.marke') }}<span class="block text-base font-normal text-[#cfe0d8]">{{ regionAnzeige }}</span></h2>
            <p class="mt-2">{{ t('fuss.slogan') }}</p>
          </div>
          <!-- Support: Adresse und Nummern sind Platzhalter, bis ein Betrieb sie festlegt -->
          <div data-test="support">
            <h2 class="mb-2 text-base text-white">{{ t('fuss.problem') }}</h2>
            <p><a :href="`mailto:${supportAdresse}`" class="underline-offset-2 hover:underline">{{ supportAdresse }}</a></p>
            <p>{{ supportTelefon }}</p>
            <p>{{ t('fuss.servicezeiten') }}</p>
            <p class="mt-2"><b class="text-white">{{ t('fuss.notfallSupport') }}</b> {{ notfallSupportTelefon }}</p>
            <p class="text-xs">{{ t('fuss.notfallSupportHinweis') }}</p>
          </div>
          <div>
            <h2 class="mb-2 text-base text-white">{{ t('fuss.rechtliches') }}</h2>
            <p><RouterLink :to="{ name: 'impressum' }" class="underline-offset-2 hover:underline">{{ t('fuss.impressum') }}</RouterLink></p>
            <p><RouterLink :to="{ name: 'datenschutz' }" class="underline-offset-2 hover:underline">{{ t('fuss.datenschutz') }}</RouterLink></p>
            <p><RouterLink :to="{ name: 'nutzungsbedingungen' }" class="underline-offset-2 hover:underline">{{ t('fuss.agb') }}</RouterLink></p>
          </div>
          <div>
            <h2 class="mb-2 text-base text-white">{{ t('fuss.region') }}</h2>
            <p>{{ regionAnzeige }}</p>
            <p>{{ t('fuss.sprache', { sprache: spracheName }) }}</p>
          </div>
        </div>
        <div class="mt-8 flex flex-wrap justify-between gap-3 border-t border-white/15 pt-4 text-xs">
          <RouterLink :to="{ name: 'impressum', hash: '#quellen' }" class="underline-offset-2 hover:underline">{{ t('fuss.quellen') }}</RouterLink>
          <span>{{ t('fuss.notruf') }}</span>
        </div>
      </div>
    </footer>

    <footer v-else class="mt-14 bg-linear-to-b from-transparent to-[rgba(12,38,32,0.6)] text-sm text-[#eef3ef] print:hidden">
      <div class="mx-auto flex max-w-seite flex-wrap items-center justify-between gap-3 px-4 py-5 sm:px-8">
        <span><b class="font-titel text-white">{{ t('kopf.marke') }}</b> · {{ regionAnzeige }} · {{ t('fuss.sprache', { sprache: spracheName }) }}</span>
        <span class="flex flex-wrap gap-x-3">
          <RouterLink :to="{ name: 'impressum' }" class="hover:underline">{{ t('fuss.impressum') }}</RouterLink><span aria-hidden="true">|</span>
          <RouterLink :to="{ name: 'datenschutz' }" class="hover:underline">{{ t('fuss.datenschutzKurz') }}</RouterLink><span aria-hidden="true">|</span>
          <RouterLink :to="{ name: 'nutzungsbedingungen' }" class="hover:underline">{{ t('fuss.agbKurz') }}</RouterLink><span aria-hidden="true">|</span>
          <span>{{ t('fuss.servicezeitenKurz') }}</span>
        </span>
        <span class="flex items-center gap-1.5"><Ikone name="shield-check" :groesse="16" />{{ t('fuss.sicher') }}</span>
        <span class="w-full text-xs text-[#d5e2db]">{{ t('fuss.notruf') }}</span>
      </div>
    </footer>

    <EchtzeitHinweise v-if="konto.angemeldet" />
  </div>
</template>
