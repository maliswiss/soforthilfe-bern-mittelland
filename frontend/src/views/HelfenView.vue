<script setup>
/// Arbeitsplatz der helfenden Person: Anfragen, die auf ihre Antwort warten, und ihre Einsätze nach der Zusage.
/// Vor der Zusage ohne Namen, Adresse und Kontaktdaten der anfragenden Person; neue Anfragen erscheinen in Echtzeit.
/// Den Abschluss meldet die helfende Person hier, bei kostenpflichtigen Kategorien mit Auftragswert und Vorschau der
/// Vermittlungsgebühr; danach sieht sie Abrechnung, Beanstandung und Bewertung.
import { computed, onMounted, ref, watch } from 'vue';
import { RouterLink } from 'vue-router';
import { useI18n } from 'vue-i18n';
import { holen, senden } from '../api/klient';
import { kultur, zeitpunkt } from '../i18n';
import { betragLesen, franken, gebuehrBerechnen, zahl } from '../api/betrag';
import { anzeigen as telefonAnzeigen } from '../api/telefon';
import { useKonto } from '../stores/konto';
import { useHinweise } from '../stores/hinweise';
import { kategorieName } from '../api/datentexte';
import { kategorieBild } from '../api/bilder';
import HinweisFeld from '../components/HinweisFeld.vue';
import SperrHinweis from '../components/SperrHinweis.vue';
import PrioritaetsMarke from '../components/PrioritaetsMarke.vue';
import StatusMarke from '../components/StatusMarke.vue';
import Ikone from '../components/Ikone.vue';
import ChatFenster from '../components/ChatFenster.vue';
import SternBewertung from '../components/SternBewertung.vue';

const { t } = useI18n();
const konto = useKonto();
const hinweise = useHinweise();

const profil = ref(null);
const ohneProfil = ref(false);

// Bewertung und Anzahl Einsätze des eigenen Profils, zum Beispiel «Bewertung 4.5 von 5 (2 Bewertungen) · 3 Einsätze»
const leistung = computed(() => {
  const p = profil.value;
  if (!p) {
    return '';
  }
  const bewertung = p.anzahlBewertungen > 0
    ? t('begruendung.bewertung', { schnitt: zahl1(p.bewertungsschnitt), anzahl: p.anzahlBewertungen }, p.anzahlBewertungen)
    : t('begruendung.keineBewertungen');
  return `${bewertung} · ${t('begruendung.einsaetze', { anzahl: p.anzahlEinsaetze }, p.anzahlEinsaetze)}`;
});
const zahl1 = (wert) => new Intl.NumberFormat(kultur(), { minimumFractionDigits: 1, maximumFractionDigits: 1 }).format(wert);
const offene = ref([]);
const einsaetze = ref([]);
const geladen = ref(false);
const fehler = ref('');
const meldung = ref('');
const laeuft = ref(null);
// Einsätze mit eingeblendetem Chat
const chatOffen = ref({});
// Chat nach der Zusage; nach einem Abbruch nicht mehr
const mitChat = (einsatz) => [3, 4, 5].includes(einsatz.status);

async function laden() {
  try {
    [profil.value, offene.value, einsaetze.value] = await Promise.all([
      holen('/helferprofil', konto.token),
      holen('/vorschlaege/offen', konto.token),
      holen('/einsaetze', konto.token)
    ]);
    ohneProfil.value = false;
  } catch (problem) {
    // Ohne Profil gibt es weder Anfragen noch Einsätze; die Seite führt zum Profil.
    if (problem.status === 404) {
      ohneProfil.value = true;
    } else {
      fehler.value = problem.message;
    }
  } finally {
    geladen.value = true;
  }
}

onMounted(laden);

// Neue Anfrage oder anderweitig vergeben: Listen neu laden
watch(
  () => hinweise.letzter,
  (hinweis) => {
    if (hinweis && ['neue-anfrage', 'nicht-mehr-offen', 'abgebrochen', 'beanstandet', 'bewertet'].includes(hinweis.art)) {
      laden();
    }
  }
);

async function antworten(anfrage, annehmen) {
  fehler.value = '';
  meldung.value = '';
  laeuft.value = anfrage.vorschlagId;
  try {
    await senden(`/vorschlaege/${anfrage.vorschlagId}/${annehmen ? 'annehmen' : 'ablehnen'}`, undefined, konto.token);
    meldung.value = annehmen ? t('helfen.angenommenMeldung') : t('helfen.abgelehntMeldung');
  } catch (problem) {
    fehler.value = problem.message;
  } finally {
    laeuft.value = null;
    await laden();
  }
}

function abstand(meter) {
  if (meter <= 0) {
    return t('anfrage.gleichePlz');
  }
  return meter < 1000
    ? t('anfrage.entfernungMeter', { meter: zahl(meter) })
    : t('anfrage.entfernungKm', { km: zahl(Math.round(meter / 100) / 10) });
}

// Nach der Zusage: die anfragende Person sieht, dass die helfende Person unterwegs ist
async function unterwegs(einsatz) {
  fehler.value = '';
  meldung.value = '';
  laeuft.value = einsatz.anfrageId;
  try {
    await senden(`/einsaetze/${einsatz.anfrageId}/unterwegs`, undefined, konto.token);
    meldung.value = t('helfen.unterwegsMeldung');
  } catch (problem) {
    fehler.value = problem.message;
  } finally {
    laeuft.value = null;
    await laden();
  }
}

// Abschluss: bei kostenpflichtigen Kategorien mit Auftragswert, daraus die Vorschau der Vermittlungsgebühr
const abschlussFuer = ref(null);
const auftragswertEingabe = ref('');
const abschlussFehler = ref('');

function abschlussOeffnen(einsatz) {
  abschlussFuer.value = einsatz.anfrageId;
  auftragswertEingabe.value = '';
  abschlussFehler.value = '';
}

function gebuehrVorschau(einsatz) {
  const wert = betragLesen(auftragswertEingabe.value);
  return wert === null ? null : gebuehrBerechnen(wert, einsatz.gebuehrensatz);
}

async function abschliessen(einsatz) {
  fehler.value = '';
  meldung.value = '';
  abschlussFehler.value = '';
  let auftragswert = null;
  if (einsatz.bezahlpflichtig) {
    auftragswert = betragLesen(auftragswertEingabe.value);
    if (auftragswert === null) {
      abschlussFehler.value = t('abschluss.auftragswertFehlt');
      return;
    }
  }

  laeuft.value = einsatz.anfrageId;
  try {
    await senden(`/einsaetze/${einsatz.anfrageId}/erledigt`, { auftragswert }, konto.token);
    abschlussFuer.value = null;
    meldung.value = t('abschluss.abgeschlossenMeldung');
    await laden();
  } catch (problem) {
    abschlussFehler.value = problem.message;
  } finally {
    laeuft.value = null;
  }
}

const zeit = zeitpunkt;
// Ende der Frist für die Kontaktdaten nach dem Abschluss, als Datum
const datum = (wert) => new Date(wert).toLocaleDateString(kultur(), { dateStyle: 'medium' });
</script>

<template>
  <div class="mt-2 flex flex-col gap-5 sm:flex-row sm:items-center sm:justify-between">
    <div>
      <h1 class="auf-foto text-[34px] leading-[1.05] sm:text-[52px]">
        {{ t('helfen.titel1') }}<br /><span class="text-moos">{{ t('helfen.titel2') }}</span>
      </h1>
      <p class="auf-foto mt-2.5 text-lg sm:text-xl">{{ t('helfen.untertitel') }}</p>
    </div>

    <RouterLink v-if="profil" :to="{ name: 'helferprofil' }" class="glas flex items-center gap-3 rounded-[20px] px-5 py-3.5" data-test="profilstand">
      <span
        class="grid h-[34px] w-[34px] place-items-center rounded-full text-white"
        :class="profil.jetztVerfuegbar ? 'bg-[#2e9d62]' : 'bg-grau'"
      ><Ikone :name="profil.jetztVerfuegbar ? 'check' : 'clock'" :groesse="18" /></span>
      <span>
        <b class="block font-titel text-tanne">{{ profil.jetztVerfuegbar ? t('helfen.verfuegbar') : t('helfen.nichtVerfuegbar') }}</b>
        <span class="text-sm text-grau">{{ t('helfen.profilStand', { km: profil.radiusKm, stand: t(`verifizierung.${profil.verifizierung}`) }) }}</span>
        <!-- Eigene Bewertung und Einsätze, wie sie auch in den Vorschlägen zählen -->
        <span class="block text-sm text-grau" data-test="leistung">{{ leistung }}</span>
      </span>
    </RouterLink>
  </div>

  <SperrHinweis v-if="profil?.verifizierung === 4" :grund="profil.sperrgrund ?? ''" class="mt-5" />

  <!-- Noch nicht freigegeben: Anfragen kommen erst nach der Prüfung durch die Koordination -->
  <p
    v-if="profil && [0, 1, 3].includes(profil.verifizierung)"
    class="mt-5 rounded-xl border-l-4 border-tanne bg-tanne-blass px-4 py-3 text-sm text-tinte"
    data-test="freigabe-hinweis"
  >
    {{ t(`helfen.freigabe${profil.verifizierung}`) }}
    <RouterLink v-if="profil.verifizierung !== 1" :to="{ name: 'helferprofil' }" class="underline underline-offset-2">{{ t('helfen.zumProfil') }}</RouterLink>
  </p>

  <HinweisFeld v-if="meldung" :meldung="meldung" class="mt-5 rounded-xl" />
  <HinweisFeld v-if="fehler" art="fehler" :meldung="fehler" class="mt-5 rounded-xl" />

  <div v-if="ohneProfil" class="karte mt-6 max-w-2xl">
    <h2 class="text-xl">{{ t('helfen.ohneProfilTitel') }}</h2>
    <p class="mt-2 text-grau">{{ t('helfen.ohneProfilText') }}</p>
    <RouterLink :to="{ name: 'helferprofil' }" class="knopf mt-4">{{ t('helfen.profilAnlegen') }}</RouterLink>
  </div>

  <div v-else-if="geladen && profil" class="mt-6 grid items-start gap-6 lg:grid-cols-2">
    <!-- Anfragen, die auf die Antwort warten -->
    <section class="karte p-5" aria-labelledby="offene-titel">
      <h2 id="offene-titel" class="flex items-center gap-2.5 text-[21px]">
        {{ t('helfen.offeneTitel') }}
        <span class="rounded-full bg-tanne px-2.5 py-0.5 text-[13px] text-white">{{ offene.length }}</span>
      </h2>

      <p v-if="offene.length === 0" class="mt-3 text-grau">{{ t('helfen.keineOffenen') }}</p>

      <article
        v-for="anfrage in offene"
        :key="anfrage.vorschlagId"
        class="border-b border-tanne/10 py-4 last:border-0 last:pb-0"
        data-test="offene-anfrage"
      >
        <div class="flex items-center gap-3.5">
          <img v-if="kategorieBild(anfrage.kategorieCode)" :src="kategorieBild(anfrage.kategorieCode)" alt="" width="56" height="56" class="h-14 w-14" />
          <div class="min-w-0 flex-1">
            <h3 class="text-lg">{{ kategorieName(anfrage.kategorieCode, anfrage.kategorie) ?? t('hinweis.anfrage') }}</h3>
            <p class="text-sm text-grau">{{ anfrage.plz }} {{ anfrage.ort }} · {{ abstand(anfrage.distanzMeter) }}</p>
          </div>
        </div>
        <p v-if="anfrage.freitext" class="mt-2.5 rounded-xl bg-white/70 px-3 py-2.5 text-[15px] text-[#33403b] italic">«{{ anfrage.freitext }}»</p>
        <div class="mt-2.5 flex flex-wrap gap-2">
          <PrioritaetsMarke :wert="anfrage.prioritaet" />
          <span v-if="anfrage.zeitfenster" class="chip bg-tanne-blass text-xs text-tanne sm:text-sm"><Ikone name="clock" :groesse="14" />{{ anfrage.zeitfenster }}</span>
          <span class="chip bg-tanne-blass text-xs text-tanne sm:text-sm">
            <Ikone :name="anfrage.bezahlpflichtig ? 'banknote' : 'heart'" :groesse="14" />
            {{ anfrage.bezahlpflichtig ? t('helfen.kostenpflichtig') : t('allgemein.kostenlos') }}
          </span>
        </div>
        <p class="mt-2.5 flex items-center gap-1.5 text-[13.5px] text-grau">
          <Ikone name="lock" :groesse="14" />{{ t('helfen.kontaktNachZusage') }}
        </p>
        <div class="mt-3.5 flex gap-2.5">
          <button type="button" class="knopf flex-1" :disabled="laeuft !== null" @click="antworten(anfrage, true)">
            <Ikone name="check" :groesse="18" />{{ t('helfen.annehmen') }}
          </button>
          <button type="button" class="knopf-leise flex-1" :disabled="laeuft !== null" @click="antworten(anfrage, false)">
            <Ikone name="x" :groesse="18" />{{ t('helfen.ablehnen') }}
          </button>
        </div>
      </article>
    </section>

    <!-- Einsätze nach der Zusage, mit Kontaktdaten der anfragenden Person -->
    <section class="karte p-5" aria-labelledby="einsaetze-titel">
      <h2 id="einsaetze-titel" class="flex items-center gap-2.5 text-[21px]">
        {{ t('helfen.einsaetzeTitel') }}
        <span class="rounded-full bg-tanne px-2.5 py-0.5 text-[13px] text-white">{{ einsaetze.length }}</span>
      </h2>

      <p v-if="einsaetze.length === 0" class="mt-3 text-grau">{{ t('helfen.keineEinsaetze') }}</p>

      <article
        v-for="einsatz in einsaetze"
        :key="einsatz.anfrageId"
        class="border-b border-tanne/10 py-4 last:border-0 last:pb-0"
        data-test="einsatz"
      >
        <div class="flex flex-wrap items-center gap-3.5">
          <img v-if="kategorieBild(einsatz.kategorieCode)" :src="kategorieBild(einsatz.kategorieCode)" alt="" width="56" height="56" class="h-14 w-14" />
          <div class="min-w-0 flex-1">
            <h3 class="text-lg">{{ kategorieName(einsatz.kategorieCode, einsatz.kategorie) ?? t('hinweis.anfrage') }}</h3>
            <p class="text-sm text-grau">{{ einsatz.plz }} {{ einsatz.ort }} · {{ t('helfen.angenommenAm', { zeit: zeit(einsatz.angenommenAm) }) }}</p>
          </div>
          <StatusMarke :wert="einsatz.status" />
        </div>
        <dl v-if="einsatz.kontakt" class="mt-3 grid gap-2 rounded-xl border border-[#cfe7da] bg-[#f3faf6] px-3.5 py-3 text-[14.5px] sm:grid-cols-2">
          <div><dt class="font-titel font-semibold text-tanne">{{ t('vermittlung.name') }}</dt><dd>{{ einsatz.kontakt.name }}</dd></div>
          <div v-if="einsatz.kontakt.telefon">
            <dt class="font-titel font-semibold text-tanne">{{ t('vermittlung.telefon') }}</dt>
            <dd><a :href="`tel:${einsatz.kontakt.telefon}`" class="underline underline-offset-2">{{ telefonAnzeigen(einsatz.kontakt.telefon) }}</a></dd>
          </div>
          <div>
            <dt class="font-titel font-semibold text-tanne">{{ t('vermittlung.eMail') }}</dt>
            <dd><a :href="`mailto:${einsatz.kontakt.eMail}`" class="break-all underline underline-offset-2">{{ einsatz.kontakt.eMail }}</a></dd>
          </div>
          <div v-if="einsatz.kontakt.adresse"><dt class="font-titel font-semibold text-tanne">{{ t('vermittlung.adresse') }}</dt><dd>{{ einsatz.kontakt.adresse }}</dd></div>
        </dl>
        <!-- Nach dem Abschluss: Kontaktdaten und Adresse nur bis zum Ende der Frist -->
        <p v-if="einsatz.kontaktBis" class="mt-2 flex items-center gap-1.5 text-sm text-grau" data-test="kontakt-bis">
          <Ikone name="lock" :groesse="14" />{{ einsatz.kontakt
            ? t('vermittlung.kontaktBis', { datum: datum(einsatz.kontaktBis) })
            : t('vermittlung.kontaktAbgelaufen', { datum: datum(einsatz.kontaktBis) }) }}
        </p>
        <p v-if="einsatz.freitext" class="mt-2.5 text-[15px] text-[#33403b] italic">«{{ einsatz.freitext }}»</p>

        <!-- Nach dem Abschluss: Abrechnung, Beanstandung und Bewertung der anfragenden Person -->
        <dl v-if="einsatz.status === 5" class="mt-3 space-y-2.5 rounded-xl border border-tanne/10 bg-white/70 px-3.5 py-3 text-[14.5px]" data-test="abschluss">
          <div v-if="einsatz.bezahlpflichtig">
            <dt class="flex items-center gap-1.5 font-titel font-semibold text-tanne"><Ikone name="receipt" :groesse="16" />{{ t('abschluss.abrechnung') }}</dt>
            <dd>{{ t('abschluss.abrechnungText', { wert: franken(einsatz.auftragswert), gebuehr: franken(einsatz.vermittlungsgebuehr), satz: zahl(einsatz.gebuehrensatz) }) }}</dd>
          </div>
          <div v-else>
            <dt class="font-titel font-semibold text-tanne">{{ t('abschluss.titel') }}</dt>
            <dd>{{ t('abschluss.erledigtOhneBetrag', { zeit: zeit(einsatz.erledigtAm) }) }}</dd>
          </div>
          <div v-if="einsatz.beanstandetAm" class="rounded-lg border border-[#f0d9c4] bg-[#fbf1e7] px-3 py-2" data-test="beanstandung">
            <dt class="flex items-center gap-1.5 font-titel font-semibold text-[#8a4a14]"><Ikone name="flag" :groesse="16" />{{ t('abschluss.beanstandung') }}</dt>
            <dd>«{{ einsatz.beanstandungsgrund }}»</dd>
            <!-- Nach der Klärung durch die Koordination steht hier, wann sie geklärt wurde -->
            <dd class="mt-1 text-sm text-grau" data-test="beanstandung-stand">
              {{ einsatz.beanstandungGeklaertAm
                ? t('abschluss.koordinationGeklaert', { zeit: zeit(einsatz.beanstandungGeklaertAm) })
                : t('abschluss.koordinationMeldetSich') }}
            </dd>
          </div>
          <div v-if="einsatz.bewertungSterne" data-test="bewertung">
            <dt class="font-titel font-semibold text-tanne">{{ t('abschluss.bewertung') }}</dt>
            <dd class="flex flex-wrap items-center gap-2">
              <SternBewertung :model-value="einsatz.bewertungSterne" :groesse="18" />
              <span>{{ t('abschluss.sterneVon5', { sterne: einsatz.bewertungSterne }, einsatz.bewertungSterne) }}</span>
            </dd>
            <dd v-if="einsatz.bewertungText" class="mt-1 text-grau italic">«{{ einsatz.bewertungText }}»</dd>
          </div>
        </dl>

        <!-- Abschluss melden: bei kostenpflichtigen Kategorien mit Auftragswert und Vorschau der Gebühr -->
        <form
          v-if="abschlussFuer === einsatz.anfrageId"
          class="mt-3.5 rounded-xl border-l-4 border-tanne bg-tanne-blass px-4 py-4"
          data-test="abschluss-melden"
          @submit.prevent="abschliessen(einsatz)"
        >
          <template v-if="einsatz.bezahlpflichtig">
            <label :for="`wert-${einsatz.anfrageId}`" class="etikett">{{ t('abschluss.auftragswertFeld') }}</label>
            <input
              :id="`wert-${einsatz.anfrageId}`"
              v-model="auftragswertEingabe"
              class="feld max-w-[200px]"
              inputmode="decimal"
              placeholder="180.00"
              autocomplete="off"
              @input="abschlussFehler = ''"
            />
            <p class="mt-2 text-sm" aria-live="polite" data-test="gebuehr-vorschau">
              {{ t('abschluss.gebuehrVorschau', { satz: zahl(einsatz.gebuehrensatz) }) }}
              <strong>{{ gebuehrVorschau(einsatz) === null ? '–' : franken(gebuehrVorschau(einsatz)) }}</strong>
            </p>
            <p class="mt-1 text-sm text-grau">{{ t('abschluss.betragHinweis') }}</p>
          </template>
          <p v-else class="text-sm">{{ t('abschluss.kostenlosMelden') }}</p>

          <HinweisFeld v-if="abschlussFehler" art="fehler" :meldung="abschlussFehler" class="mt-3 rounded-xl" />

          <div class="mt-4 flex flex-wrap gap-2.5">
            <button type="submit" class="knopf" :disabled="laeuft !== null">
              <Ikone name="circle-check" :groesse="18" />{{ t('abschluss.abschlussMelden') }}
            </button>
            <button type="button" class="knopf-leise" @click="abschlussFuer = null">{{ t('abschluss.abbrechen') }}</button>
          </div>
        </form>

        <div class="mt-3.5 flex flex-wrap gap-2.5">
          <a v-if="einsatz.kontakt?.telefon" :href="`tel:${einsatz.kontakt.telefon}`" class="knopf flex-1 px-4 whitespace-nowrap">
            <Ikone name="phone" :groesse="18" />{{ t('vermittlung.anrufen') }}
          </a>
          <button v-if="einsatz.status === 3" type="button" class="knopf-leise flex-1 px-4 whitespace-nowrap" :disabled="laeuft !== null" @click="unterwegs(einsatz)">
            <Ikone name="car" :groesse="18" />{{ t('helfen.unterwegs') }}
          </button>
          <button
            v-if="(einsatz.status === 3 || einsatz.status === 4) && abschlussFuer !== einsatz.anfrageId"
            type="button"
            class="knopf-leise flex-1 px-4 whitespace-nowrap"
            :disabled="laeuft !== null"
            @click="abschlussOeffnen(einsatz)"
          >
            <Ikone name="circle-check" :groesse="18" />{{ t('abschluss.erledigt') }}
          </button>
          <button
            v-if="mitChat(einsatz)"
            type="button"
            class="knopf-leise flex-1 px-4 whitespace-nowrap"
            :aria-expanded="Boolean(chatOffen[einsatz.anfrageId])"
            @click="chatOffen[einsatz.anfrageId] = !chatOffen[einsatz.anfrageId]"
          >
            <Ikone name="message-circle" :groesse="18" />{{ chatOffen[einsatz.anfrageId] ? t('chat.ausblenden') : t('chat.titel') }}
          </button>
        </div>
        <ChatFenster
          v-if="mitChat(einsatz) && chatOffen[einsatz.anfrageId]"
          :anfrage-id="einsatz.anfrageId"
          :schreibbar="einsatz.status === 3 || einsatz.status === 4"
          class="mt-3.5"
        />
      </article>
    </section>
  </div>

  <p v-if="profil" class="auf-foto mt-4 flex items-center gap-2 text-sm">
    <Ikone name="bell-ring" :groesse="16" />{{ t('helfen.offenLassen') }}
  </p>
</template>
