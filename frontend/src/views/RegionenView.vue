<script setup>
/// Regionen verwalten: Der Plattformbetrieb legt neue Regionen mit ihren Gemeinden an und schaltet Regionen ein oder
/// aus, ohne Deployment. Eine ausgeschaltete Region nimmt keine Registrierungen und Anmeldungen an; ihre Daten
/// bleiben erhalten.
import { onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { RouterLink } from 'vue-router';
import { holen, senden } from '../api/klient';
import { useKonto, regionKurzname } from '../stores/konto';
import HinweisFeld from '../components/HinweisFeld.vue';
import Ikone from '../components/Ikone.vue';

const konto = useKonto();
const { t } = useI18n();

const regionen = ref([]);
const geladen = ref(false);
const meldung = ref('');
const fehler = ref('');
const laeuft = ref(null);
const neu = ref({ schluessel: '', name: '', gemeinden: '' });

async function laden() {
  try {
    regionen.value = await holen('/mandanten/verwaltung', konto.token);
  } catch (problem) {
    fehler.value = problem.message;
  } finally {
    geladen.value = true;
  }
}

onMounted(laden);

async function ausfuehren(kennung, schritt) {
  meldung.value = '';
  fehler.value = '';
  laeuft.value = kennung;
  try {
    meldung.value = await schritt();
    await Promise.all([laden(), konto.regionenLaden()]);
  } catch (problem) {
    fehler.value = problem.message;
  } finally {
    laeuft.value = null;
  }
}

// BFS-Gemeindenummern, getrennt durch Komma, Leerzeichen oder Zeilenumbruch
function gemeindenLesen(text) {
  const teile = text.split(/[\s,;]+/).filter(Boolean);
  return teile.every((teil) => /^\d{1,4}$/.test(teil) && Number(teil) > 0) ? teile.map(Number) : null;
}

function anlegen() {
  const schluessel = neu.value.schluessel.trim().toLowerCase();
  const gemeinden = gemeindenLesen(neu.value.gemeinden);
  if (!/^[a-z0-9]+(-[a-z0-9]+)*$/.test(schluessel) || schluessel.length < 2) {
    fehler.value = t('regionen.fehlerSchluessel');
    return;
  }
  if (neu.value.name.trim().length < 2) {
    fehler.value = t('regionen.fehlerName');
    return;
  }
  if (gemeinden === null) {
    fehler.value = t('regionen.fehlerGemeinden');
    return;
  }
  return ausfuehren('neu', async () => {
    await senden('/mandanten', { schluessel, name: neu.value.name.trim(), gemeinden }, konto.token);
    const name = neu.value.name.trim();
    neu.value = { schluessel: '', name: '', gemeinden: '' };
    return t('regionen.angelegt', { name });
  });
}

const umschalten = (region) =>
  ausfuehren(region.kennung, async () => {
    await senden(`/mandanten/${region.kennung}/aktiv`, { aktiv: !region.aktiv }, konto.token, 'PUT');
    return region.aktiv
      ? t('regionen.ausgeschaltet', { name: regionKurzname(region.name) })
      : t('regionen.eingeschaltet', { name: regionKurzname(region.name) });
  });

// Zähler einer Region mit Einzahl und Mehrzahl, zum Beispiel «1 Helferprofil · 9 Anfragen»
function zahlen(region) {
  return [
    t('regionen.anzahlGemeinden', { anzahl: region.anzahlGemeinden }, region.anzahlGemeinden),
    t('regionen.anzahlKonten', { anzahl: region.anzahlKonten }, region.anzahlKonten),
    t('regionen.anzahlProfile', { anzahl: region.anzahlHelferprofile }, region.anzahlHelferprofile),
    t('regionen.anzahlAnfragen', { anzahl: region.anzahlAnfragen }, region.anzahlAnfragen),
  ].join(' · ');
}
</script>

<template>
  <h1 class="text-3xl">{{ t('regionen.titel') }}</h1>
  <p class="mt-1 max-w-lesen text-grau">{{ t('regionen.einleitung') }}</p>
  <p class="mt-1 text-sm">
    <RouterLink :to="{ name: 'sprachen' }" class="underline underline-offset-2">{{ t('regionen.zuSprachen') }}</RouterLink>
  </p>

  <HinweisFeld v-if="meldung" :meldung="meldung" class="mt-4" />
  <HinweisFeld v-if="fehler" art="fehler" :meldung="fehler" class="mt-4" />

  <section class="mt-6" aria-labelledby="regionen-liste">
    <h2 id="regionen-liste" class="text-2xl">{{ t('regionen.liste') }}</h2>
    <p v-if="!geladen" class="mt-3 text-grau">{{ t('allgemein.laden') }}</p>
    <ul class="mt-3 space-y-3">
      <li v-for="region in regionen" :key="region.kennung" class="karte" data-test="region">
        <div class="flex flex-wrap items-start justify-between gap-3">
          <div>
            <h3 class="text-xl">{{ regionKurzname(region.name) }}</h3>
            <p class="mt-1 text-sm text-grau">
              <code>{{ region.kennung }}</code> ·
              {{ zahlen(region) }}
            </p>
          </div>
          <span class="chip text-xs sm:text-sm" :class="region.aktiv ? 'bg-erfolg-blass text-erfolg' : 'bg-[#f1f3f0] text-grau'">
            {{ region.aktiv ? t('regionen.aktiv') : t('regionen.inaktiv') }}
          </span>
        </div>
        <button type="button" class="knopf-leise mt-3" :disabled="laeuft !== null" @click="umschalten(region)">
          {{ region.aktiv ? t('regionen.ausschalten') : t('regionen.einschalten') }}
        </button>
      </li>
    </ul>
  </section>

  <section class="mt-8" aria-labelledby="regionen-neu">
    <h2 id="regionen-neu" class="text-2xl">{{ t('regionen.neuTitel') }}</h2>
    <form class="karte mt-3 max-w-2xl space-y-4" novalidate @submit.prevent="anlegen">
      <div>
        <label for="region-schluessel" class="etikett">{{ t('regionen.schluessel') }}</label>
        <input id="region-schluessel" v-model="neu.schluessel" class="feld" maxlength="50" autocomplete="off" aria-describedby="region-schluessel-hinweis" />
        <p id="region-schluessel-hinweis" class="mt-1 text-xs text-grau">{{ t('regionen.schluesselHinweis') }}</p>
      </div>
      <div>
        <label for="region-name" class="etikett">{{ t('regionen.name') }}</label>
        <input id="region-name" v-model="neu.name" class="feld" maxlength="100" autocomplete="off" />
      </div>
      <div>
        <label for="region-gemeinden" class="etikett">{{ t('regionen.gemeinden') }}</label>
        <textarea id="region-gemeinden" v-model="neu.gemeinden" class="feld" rows="3" aria-describedby="region-gemeinden-hinweis" />
        <p id="region-gemeinden-hinweis" class="mt-1 text-xs text-grau">{{ t('regionen.gemeindenHinweis') }}</p>
      </div>
      <button type="submit" class="knopf" :disabled="laeuft !== null">
        <Ikone name="map" :groesse="18" />{{ t('regionen.anlegen') }}
      </button>
    </form>
  </section>
</template>
