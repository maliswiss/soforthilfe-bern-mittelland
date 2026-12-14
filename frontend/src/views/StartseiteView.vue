<script setup>
import { kategorieName } from '../api/datentexte';
import { nextTick, onMounted, ref } from 'vue';
import { useRoute, useRouter, RouterLink } from 'vue-router';
import { useI18n } from 'vue-i18n';
import { holen, senden } from '../api/klient';
import { useAnfrageEntwurf } from '../stores/anfrage';
import { useKonto } from '../stores/konto';
import HinweisFeld from '../components/HinweisFeld.vue';
import Ikone from '../components/Ikone.vue';
import { kategorieBild } from '../api/bilder';
import bildHilfeSuchen from '../assets/bilder/hilfe-suchen.webp';
import bildHilfeAnbieten from '../assets/bilder/hilfe-anbieten.webp';

const router = useRouter();
const route = useRoute();
const { t } = useI18n();
const entwurf = useAnfrageEntwurf();
const konto = useKonto();

const kategorien = ref([]);
const eingabeart = ref(entwurf.freitext && !entwurf.kategorieId ? 'freitext' : 'kategorie');
const gewaehlteKategorie = ref(entwurf.kategorieId);
const freitext = ref(entwurf.freitext);
const fehler = ref('');
const laeuft = ref(false);
const suche = ref(null);

// «Ich suche Hilfe»: zur Auswahl der Kategorie
async function zurSuche() {
  eingabeart.value = 'kategorie';
  await nextTick();
  suche.value?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  suche.value?.querySelector('[role=tab]')?.focus({ preventScroll: true });
}

const vertrauen = [
  { ikone: 'shield-check', titel: 'start.vertrauenGeprueft', text: 'start.vertrauen1' },
  { ikone: 'lock', titel: 'start.vertrauenGeschuetzt', text: 'start.vertrauen2' },
  { ikone: 'phone', titel: 'start.vertrauenNotfall', text: 'start.vertrauen3', notfall: true },
  { ikone: 'id-card', titel: 'start.vertrauenDatensparsam', text: 'start.vertrauen4' },
  { ikone: 'banknote', titel: 'start.vertrauenPreise', text: 'start.vertrauen5' }
];

const schritte = [
  { ikone: 'pencil', titel: 'start.schrittAnfrage', text: 'start.schrittAnfrageText' },
  { ikone: 'search', titel: 'start.schrittVerstaendnis', text: 'start.schrittVerstaendnisText' },
  { ikone: 'file-text', titel: 'start.schrittVorschlaege', text: 'start.schrittVorschlaegeText' },
  { ikone: 'circle-check', titel: 'start.schrittAbschluss', text: 'start.schrittAbschlussText' }
];

onMounted(async () => {
  try {
    kategorien.value = await holen('/kategorien');
  } catch {
    fehler.value = t('start.fehlerKategorien');
  }
});

// Die Eingabe bleibt im Entwurf; angemeldet geht es direkt weiter, sonst zuerst zur Anmeldung.
// Vorher prüft die Schnittstelle den Text auf einen gesundheitlichen Notfall.
async function hilfeFinden() {
  fehler.value = '';

  if (eingabeart.value === 'kategorie' && !gewaehlteKategorie.value) {
    fehler.value = t('start.fehlerKategorie');
    return;
  }

  if (eingabeart.value === 'freitext' && freitext.value.trim().length < 10) {
    fehler.value = t('start.fehlerFreitext');
    return;
  }

  laeuft.value = true;
  let einordnung = null;
  try {
    const ergebnis = await senden('/anfragen/verstehen', {
      kategorieId: eingabeart.value === 'kategorie' ? gewaehlteKategorie.value : null,
      freitext: eingabeart.value === 'freitext' ? freitext.value.trim() : null
    });

    if (ergebnis.notfall) {
      entwurf.leeren();
      entwurf.notfallGrund = ergebnis.notfallGrund;
      router.push({ name: 'notfall' });
      return;
    }

    einordnung = {
      kategorieId: ergebnis.kategorieId,
      kategorie: ergebnis.kategorie,
      code: ergebnis.code,
      bezahlpflichtig: ergebnis.bezahlpflichtig,
      begruendung: ergebnis.begruendung,
      weg: ergebnis.erfassungsweg,
      konfidenz: ergebnis.konfidenz,
      alternativen: ergebnis.alternativen ?? []
    };
  } catch (problem) {
    fehler.value = problem.message;
    return;
  } finally {
    laeuft.value = false;
  }

  const kategorie = kategorien.value.find((k) => k.id === gewaehlteKategorie.value);
  entwurf.kategorieId = eingabeart.value === 'kategorie' ? gewaehlteKategorie.value : null;
  entwurf.kategorieBezeichnung = eingabeart.value === 'kategorie' ? kategorie?.bezeichnung ?? null : null;
  entwurf.kategorieCode = eingabeart.value === 'kategorie' ? kategorie?.code ?? null : null;
  entwurf.bezahlpflichtig = eingabeart.value === 'kategorie' ? kategorie?.bezahlpflichtig ?? null : null;
  entwurf.freitext = eingabeart.value === 'freitext' ? freitext.value.trim() : '';
  // Beim Freitext bleibt die Einordnung ein Vorschlag; die Person kann sie im nächsten Schritt ändern
  entwurf.einordnung = eingabeart.value === 'freitext' ? einordnung : null;

  // Ohne Anmeldung zuerst die unverbindliche Vorschau, auch beim Freitext ohne sichere Kategorie: Dort wählt die Person
  // die Kategorie aus den ähnlichsten. Hilfesuchende gehen direkt zur Anfrage, andere Rollen sehen die Vorschau
  router.push({ name: konto.istHilfesuchende ? 'anfrage-erfassen' : 'vorschau' });
}
</script>

<template>
  <!-- Nach der Löschung des eigenen Kontos -->
  <HinweisFeld v-if="route.query.konto === 'geloescht'" :meldung="t('meineDaten.geloescht')" class="mt-4" />

  <!-- Einstieg auf dem Bild der Stadt Bern -->
  <section class="grid gap-10 pt-6 pb-12 lg:grid-cols-[1.35fr_1fr] lg:items-start lg:pb-16">
    <div>
      <p class="augenbraue">{{ t('kopf.marke') }} {{ konto.regionName }}</p>
      <h1 class="mt-5 text-[2.5rem] leading-[1.03] font-extrabold sm:text-6xl">
        {{ t('start.titel1') }}<br /><span class="text-tanne-hell">{{ t('start.titel2') }}</span>
      </h1>
      <p class="mt-5 max-w-xl text-lg text-[#2b3532] sm:text-xl">
        {{ t('start.einleitung', { region: konto.regionName }) }}
      </p>
      <ul class="mt-6 flex flex-col gap-2 text-[15px] font-semibold text-tanne-hell sm:flex-row sm:flex-wrap sm:gap-6">
        <li class="flex items-center gap-1.5"><Ikone name="shield-check" :groesse="18" />{{ t('start.punktGeprueft') }}</li>
        <li class="flex items-center gap-1.5"><Ikone name="map-pin" :groesse="18" />{{ t('start.punktNaehe') }}</li>
        <li class="flex items-center gap-1.5"><Ikone name="file-text" :groesse="18" />{{ t('start.punktBegruendet') }}</li>
      </ul>
    </div>

    <div class="karte hidden p-6 lg:block">
      <h2 class="text-[22px]">{{ t('start.wieHelfen') }}</h2>
      <p class="mt-1 mb-4 text-[15px] text-grau">{{ t('start.wieText') }}</p>
      <div class="grid grid-cols-2 gap-3">
        <button type="button" class="rounded-2xl border border-kiesel bg-white px-3 py-4 text-center transition-colors hover:border-tanne-hell" @click="zurSuche">
          <img :src="bildHilfeSuchen" alt="" width="64" height="64" class="mx-auto h-16 w-16" />
          <span class="mt-1.5 block font-titel font-semibold text-tanne">{{ t('start.sucheHilfe') }}</span>
          <span class="block text-sm text-grau">{{ t('start.sucheHilfeText') }}</span>
          <span class="mx-auto mt-2.5 grid h-7.5 w-7.5 place-items-center rounded-full bg-tanne text-white"><Ikone name="arrow-right" :groesse="16" /></span>
        </button>
        <RouterLink
          :to="konto.istHelfende ? { name: 'helfen' } : { name: 'registrierung', query: { konto: 'helfende' } }"
          class="rounded-2xl border border-kiesel bg-white px-3 py-4 text-center transition-colors hover:border-tanne-hell"
        >
          <img :src="bildHilfeAnbieten" alt="" width="64" height="64" class="mx-auto h-16 w-16" />
          <span class="mt-1.5 block font-titel font-semibold text-tanne">{{ t('start.bieteHilfe') }}</span>
          <span class="block text-sm text-grau">{{ konto.istHelfende ? t('start.bieteHilfeTextHelfende') : t('start.bieteHilfeText') }}</span>
          <span class="mx-auto mt-2.5 grid h-7.5 w-7.5 place-items-center rounded-full bg-tanne text-white"><Ikone name="arrow-right" :groesse="16" /></span>
        </RouterLink>
      </div>
    </div>
  </section>

  <!-- Auswahl: Kategorie oder eigene Worte -->
  <section ref="suche" class="karte grid scroll-mt-6 gap-6 p-5 sm:p-8 lg:grid-cols-[270px_1fr] lg:gap-7" aria-labelledby="frage-titel">
    <div>
      <h2 id="frage-titel" class="text-[28px] sm:text-3xl">{{ t('start.frage') }}</h2>
      <p class="mt-2 mb-5 text-[15px] text-grau">{{ t('start.frageText') }}</p>
      <div class="flex gap-2 lg:flex-col" role="tablist">
        <button
          v-for="art in ['kategorie', 'freitext']"
          :key="art"
          type="button"
          role="tab"
          class="flex flex-1 items-center gap-2.5 rounded-xl border px-3.5 py-3 text-left text-sm font-semibold text-tanne sm:text-base lg:flex-none"
          :class="eingabeart === art ? 'border-[#cddbd3] bg-tanne-blass' : 'border-transparent hover:bg-papier'"
          :aria-selected="eingabeart === art"
          @click="eingabeart = art"
        >
          <Ikone :name="art === 'kategorie' ? 'layout-grid' : 'pencil'" :groesse="18" />
          {{ art === 'kategorie' ? t('start.kategorieWaehlen') : t('start.freiBeschreiben') }}
        </button>
      </div>
    </div>

    <div>
      <div v-if="eingabeart === 'kategorie'" class="grid grid-cols-2 gap-3 sm:grid-cols-3 xl:grid-cols-5">
        <button
          v-for="kategorie in kategorien"
          :key="kategorie.id"
          type="button"
          class="relative flex min-h-36 flex-col items-center rounded-2xl border bg-white px-2 pt-3.5 pb-3 text-center text-[14.5px] leading-snug font-semibold text-tanne transition-colors"
          :class="gewaehlteKategorie === kategorie.id
            ? 'border-2 border-tanne bg-[#f7faf8]'
            : 'border-kiesel hover:border-tanne-hell'"
          :aria-pressed="gewaehlteKategorie === kategorie.id"
          @click="gewaehlteKategorie = kategorie.id"
        >
          <span
            v-if="gewaehlteKategorie === kategorie.id"
            class="absolute top-2 right-2 grid h-5.5 w-5.5 place-items-center rounded-full bg-tanne text-white"
            aria-hidden="true"
          ><Ikone name="check" :groesse="13" /></span>
          <img
            v-if="kategorieBild(kategorie.code)"
            :src="kategorieBild(kategorie.code)"
            alt=""
            width="64"
            height="64"
            class="mb-2 h-16 w-16 drop-shadow-[0_6px_8px_rgba(0,0,0,0.08)]"
          />
          {{ kategorieName(kategorie.code, kategorie.bezeichnung) }}
          <span v-if="!kategorie.bezahlpflichtig" class="block text-[12.5px] font-semibold text-rost">{{ t('allgemein.kostenlos') }}</span>
        </button>
      </div>

      <div v-else>
        <label for="freitext" class="etikett">{{ t('start.freitextEtikett') }}</label>
        <textarea
          id="freitext"
          v-model="freitext"
          rows="6"
          maxlength="2000"
          class="feld"
          :placeholder="t('start.freitextBeispiel')"
        ></textarea>
      </div>

      <HinweisFeld v-if="fehler" art="fehler" :meldung="fehler" class="mt-4" />
    </div>

    <div class="flex flex-col gap-3 text-sm text-grau sm:flex-row sm:items-center sm:justify-between lg:col-start-2">
      <span class="flex items-center gap-1.5"><Ikone name="lock" :groesse="16" />{{ t('start.ohneKonto') }}</span>
      <button type="button" class="knopf w-full sm:w-auto" :disabled="laeuft" @click="hilfeFinden">
        {{ laeuft ? t('start.pruefen') : t('start.hilfeFinden') }}
        <Ikone v-if="!laeuft" name="arrow-right" :groesse="18" />
      </button>
    </div>
  </section>

  <!-- Vertrauen und Schutz -->
  <section class="mt-9 grid gap-6 sm:grid-cols-2 lg:grid-cols-5" :aria-label="t('start.vertrauenTitel')">
    <div v-for="punkt in vertrauen" :key="punkt.titel" class="flex gap-3">
      <span
        class="grid h-11 w-11 shrink-0 place-items-center rounded-xl border"
        :class="punkt.notfall ? 'border-[#f3d3d7] bg-[#fbedee] text-notruf' : 'border-kiesel bg-white text-tanne-hell'"
      ><Ikone :name="punkt.ikone" /></span>
      <span>
        <b class="font-titel text-tanne">{{ t(punkt.titel) }}</b>
        <span class="mt-0.5 block text-[14.5px] text-grau">{{ t(punkt.text) }}</span>
      </span>
    </div>
  </section>

  <!-- So funktioniert es -->
  <section class="mt-14 grid items-center gap-10 lg:mt-20 lg:grid-cols-[1.6fr_1fr]">
    <div>
      <p class="augenbraue">{{ t('kopf.ablauf') }}</p>
      <h2 class="mt-3.5 mb-8 text-3xl leading-tight sm:text-[40px]">
        {{ t('start.ablaufTitel1') }}<br /><span class="text-tanne-hell">{{ t('start.ablaufTitel2') }}</span>
      </h2>
      <ol class="relative grid grid-cols-2 gap-x-2 gap-y-6 sm:grid-cols-4 sm:before:absolute sm:before:inset-x-[12%] sm:before:top-[34px] sm:before:border-t-2 sm:before:border-dashed sm:before:border-[#c3cdc6]">
        <li v-for="(schritt, nummer) in schritte" :key="schritt.titel" class="relative text-center">
          <span class="relative mx-auto mb-3 grid h-[68px] w-[68px] place-items-center rounded-full bg-white text-tanne-hell shadow-[0_6px_16px_rgba(19,59,51,0.1)]">
            <Ikone :name="schritt.ikone" :groesse="26" />
            <span class="absolute -top-1.5 -right-1.5 grid h-6 w-6 place-items-center rounded-full bg-tanne text-[13px] font-bold text-white" aria-hidden="true">{{ nummer + 1 }}</span>
          </span>
          <b class="font-titel text-lg text-tanne">{{ t(schritt.titel) }}</b>
          <span class="mt-1 block text-[14.5px] text-grau">{{ t(schritt.text) }}</span>
        </li>
      </ol>
    </div>
    <div class="bild-altstadt relative aspect-square overflow-hidden rounded-[22px] bg-cover bg-center shadow-[0_16px_40px_rgba(19,59,51,0.18)]" role="img" :aria-label="t('start.bildAltstadt')">
      <span class="chip absolute bottom-4 left-4 bg-white text-tanne"><Ikone name="map-pin" :groesse="15" />{{ t('start.regionChip', { region: konto.regionName }) }}</span>
    </div>
  </section>

  <!-- Für Helfende -->
  <section class="bild-wiese relative isolate mt-14 grid gap-10 overflow-hidden rounded-3xl bg-cover bg-[center_30%] px-6 py-8 text-[#e6efe9] before:absolute before:inset-0 before:-z-10 before:bg-tanne/[0.86] sm:p-12 lg:mt-20 lg:grid-cols-[1.2fr_1fr]">
    <div>
      <p class="augenbraue text-[#e9a36f] after:bg-[#e9a36f]">{{ t('kopf.fuerHelfende') }}</p>
      <h2 class="mt-3.5 mb-3.5 text-3xl text-white sm:text-[40px]">{{ t('start.helfenTitel') }}</h2>
      <p class="max-w-lg text-[17px]">{{ t('start.helfenText') }}</p>
      <RouterLink
        v-if="!konto.angemeldet"
        :to="{ name: 'registrierung', query: { konto: 'helfende' } }"
        class="knopf-leise mt-5 border-0 bg-white"
      >
        {{ t('start.alsHelfendeRegistrieren') }}<Ikone name="arrow-right" :groesse="18" />
      </RouterLink>
    </div>
    <ul class="flex flex-col justify-center gap-3 font-semibold">
      <li v-for="punkt in [['map-pin', 'start.helfenPunkt1'], ['clock', 'start.helfenPunkt2'], ['hand-coins', 'start.helfenPunkt3']]" :key="punkt[1]" class="flex items-center gap-3 rounded-2xl border border-white/15 bg-white/[0.08] px-4.5 py-3.5">
        <span class="text-[#e9a36f]"><Ikone :name="punkt[0]" /></span>{{ t(punkt[1]) }}
      </li>
    </ul>
  </section>
</template>
