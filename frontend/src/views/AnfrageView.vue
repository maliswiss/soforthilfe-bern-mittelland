<script setup>
import { computed, onMounted, ref, watch } from 'vue';
import { useRoute, RouterLink } from 'vue-router';
import { useI18n } from 'vue-i18n';
import { holen, senden } from '../api/klient';
import { kultur } from '../i18n';
import { useKonto } from '../stores/konto';
import { useHinweise } from '../stores/hinweise';
import { kategorieName } from '../api/datentexte';
import { kategorieBild } from '../api/bilder';
import PreisHinweis from '../components/PreisHinweis.vue';
import HinweisFeld from '../components/HinweisFeld.vue';
import PrioritaetsMarke from '../components/PrioritaetsMarke.vue';
import StatusMarke from '../components/StatusMarke.vue';
import VorschlagListe from '../components/VorschlagListe.vue';
import Ikone from '../components/Ikone.vue';

const route = useRoute();
const { t } = useI18n();
const konto = useKonto();
const hinweise = useHinweise();

const anfrage = ref(null);
const vorschlaege = ref(null);
const fehler = ref('');
const meldung = ref('');
const laeuft = ref(null);

// Status der Anfrage: 1 offen, 2 Vorschläge vorhanden, 3 angenommen, 4 unterwegs
const offen = computed(() => anfrage.value?.status === 1 || anfrage.value?.status === 2);
const vermittelt = computed(() => anfrage.value?.status === 3 || anfrage.value?.status === 4);
const neueVorschlaege = computed(() => (vorschlaege.value ?? []).filter((v) => v.status === 0).length);
const angefragt = computed(() => (vorschlaege.value ?? []).filter((v) => v.status === 1));
const zugesagt = computed(() => (vorschlaege.value ?? []).find((v) => v.status === 2) ?? null);
const nameVon = (v) => v.betriebsname ?? v.anzeigename;

async function laden() {
  try {
    anfrage.value = await holen(`/anfragen/${route.params.id}`, konto.token);
    // Vorschläge gibt es bei Anfragen mit Kategorie, offen oder vermittelt
    if (anfrage.value.kategorieId && anfrage.value.status >= 1 && anfrage.value.status <= 4) {
      vorschlaege.value = await holen(`/anfragen/${route.params.id}/vorschlaege`, konto.token);
    }
  } catch (problem) {
    fehler.value = problem.message;
  }
}

onMounted(laden);

// Hinweis in Echtzeit zu dieser Anfrage: neu laden, ohne dass die Person etwas tun muss
watch(
  () => hinweise.letzter,
  (hinweis) => {
    if (hinweis?.anfrageId === route.params.id) {
      meldung.value = '';
      laden();
    }
  }
);

// Schritte der Vermittlung; danach zeigt die Seite den neuen Stand
async function ausfuehren(kennung, schritt) {
  fehler.value = '';
  meldung.value = '';
  laeuft.value = kennung;
  try {
    meldung.value = await schritt();
    await laden();
  } catch (problem) {
    fehler.value = problem.message;
  } finally {
    laeuft.value = null;
  }
}

const anfragen = (vorschlag) =>
  ausfuehren(vorschlag.id, async () => {
    vorschlaege.value = await senden(`/anfragen/${route.params.id}/vorschlaege/${vorschlag.id}/anfragen`, undefined, konto.token);
    return t('vermittlung.angefragtMeldung', { name: nameVon(vorschlag) });
  });

const alleAnfragen = () =>
  ausfuehren('alle', async () => {
    const ergebnis = await senden(`/anfragen/${route.params.id}/vorschlaege/alle-anfragen`, undefined, konto.token);
    return t('vermittlung.alleMeldung', { anzahl: ergebnis.angefragt }, ergebnis.angefragt);
  });

const sucheErweitern = () =>
  ausfuehren('erweitern', async () => {
    const ergebnis = await senden(`/anfragen/${route.params.id}/suche-erweitern`, undefined, konto.token);
    return t('vermittlung.erweitertMeldung', { km: ergebnis.suchradiusKm, anzahl: ergebnis.neueVorschlaege }, ergebnis.neueVorschlaege);
  });
</script>

<template>
  <div v-if="anfrage">
    <RouterLink :to="{ name: 'meine-anfragen' }" class="auf-foto inline-flex items-center gap-1.5 font-semibold">
      <Ikone name="arrow-left" :groesse="16" />{{ t('anfrage.zurueck') }}
    </RouterLink>

    <section class="karte mt-3.5 flex flex-wrap items-center gap-5 px-5 py-5 sm:px-6">
      <img
        v-if="kategorieBild(anfrage.kategorieCode)"
        :src="kategorieBild(anfrage.kategorieCode)"
        alt=""
        width="72"
        height="72"
        class="h-14 w-14 sm:h-[72px] sm:w-[72px]"
      />
      <div class="min-w-0 flex-1">
        <h1 class="text-2xl sm:text-[28px]">{{ kategorieName(anfrage.kategorieCode, anfrage.kategorieBezeichnung) ?? t('hinweis.anfrage') }}</h1>
        <div class="mt-2 flex flex-wrap gap-2">
          <span class="chip bg-tanne-blass text-xs text-tanne sm:text-sm"><Ikone name="map-pin" :groesse="14" />{{ anfrage.plz }} {{ anfrage.ort }}</span>
          <PrioritaetsMarke :wert="anfrage.prioritaet" />
          <span v-if="anfrage.zeitfenster" class="chip bg-tanne-blass text-xs text-tanne sm:text-sm"><Ikone name="clock" :groesse="14" />{{ anfrage.zeitfenster }}</span>
          <span v-if="offen" class="chip bg-tanne-blass text-xs text-tanne sm:text-sm"><Ikone name="radar" :groesse="14" />{{ t('vermittlung.suchradius', { km: anfrage.suchradiusKm }) }}</span>
        </div>
        <p class="mt-2 text-sm text-grau">{{ t('anfrage.erfasstAm', { datum: new Date(anfrage.erstelltAm).toLocaleString(kultur()) }) }}</p>
      </div>
      <StatusMarke :wert="anfrage.status" />
    </section>

    <!-- Stand der Anfrage in einem Satz -->
    <p
      v-if="offen || vermittelt"
      class="mt-4 flex gap-3 rounded-2xl border border-[#cfe0d6] bg-[#eef5f1]/95 px-5 py-4 text-[#244a40]"
      role="status"
    >
      <template v-if="vermittelt && zugesagt">{{ t('vermittlung.zugesagtStand', { name: nameVon(zugesagt) }) }}</template>
      <template v-else-if="vermittelt">{{ t(`status.${anfrage.status}`) }}</template>
      <template v-else>{{ anfrage.status === 2 ? t('anfrage.vorschlaegeGefunden') : t('anfrage.erfasst') }}</template>
    </p>

    <p v-if="offen && angefragt.length" class="glas mt-3 flex gap-2.5 rounded-2xl px-5 py-3 text-[15px]">
      <Ikone name="bell-ring" :groesse="18" />
      {{ t('vermittlung.wartet', { namen: angefragt.map(nameVon).join(', ') }) }}
    </p>
    <p v-if="offen && anfrage.anKoordinationAm" class="glas mt-3 flex gap-2.5 rounded-2xl px-5 py-3 text-[15px]">
      <Ikone name="users" :groesse="18" />{{ t('vermittlung.beiKoordination') }}
    </p>
    <p v-else-if="offen && anfrage.erinnertAm" class="glas mt-3 flex gap-2.5 rounded-2xl px-5 py-3 text-[15px]">
      <Ikone name="clock" :groesse="18" />{{ t('vermittlung.erinnerung') }}
    </p>

    <HinweisFeld v-if="meldung" :meldung="meldung" class="mt-3 rounded-xl" />
    <HinweisFeld v-if="fehler" art="fehler" :meldung="fehler" class="mt-3 rounded-xl" />

    <p v-if="anfrage.freitext" class="glas mt-4 rounded-2xl px-5 py-3 text-tinte italic">«{{ anfrage.freitext }}»</p>

    <div class="mt-6 grid items-start gap-5 lg:grid-cols-[1fr_330px]">
      <VorschlagListe
        v-if="vorschlaege"
        :vorschlaege="vorschlaege"
        :offen="offen"
        :laeuft="laeuft"
        class="order-2 lg:order-1"
        @anfragen="anfragen"
      />

      <aside class="order-1 space-y-3.5 lg:order-2 lg:mt-[46px]">
        <div v-if="offen && neueVorschlaege > 0" class="karte">
          <h2 class="mb-2 text-lg">{{ t('vermittlung.dringendTitel') }}</h2>
          <p class="mb-3 text-[14.5px] text-grau">{{ t('vermittlung.dringendText') }}</p>
          <button type="button" class="knopf-dringend w-full" :disabled="laeuft !== null" @click="alleAnfragen">
            <Ikone name="zap" :groesse="17" />{{ t('vermittlung.alleAnfragen') }}
          </button>
        </div>

        <div v-if="offen && vorschlaege" class="karte">
          <h2 class="mb-2 text-lg">{{ t('vermittlung.erweiternTitel') }}</h2>
          <p class="mb-3 text-[14.5px] text-grau">
            {{ anfrage.suchradiusKm >= 50 ? t('vermittlung.erweiternGrenze') : t('vermittlung.erweiternText', { km: anfrage.suchradiusKm }) }}
          </p>
          <button type="button" class="knopf-leise w-full" :disabled="laeuft !== null || anfrage.suchradiusKm >= 50" @click="sucheErweitern">
            <Ikone name="radar" :groesse="17" />{{ t('vermittlung.erweitern') }}
          </button>
        </div>

        <div v-if="vermittelt" class="karte">
          <h2 class="mb-2 text-lg">{{ t('vermittlung.weiterTitel') }}</h2>
          <p class="text-[14.5px] text-grau">{{ t('vermittlung.weiterText') }}</p>
        </div>

        <div class="karte text-sm">
          <h2 class="mb-2 text-lg">{{ t('vermittlung.angaben') }}</h2>
          <dl class="space-y-2">
            <div v-if="anfrage.adresse" class="flex gap-3">
              <dt class="w-28 shrink-0 text-grau">{{ t('anfrage.adresse') }}</dt>
              <dd>{{ anfrage.adresse }}</dd>
            </div>
            <div v-if="anfrage.zeitfenster" class="flex gap-3">
              <dt class="w-28 shrink-0 text-grau">{{ t('anfrage.zeitfenster') }}</dt>
              <dd>{{ anfrage.zeitfenster }}</dd>
            </div>
          </dl>
          <p class="mt-2 text-grau">
            {{ anfrage.bezahlpflichtig ? t('anfrage.kostenpflichtig') : t('anfrage.kostenlos') }}
          </p>
          <PreisHinweis v-if="anfrage.bezahlpflichtig" :bezahlpflichtig="true" class="mt-3" />
        </div>
      </aside>
    </div>
  </div>

  <HinweisFeld v-if="fehler && !anfrage" art="fehler" :meldung="fehler" class="glas rounded-xl" />
</template>
