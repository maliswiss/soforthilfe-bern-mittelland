<script setup>
/// Seite einer Anfrage für die anfragende Person: Stand, Vorschläge und Vermittlung, Chat und Verlauf; nach dem
/// Abschluss der gemeldete Auftragswert mit Beanstandung und die Bewertung des Einsatzes.
import { computed, onMounted, ref, watch } from 'vue';
import { useRoute, RouterLink } from 'vue-router';
import { useI18n } from 'vue-i18n';
import { holen, senden } from '../api/klient';
import { zeitpunkt } from '../i18n';
import { franken } from '../api/betrag';
import { useKonto } from '../stores/konto';
import { useHinweise } from '../stores/hinweise';
import { kategorieName } from '../api/datentexte';
import { kategorieBild } from '../api/bilder';
import PreisHinweis from '../components/PreisHinweis.vue';
import HinweisFeld from '../components/HinweisFeld.vue';
import PrioritaetsMarke from '../components/PrioritaetsMarke.vue';
import StatusMarke from '../components/StatusMarke.vue';
import VorschlagListe from '../components/VorschlagListe.vue';
import ChatFenster from '../components/ChatFenster.vue';
import Ikone from '../components/Ikone.vue';
import SternBewertung from '../components/SternBewertung.vue';

const route = useRoute();
const { t } = useI18n();
const konto = useKonto();
const hinweise = useHinweise();

const anfrage = ref(null);
const vorschlaege = ref(null);
const fehler = ref('');
const meldung = ref('');
const laeuft = ref(null);
const verlauf = ref([]);
const abbruchFragen = ref(false);

// Kategorie nachträglich wählen, wenn beim Erfassen keine sicher bestimmt war
const kategorien = ref([]);
const nachtragKategorie = ref('');

// Status der Anfrage: 1 offen, 2 Vorschläge vorhanden, 3 angenommen, 4 unterwegs, 5 erledigt
const offen = computed(() => anfrage.value?.status === 1 || anfrage.value?.status === 2);
const vermittelt = computed(() => anfrage.value?.status === 3 || anfrage.value?.status === 4);
const erledigt = computed(() => anfrage.value?.status === 5);
const neueVorschlaege = computed(() => (vorschlaege.value ?? []).filter((v) => v.status === 0).length);
const angefragt = computed(() => (vorschlaege.value ?? []).filter((v) => v.status === 1));
const zugesagt = computed(() => (vorschlaege.value ?? []).find((v) => v.status === 2) ?? null);
const nameVon = (v) => v.betriebsname ?? v.anzeigename;
// Abbrechen ist bis zum Abschluss möglich
const abbrechbar = computed(() => offen.value || vermittelt.value);
// Chat nach der Zusage; schreiben bis zum Abschluss, danach nur lesen
const mitChat = computed(() => Boolean(anfrage.value?.angenommenAm) && [3, 4, 5, 6].includes(anfrage.value.status));
const zeit = zeitpunkt;

async function laden() {
  try {
    [anfrage.value, verlauf.value] = await Promise.all([
      holen(`/anfragen/${route.params.id}`, konto.token),
      holen(`/anfragen/${route.params.id}/verlauf`, konto.token)
    ]);
    // Vorschläge gibt es bei Anfragen mit Kategorie, offen, vermittelt oder erledigt
    if (anfrage.value.kategorieId && anfrage.value.status >= 1 && anfrage.value.status <= 5) {
      vorschlaege.value = await holen(`/anfragen/${route.params.id}/vorschlaege`, konto.token);
    } else if (!anfrage.value.kategorieId && kategorien.value.length === 0) {
      kategorien.value = await holen('/kategorien');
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
    // Keine eigene Meldung: Der Stand über der Liste nennt die angefragten Personen bereits
    vorschlaege.value = await senden(`/anfragen/${route.params.id}/vorschlaege/${vorschlag.id}/anfragen`, undefined, konto.token);
    return '';
  });

const alleAnfragen = () =>
  ausfuehren('alle', async () => {
    const ergebnis = await senden(`/anfragen/${route.params.id}/vorschlaege/alle-anfragen`, undefined, konto.token);
    return t('vermittlung.alleMeldung', { anzahl: ergebnis.angefragt }, ergebnis.angefragt);
  });

const kategorieNachtragen = () =>
  ausfuehren('kategorie', async () => {
    const ergebnis = await senden(`/anfragen/${route.params.id}/kategorie`, { kategorieId: nachtragKategorie.value }, konto.token);
    nachtragKategorie.value = '';
    return ergebnis.vorschlaege > 0
      ? t('anfrage.kategorieNachgetragen', { anzahl: ergebnis.vorschlaege }, ergebnis.vorschlaege)
      : t('anfrage.kategorieNachgetragenOhne');
  });

const abbrechen = () =>
  ausfuehren('abbrechen', async () => {
    await senden(`/anfragen/${route.params.id}/abbrechen`, undefined, konto.token);
    abbruchFragen.value = false;
    return t('vermittlung.abgebrochenMeldung');
  });

// Nach dem Abschluss: gemeldeten Auftragswert beanstanden; der Einsatz bleibt abgeschlossen
const beanstandungOffen = ref(false);
const beanstandungsgrund = ref('');
const beanstanden = () => {
  if (beanstandungsgrund.value.trim().length < 5) {
    fehler.value = t('abschluss.beanstandungZuKurz');
    meldung.value = '';
    return;
  }
  return ausfuehren('beanstanden', async () => {
    await senden(`/anfragen/${route.params.id}/beanstandung`, { grund: beanstandungsgrund.value.trim() }, konto.token);
    beanstandungOffen.value = false;
    beanstandungsgrund.value = '';
    return t('abschluss.beanstandungErfasst');
  });
};

// Nach dem Abschluss: Einsatz mit 1 bis 5 Sternen bewerten, Anmerkung freiwillig
const sterne = ref(null);
const anmerkung = ref('');
const bewerten = () => {
  if (!sterne.value) {
    fehler.value = t('abschluss.sterneWaehlen');
    meldung.value = '';
    return;
  }
  return ausfuehren('bewerten', async () => {
    await senden(`/anfragen/${route.params.id}/bewertung`, { sterne: sterne.value, text: anmerkung.value.trim() || null }, konto.token);
    anmerkung.value = '';
    return t('abschluss.bewertungGespeichert');
  });
};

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
        <p class="mt-2 text-sm text-grau">{{ t('anfrage.erfasstAm', { datum: zeitpunkt(anfrage.erstelltAm) }) }}</p>
      </div>
      <StatusMarke :wert="anfrage.status" />
    </section>

    <!-- Stand der Anfrage in einem Satz -->
    <p
      v-if="offen || vermittelt || erledigt"
      class="mt-4 flex gap-3 rounded-2xl border border-[#cfe0d6] bg-[#eef5f1]/95 px-5 py-4 text-[#244a40]"
      role="status"
    >
      <template v-if="erledigt && anfrage.beanstandetAm && !anfrage.beanstandungGeklaertAm">{{ t('abschluss.zustandBeanstandet') }}</template>
      <template v-else-if="erledigt && anfrage.bewertungSterne">{{ t('abschluss.zustandBewertet') }}</template>
      <template v-else-if="erledigt && anfrage.beanstandungGeklaertAm">{{ t('abschluss.zustandGeklaert') }}</template>
      <template v-else-if="erledigt && anfrage.bezahlpflichtig">
        {{ t('abschluss.zustandBetrag', { name: zugesagt ? nameVon(zugesagt) : t('abschluss.helfendePerson'), betrag: franken(anfrage.auftragswert) }) }}
      </template>
      <template v-else-if="erledigt">{{ t('abschluss.zustandErledigt') }}</template>
      <template v-else-if="anfrage.status === 4 && zugesagt">{{ t('vermittlung.unterwegsStand', { name: nameVon(zugesagt) }) }}</template>
      <template v-else-if="vermittelt && zugesagt">{{ t('vermittlung.zugesagtStand', { name: nameVon(zugesagt) }) }}</template>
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

    <!-- Ohne Kategorie keine Vorschläge: Die Person wählt die Kategorie nachträglich, danach folgen die Vorschläge -->
    <form
      v-if="offen && !anfrage.kategorieId"
      class="karte mt-4 max-w-2xl"
      novalidate
      data-test="kategorie-nachtragen"
      @submit.prevent="kategorieNachtragen"
    >
      <h2 class="text-xl">{{ t('anfrage.kategorieNachtragenTitel') }}</h2>
      <p class="mt-1 text-grau">{{ t('anfrage.kategorieNachtragenText') }}</p>
      <label for="nachtrag-kategorie" class="etikett mt-3">{{ t('erfassen.kategorie') }}</label>
      <select id="nachtrag-kategorie" v-model="nachtragKategorie" class="feld">
        <option value="" disabled>{{ t('vorschau.kategorieWaehlen') }}</option>
        <option v-for="k in kategorien" :key="k.id" :value="k.id">{{ kategorieName(k.code, k.bezeichnung) }}</option>
      </select>
      <button type="submit" class="knopf mt-4" :disabled="laeuft !== null || !nachtragKategorie">
        <Ikone name="search" :groesse="18" />{{ t('anfrage.kategorieNachtragen') }}
      </button>
    </form>

    <div class="mt-6 grid items-start gap-5 lg:grid-cols-[1fr_330px]">
      <!-- Auf dem Mobiltelefon nach dem Abschluss zuerst Abschluss und Bewertung, sonst zuerst die Seitenspalte -->
      <div class="space-y-5 lg:order-1" :class="erledigt ? 'order-1' : 'order-2'">
        <!-- Abschluss: gemeldeter Auftragswert, auf Wunsch beanstanden -->
        <section v-if="erledigt" class="karte" aria-labelledby="abschluss-titel" data-test="abschluss">
          <h2 id="abschluss-titel" class="flex items-center gap-2 text-xl"><Ikone name="circle-check" :groesse="20" />{{ t('abschluss.titel') }}</h2>
          <dl class="mt-3 divide-y divide-tanne/10 border-y border-tanne/10 text-[15px]">
            <div class="flex flex-wrap gap-x-4 py-2">
              <dt class="w-full shrink-0 text-grau sm:w-40">{{ t('abschluss.erledigtAm') }}</dt>
              <dd>{{ zeit(anfrage.erledigtAm) }}</dd>
            </div>
            <div v-if="anfrage.bezahlpflichtig" class="flex flex-wrap gap-x-4 py-2">
              <dt class="w-full shrink-0 text-grau sm:w-40">{{ t('abschluss.auftragswert') }}</dt>
              <dd data-test="auftragswert">{{ zugesagt ? t('abschluss.auftragswertGemeldetVon', { betrag: franken(anfrage.auftragswert), name: nameVon(zugesagt) }) : t('abschluss.auftragswertGemeldet', { betrag: franken(anfrage.auftragswert) }) }}</dd>
            </div>
            <div v-else class="py-2 text-grau">{{ t('abschluss.kostenlos') }}</div>
            <div v-if="anfrage.beanstandetAm" class="flex flex-wrap gap-x-4 py-2" data-test="beanstandung">
              <dt class="w-full shrink-0 text-grau sm:w-40">{{ t('abschluss.beanstandung') }}</dt>
              <dd class="min-w-0 flex-1">
                «{{ anfrage.beanstandungsgrund }}»
                <span class="block text-sm text-grau">{{ t('abschluss.beanstandetAm', { zeit: zeit(anfrage.beanstandetAm) }) }} ·
                  {{ anfrage.beanstandungGeklaertAm
                    ? t('abschluss.koordinationGeklaert', { zeit: zeit(anfrage.beanstandungGeklaertAm) })
                    : t('abschluss.koordinationPrueft') }}</span>
              </dd>
            </div>
          </dl>

          <template v-if="anfrage.bezahlpflichtig && !anfrage.beanstandetAm">
            <p class="mt-3 text-sm text-grau">{{ t('abschluss.beanstandenHinweis') }}</p>
            <button v-if="!beanstandungOffen" type="button" class="knopf-leise mt-3" @click="beanstandungOffen = true">
              <Ikone name="flag" :groesse="17" />{{ t('abschluss.beanstanden') }}
            </button>
            <form v-else class="mt-3 space-y-3" @submit.prevent="beanstanden">
              <div>
                <label for="beanstandung" class="etikett">{{ t('abschluss.wasStimmtNicht') }}</label>
                <textarea
                  id="beanstandung"
                  v-model="beanstandungsgrund"
                  rows="3"
                  maxlength="500"
                  class="feld"
                  :placeholder="t('abschluss.beanstandungBeispiel')"
                  @input="fehler = ''"
                ></textarea>
                <p class="mt-1 text-right text-xs text-grau">{{ t('chat.zeichen', { anzahl: beanstandungsgrund.length, hoechstens: 500 }) }}</p>
              </div>
              <div class="flex flex-wrap gap-2.5">
                <button type="submit" class="knopf" :disabled="laeuft !== null">{{ t('abschluss.beanstandungSenden') }}</button>
                <button type="button" class="knopf-leise" @click="beanstandungOffen = false">{{ t('abschluss.abbrechen') }}</button>
              </div>
            </form>
          </template>
        </section>

        <!-- Bewertung: einmal je Anfrage, danach als Anzeige -->
        <section v-if="erledigt && anfrage.bewertungSterne" class="karte" aria-labelledby="bewertung-titel" data-test="ihre-bewertung">
          <h2 id="bewertung-titel" class="text-xl">{{ t('abschluss.ihreBewertung') }}</h2>
          <p class="mt-2 flex flex-wrap items-center gap-2.5">
            <SternBewertung :model-value="anfrage.bewertungSterne" />
            <span class="text-grau">{{ t('abschluss.sterneVon5', { sterne: anfrage.bewertungSterne }, anfrage.bewertungSterne) }}</span>
          </p>
          <p v-if="anfrage.bewertungText" class="mt-2 text-grau italic">«{{ anfrage.bewertungText }}»</p>
        </section>
        <section v-else-if="erledigt" class="karte" aria-labelledby="bewerten-titel" data-test="bewerten">
          <h2 id="bewerten-titel" class="text-xl">{{ t('abschluss.bewerten') }}</h2>
          <p class="mt-1 text-[15px] text-grau">
            {{ zugesagt ? t('abschluss.bewertenText', { name: nameVon(zugesagt) }) : t('abschluss.bewertenTextOhneName') }}
          </p>
          <form class="mt-3 space-y-4" @submit.prevent="bewerten">
            <fieldset>
              <legend class="etikett">{{ t('abschluss.sterne') }}</legend>
              <SternBewertung v-model="sterne" waehlbar name="bewertung-sterne" :groesse="30" @update:model-value="fehler = ''" />
            </fieldset>
            <div>
              <label for="anmerkung" class="etikett">{{ t('abschluss.anmerkung') }}</label>
              <textarea id="anmerkung" v-model="anmerkung" rows="3" maxlength="500" class="feld"></textarea>
              <p class="mt-1 text-right text-xs text-grau">{{ t('chat.zeichen', { anzahl: anmerkung.length, hoechstens: 500 }) }}</p>
            </div>
            <button type="submit" class="knopf" :disabled="laeuft !== null">
              <Ikone name="star" :groesse="18" />{{ t('abschluss.bewertungSpeichern') }}
            </button>
          </form>
        </section>

        <ChatFenster v-if="mitChat" :anfrage-id="anfrage.id" :schreibbar="vermittelt" :gegenueber="zugesagt ? nameVon(zugesagt) : null" />
        <VorschlagListe
          v-if="vorschlaege"
          :vorschlaege="vorschlaege"
          :kategorie="kategorieName(anfrage.kategorieCode, anfrage.kategorieBezeichnung) ?? ''"
          :offen="offen"
          :laeuft="laeuft"
          @anfragen="anfragen"
        />
      </div>

      <!-- Ohne Chat beginnt die Seitenspalte auf der Höhe der ersten Vorschlagskarte -->
      <aside class="space-y-3.5 lg:order-2" :class="[erledigt ? 'order-2' : 'order-1', { 'lg:mt-[46px]': !mitChat && vorschlaege }]">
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
          <p class="text-[14.5px] text-grau">{{ zugesagt ? t('vermittlung.weiterTextName', { name: nameVon(zugesagt) }) : t('vermittlung.weiterText') }}</p>
        </div>

        <!-- Verlauf: jeder Statuswechsel mit Zeitpunkt und auslösender Seite -->
        <div v-if="verlauf.length" class="karte text-sm" data-test="verlauf">
          <h2 class="mb-3 text-lg">{{ t('vermittlung.verlaufTitel') }}</h2>
          <ol class="relative space-y-3 border-l-2 border-tanne-blass pl-4">
            <li v-for="(eintrag, nummer) in verlauf" :key="nummer" class="relative">
              <span class="absolute top-1.5 -left-[21px] h-2.5 w-2.5 rounded-full bg-tanne-hell" aria-hidden="true"></span>
              <b class="font-titel text-tanne">{{ t(`status.${eintrag.status}`) }}</b>
              <span class="block text-grau">{{ zeit(eintrag.zeitpunkt) }} · {{ eintrag.ausloeser === 2 && zugesagt ? t('vermittlung.ausloeserName', { name: nameVon(zugesagt) }) : t(`vermittlung.ausloeser.${eintrag.ausloeser}`) }}</span>
            </li>
          </ol>
        </div>

        <div v-if="abbrechbar" class="karte text-sm">
          <template v-if="!abbruchFragen">
            <button type="button" class="knopf-leise w-full" :disabled="laeuft !== null" @click="abbruchFragen = true">
              <Ikone name="x" :groesse="17" />{{ t('vermittlung.abbrechen') }}
            </button>
          </template>
          <template v-else>
            <p class="mb-3 text-grau">{{ t('vermittlung.abbrechenFrage') }}</p>
            <div class="flex gap-2">
              <button type="button" class="knopf-dringend flex-1" :disabled="laeuft !== null" @click="abbrechen">{{ t('vermittlung.abbrechenJa') }}</button>
              <button type="button" class="knopf-leise flex-1" @click="abbruchFragen = false">{{ t('vermittlung.abbrechenNein') }}</button>
            </div>
          </template>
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
          <!-- Ohne Kategorie ist noch offen, ob die Hilfe kostenlos ist -->
          <p v-if="anfrage.kategorieId" class="mt-2 text-grau">
            {{ anfrage.bezahlpflichtig ? t('anfrage.kostenpflichtig') : t('anfrage.kostenlos') }}
          </p>
          <PreisHinweis v-if="anfrage.bezahlpflichtig" :bezahlpflichtig="true" class="mt-3" />
        </div>
      </aside>
    </div>
  </div>

  <HinweisFeld v-if="fehler && !anfrage" art="fehler" :meldung="fehler" class="glas rounded-xl" />
</template>
