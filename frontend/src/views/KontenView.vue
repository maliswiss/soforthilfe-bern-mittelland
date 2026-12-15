<script setup>
/// Konten und Rollen: Die Mandantenadministration bestimmt die Rollen ihrer Region, der Plattformbetrieb die aller
/// Regionen. Der Plattformbetrieb selbst wird nie vergeben, und die eigene Rolle bleibt unverändert. Jede Änderung
/// steht im Protokoll.
import { computed, onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { holen, senden } from '../api/klient';
import { useKonto, regionKurzname } from '../stores/konto';
import HinweisFeld from '../components/HinweisFeld.vue';
import Ikone from '../components/Ikone.vue';

const konto = useKonto();
const { t } = useI18n();

const vergebbar = ['Hilfesuchende', 'Helfende', 'Koordination', 'Mandantenadministration'];
const hoechstens = 50;

const konten = ref([]);
const geladen = ref(false);
const suche = ref('');
const region = ref('');
const rolle = ref('');
const meldung = ref('');
const fehler = ref('');
const laeuft = ref(null);

// Geplante Änderung, die noch bestätigt wird: { konto, rolle }
const aenderung = ref(null);

const alleRegionen = computed(() => konto.istPlattformbetrieb);
const titel = computed(() =>
  alleRegionen.value ? t('konten.titelAlle') : t('konten.titel', { region: konto.regionName })
);
const regionen = computed(() =>
  [...new Map(konten.value.filter((k) => k.region).map((k) => [k.region, k.regionName])).entries()]
    .map(([schluessel, name]) => ({ schluessel, name: regionKurzname(name) }))
    .sort((a, b) => a.name.localeCompare(b.name))
);

const gefunden = computed(() => {
  const begriff = suche.value.trim().toLowerCase();
  return konten.value.filter((k) =>
    (!begriff || `${k.anzeigename} ${k.eMail}`.toLowerCase().includes(begriff))
    && (!region.value || k.region === region.value)
    && (!rolle.value || k.rolle === rolle.value));
});
const sichtbar = computed(() => gefunden.value.slice(0, hoechstens));

async function laden() {
  try {
    konten.value = await holen('/konten', konto.token);
  } catch (problem) {
    fehler.value = problem.message;
  } finally {
    geladen.value = true;
  }
}

onMounted(laden);

// Konten ohne Region (Plattformbetrieb) und das eigene Konto lassen sich nicht ändern
const aenderbar = (eintrag) => Boolean(eintrag.region) && eintrag.id !== konto.benutzer?.id;

function waehlen(eintrag, neueRolle) {
  meldung.value = '';
  fehler.value = '';
  aenderung.value = neueRolle === eintrag.rolle ? null : { konto: eintrag, rolle: neueRolle };
}

async function bestaetigen() {
  const { konto: ziel, rolle: neueRolle } = aenderung.value;
  laeuft.value = ziel.id;
  try {
    await senden(`/konten/${ziel.id}/rolle`, { rolle: neueRolle }, konto.token, 'PUT');
    meldung.value = t('konten.geaendert', { name: ziel.anzeigename, rolle: t(`rollen.${neueRolle}`) });
    aenderung.value = null;
    await laden();
  } catch (problem) {
    fehler.value = problem.message;
  } finally {
    laeuft.value = null;
  }
}
</script>

<template>
  <h1 class="text-3xl">{{ titel }}</h1>
  <p class="mt-1 max-w-lesen text-grau">{{ alleRegionen ? t('konten.einleitungAlle') : t('konten.einleitung') }}</p>

  <div class="karte mt-5 grid gap-4 sm:grid-cols-3">
    <div>
      <label for="kontosuche" class="etikett">{{ t('konten.suchen') }}</label>
      <input id="kontosuche" v-model="suche" type="search" class="feld" autocomplete="off" />
    </div>
    <div v-if="alleRegionen">
      <label for="kontoregion" class="etikett">{{ t('auswertung.region') }}</label>
      <select id="kontoregion" v-model="region" class="feld">
        <option value="">{{ t('auswertung.alleRegionen') }}</option>
        <option v-for="r in regionen" :key="r.schluessel" :value="r.schluessel">{{ r.name }}</option>
      </select>
    </div>
    <div>
      <label for="kontorolle" class="etikett">{{ t('konten.rolle') }}</label>
      <select id="kontorolle" v-model="rolle" class="feld">
        <option value="">{{ t('konten.alleRollen') }}</option>
        <!-- Konten des Plattformbetriebs gehören zu keiner Region; nur der Plattformbetrieb sieht sie -->
        <option v-for="r in alleRegionen ? [...vergebbar, 'Plattformbetrieb'] : vergebbar" :key="r" :value="r">{{ t(`rollen.${r}`) }}</option>
      </select>
    </div>
  </div>

  <HinweisFeld v-if="meldung" :meldung="meldung" class="mt-4" />
  <HinweisFeld v-if="fehler" art="fehler" :meldung="fehler" class="mt-4" />

  <p v-if="!geladen" class="mt-6 text-grau">{{ t('allgemein.laden') }}</p>
  <p v-else-if="gefunden.length === 0" class="karte mt-4 text-grau">{{ t('konten.keine') }}</p>

  <ul class="mt-4 space-y-3">
    <li v-for="eintrag in sichtbar" :key="eintrag.id" class="karte" data-test="konto">
      <div class="flex flex-wrap items-center justify-between gap-3">
        <div class="min-w-0">
          <h2 class="text-lg">{{ eintrag.anzeigename }}<span v-if="eintrag.id === konto.benutzer?.id" class="text-sm font-normal text-grau"> · {{ t('konten.ich') }}</span></h2>
          <p class="text-sm break-all text-grau">
            {{ eintrag.eMail }}<template v-if="alleRegionen"> · {{ eintrag.regionName ? regionKurzname(eintrag.regionName) : t('kopf.alleRegionen') }}</template>
          </p>
        </div>
        <div>
          <label :for="`rolle-${eintrag.id}`" class="sr-only">{{ t('konten.rolleVon', { name: eintrag.anzeigename }) }}</label>
          <select
            :id="`rolle-${eintrag.id}`"
            class="feld w-auto"
            :value="aenderung?.konto.id === eintrag.id ? aenderung.rolle : eintrag.rolle"
            :disabled="!aenderbar(eintrag) || laeuft !== null"
            @change="waehlen(eintrag, $event.target.value)"
          >
            <option v-for="r in aenderbar(eintrag) ? vergebbar : [eintrag.rolle]" :key="r" :value="r">{{ t(`rollen.${r}`) }}</option>
          </select>
        </div>
      </div>

      <div v-if="aenderung?.konto.id === eintrag.id" class="mt-3 rounded-2xl bg-tanne-blass p-4" role="group" :aria-label="t('konten.bestaetigen')">
        <p class="font-semibold">
          {{ t('konten.frage', { name: eintrag.anzeigename, von: t(`rollen.${eintrag.rolle}`), zu: t(`rollen.${aenderung.rolle}`) }) }}
        </p>
        <p class="mt-1 text-sm">{{ t(`konten.wirkung.${aenderung.rolle}`) }}</p>
        <div class="mt-3 flex flex-wrap gap-3">
          <button type="button" class="knopf" :disabled="laeuft !== null" @click="bestaetigen">
            <Ikone name="check" :groesse="16" />{{ t('konten.aendern') }}
          </button>
          <button type="button" class="knopf-leise" @click="aenderung = null">{{ t('koordination.abbrechen') }}</button>
        </div>
      </div>
    </li>
  </ul>
  <p v-if="gefunden.length > hoechstens" class="mt-2 text-sm text-grau">{{ t('konten.mehr', { anzahl: gefunden.length - hoechstens }) }}</p>
</template>
