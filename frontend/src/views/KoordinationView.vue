<script setup>
import { computed, onMounted, ref, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import { kultur } from '../i18n';
import { holen, senden } from '../api/klient';
import { franken, zahl } from '../api/betrag';
import { anzeigen as telefonAnzeigen } from '../api/telefon';
import { kategorieName } from '../api/datentexte';
import { useKonto } from '../stores/konto';
import { useHinweise } from '../stores/hinweise';
import HinweisFeld from '../components/HinweisFeld.vue';
import PrioritaetsMarke from '../components/PrioritaetsMarke.vue';
import Ikone from '../components/Ikone.vue';

const konto = useKonto();
const hinweise = useHinweise();
const { t } = useI18n();

const uebersicht = ref(null);
const offene = ref([]);
const profile = ref([]);
const protokoll = ref([]);
const bemerkungen = ref({});
const geladen = ref(false);
const meldung = ref('');
const fehler = ref('');
const laeuft = ref(null);

// Sperre: gewähltes Profil, Grund und Suche in der Liste
const sperrenFuer = ref(null);
const sperrgrund = ref('');
const suche = ref('');
const hoechstensProfile = 25;

function zeit(wert) {
  return new Date(wert).toLocaleString(kultur(), { dateStyle: 'medium', timeStyle: 'short' });
}

const kategorie = (zeile) => (zeile.kategorieCode ? kategorieName(zeile.kategorieCode, zeile.kategorie) : t('meineAnfragen.ohneKategorie'));

// Übersicht, offene Nachweise, Helferprofile und Protokoll der eigenen Region; die Region ergibt sich aus der Anmeldung
async function laden() {
  try {
    [uebersicht.value, offene.value, profile.value, protokoll.value] = await Promise.all([
      holen('/koordination/uebersicht', konto.token),
      holen('/verifizierungen/offen', konto.token),
      holen('/koordination/helferprofile', konto.token),
      holen('/protokoll?anzahl=25', konto.token)
    ]);
  } catch (problem) {
    fehler.value = problem.message;
  } finally {
    geladen.value = true;
  }
}

onMounted(laden);

// Neue Übergabe an die Koordination oder neue Beanstandung: ohne Neuladen der Seite auf den neuen Stand
watch(
  () => hinweise.letzter,
  (hinweis) => {
    if (['an-koordination', 'beanstandet'].includes(hinweis?.art)) {
      laden();
    }
  }
);

const beiKoordination = computed(() => uebersicht.value?.offeneAnfragen.filter((a) => a.anKoordinationAm) ?? []);
const ohneZusage = computed(() => uebersicht.value?.offeneAnfragen.filter((a) => !a.anKoordinationAm) ?? []);
const handlungsbedarf = computed(() => beiKoordination.value.length + (uebersicht.value?.beanstandungen.length ?? 0));

const zahlen = computed(() => {
  const u = uebersicht.value;
  return u
    ? [
        { titel: t('koordination.zahlBeiKoordination'), wert: u.anzahlBeiKoordination, ikone: 'triangle-alert', hervorheben: u.anzahlBeiKoordination > 0 },
        { titel: t('koordination.zahlBeanstandungen'), wert: u.anzahlBeanstandungen, ikone: 'flag', hervorheben: u.anzahlBeanstandungen > 0 },
        { titel: t('koordination.zahlOffen'), wert: u.anzahlOffen, ikone: 'clock' },
        { titel: t('koordination.zahlLaufend'), wert: u.anzahlLaufend, ikone: 'car' },
        { titel: t('koordination.zahlNachweise'), wert: u.anzahlNachweise, ikone: 'shield-check' }
      ]
    : [];
});

// Gesperrte Profile zuerst (so liefert die Schnittstelle), dann nach Name; die Suche prüft Name, Postleitzahl und Ort
const gefundeneProfile = computed(() => {
  const begriff = suche.value.trim().toLowerCase();
  return begriff
    ? profile.value.filter((p) => `${p.name} ${p.plz} ${p.ort}`.toLowerCase().includes(begriff))
    : profile.value;
});
const sichtbareProfile = computed(() => gefundeneProfile.value.slice(0, hoechstensProfile));

// Schritte der Koordination; danach zeigt die Seite den neuen Stand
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

const entscheiden = (id, freigeben) =>
  ausfuehren(id, async () => {
    await senden(`/verifizierungen/${id}/entscheid`, { freigeben, bemerkung: bemerkungen.value[id]?.trim() || null }, konto.token);
    delete bemerkungen.value[id];
    return freigeben ? t('koordination.freigegeben') : t('koordination.abgelehnt');
  });

const geklaert = (zeile) =>
  ausfuehren(zeile.anfrageId, async () => {
    await senden(`/koordination/anfragen/${zeile.anfrageId}/beanstandung/geklaert`, undefined, konto.token);
    return t('koordination.geklaertMeldung');
  });

function sperrenOeffnen(profil) {
  sperrenFuer.value = profil.id;
  sperrgrund.value = '';
  fehler.value = '';
}

function sperren(profil) {
  if (sperrgrund.value.trim().length < 5) {
    fehler.value = t('koordination.grundZuKurz');
    meldung.value = '';
    return;
  }
  return ausfuehren(profil.id, async () => {
    await senden(`/koordination/helferprofile/${profil.id}/sperre`, { grund: sperrgrund.value.trim() }, konto.token);
    sperrenFuer.value = null;
    sperrgrund.value = '';
    return t('koordination.gesperrtMeldung', { name: profil.name });
  });
}

const entsperren = (profil) =>
  ausfuehren(profil.id, async () => {
    await senden(`/koordination/helferprofile/${profil.id}/sperre`, undefined, konto.token, 'DELETE');
    return t('koordination.entsperrtMeldung', { name: profil.name });
  });
</script>

<template>
  <h1 class="text-3xl">{{ t('koordination.titel', { region: konto.regionName }) }}</h1>
  <p class="mt-1 text-grau">{{ t('koordination.einleitung') }}</p>

  <ul v-if="uebersicht" class="mt-5 grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-5" data-test="kennzahlen">
    <li
      v-for="eintrag in zahlen"
      :key="eintrag.titel"
      class="rounded-2xl border bg-white px-4 py-3"
      :class="eintrag.hervorheben ? 'border-rost/50' : 'border-[#eef1ec]'"
    >
      <span class="flex items-center gap-1.5 text-sm text-grau">
        <Ikone :name="eintrag.ikone" :groesse="15" />{{ eintrag.titel }}
      </span>
      <b class="mt-1 block font-titel text-3xl" :class="eintrag.hervorheben ? 'text-rost' : 'text-tanne'">{{ eintrag.wert }}</b>
    </li>
  </ul>

  <HinweisFeld v-if="meldung" :meldung="meldung" class="mt-4" />
  <HinweisFeld v-if="fehler" art="fehler" :meldung="fehler" class="mt-4" />

  <p v-if="!geladen" class="mt-6 text-grau">{{ t('allgemein.laden') }}</p>

  <template v-if="uebersicht">
    <!-- Handlungsbedarf: Anfragen bei der Koordination und beanstandete Beträge, mit den Kontakten für Rückfragen -->
    <section class="mt-8" aria-labelledby="handlungsbedarf-titel" data-test="handlungsbedarf">
      <h2 id="handlungsbedarf-titel" class="text-2xl">{{ t('koordination.handlungsbedarf') }}</h2>
      <p v-if="handlungsbedarf === 0" class="karte mt-3 text-grau">{{ t('koordination.keinHandlungsbedarf') }}</p>
      <p v-else class="mt-1 text-sm text-grau">{{ t('koordination.kontaktHinweis') }}</p>

      <ul class="mt-3 space-y-3">
        <li v-for="zeile in beiKoordination" :key="zeile.id" class="karte border-l-[5px] border-l-rost" data-test="bei-koordination">
          <div class="flex flex-wrap items-center gap-2">
            <span class="chip bg-[#fbeee6] text-xs text-rost sm:text-sm"><Ikone name="triangle-alert" :groesse="14" />{{ t('koordination.ohneZusageTitel') }}</span>
            <PrioritaetsMarke :wert="zeile.prioritaet" />
          </div>
          <h3 class="mt-2 text-xl">{{ kategorie(zeile) }} · {{ zeile.plz }} {{ zeile.ort }}</h3>
          <p v-if="zeile.freitext" class="mt-1 text-grau">«{{ zeile.freitext }}»</p>
          <p class="mt-1 text-sm text-grau">
            {{ t('koordination.seit', { zeit: zeit(zeile.anKoordinationAm) }) }} ·
            {{ t('koordination.angefragt', { angefragt: zeile.anzahlAngefragt, vorschlaege: zeile.anzahlVorschlaege }) }}
          </p>
          <p v-if="zeile.anfragende" class="mt-3 flex flex-wrap items-center gap-x-3 gap-y-1">
            <span class="text-sm text-grau">{{ t('koordination.anfragende') }}</span>
            <b>{{ zeile.anfragende.name }}</b>
            <a v-if="zeile.anfragende.telefon" :href="`tel:${zeile.anfragende.telefon}`" class="inline-flex items-center gap-1 font-semibold text-tanne-hell underline">
              <Ikone name="phone" :groesse="15" />{{ telefonAnzeigen(zeile.anfragende.telefon) }}
            </a>
            <span v-else class="text-sm text-grau">{{ t('koordination.keinTelefon') }}</span>
          </p>
        </li>

        <li v-for="zeile in uebersicht.beanstandungen" :key="zeile.anfrageId" class="karte border-l-[5px] border-l-rost" data-test="beanstandung">
          <span class="chip bg-[#fbeee6] text-xs text-rost sm:text-sm"><Ikone name="flag" :groesse="14" />{{ t('koordination.beanstandungTitel') }}</span>
          <h3 class="mt-2 text-xl">{{ kategorie(zeile) }} · {{ zeile.plz }} {{ zeile.ort }}</h3>
          <p class="mt-1">
            {{ t('abschluss.abrechnungText', { wert: franken(zeile.auftragswert), gebuehr: franken(zeile.vermittlungsgebuehr ?? 0), satz: zahl(zeile.gebuehrensatz ?? 0) }) }}
          </p>
          <p v-if="zeile.grund" class="mt-1">«{{ zeile.grund }}»</p>
          <p class="mt-1 text-sm text-grau">{{ t('koordination.beanstandetAm', { zeit: zeit(zeile.beanstandetAm) }) }}</p>

          <dl class="mt-3 grid gap-2 sm:grid-cols-2">
            <div v-for="seite in [{ titel: t('koordination.anfragende'), kontakt: zeile.anfragende }, { titel: t('koordination.helfende'), kontakt: zeile.helfende }]" :key="seite.titel">
              <dt class="text-sm text-grau">{{ seite.titel }}</dt>
              <dd v-if="seite.kontakt" class="flex flex-wrap items-center gap-x-3">
                <b>{{ seite.kontakt.name }}</b>
                <a v-if="seite.kontakt.telefon" :href="`tel:${seite.kontakt.telefon}`" class="inline-flex items-center gap-1 font-semibold text-tanne-hell underline">
                  <Ikone name="phone" :groesse="15" />{{ telefonAnzeigen(seite.kontakt.telefon) }}
                </a>
                <span v-else class="text-sm text-grau">{{ t('koordination.keinTelefon') }}</span>
              </dd>
            </div>
          </dl>

          <button type="button" class="knopf-leise mt-4" :disabled="laeuft !== null" @click="geklaert(zeile)">
            <Ikone name="circle-check" :groesse="18" />{{ t('koordination.geklaert') }}
          </button>
        </li>
      </ul>
    </section>

    <!-- Übrige offene Anfragen ohne Zusage, die dringendsten zuerst -->
    <section class="mt-8" aria-labelledby="offene-anfragen-titel" data-test="offene-anfragen">
      <h2 id="offene-anfragen-titel" class="text-2xl">{{ t('koordination.offeneTitel') }}</h2>
      <p v-if="ohneZusage.length === 0" class="karte mt-3 text-grau">{{ t('koordination.keineOffenen') }}</p>
      <template v-else>
        <p v-if="uebersicht.anzahlOffen > uebersicht.offeneAnfragen.length" class="mt-1 text-sm text-grau">
          {{ t('koordination.mehrOffene', { anzahl: uebersicht.offeneAnfragen.length, gesamt: uebersicht.anzahlOffen }) }}
        </p>
        <ul class="mt-3 divide-y divide-kiesel rounded-[20px] border border-[#eef1ec] bg-white">
          <li v-for="zeile in ohneZusage" :key="zeile.id" class="flex flex-wrap items-center gap-x-4 gap-y-1 px-5 py-3" data-test="offene-anfrage">
            <PrioritaetsMarke :wert="zeile.prioritaet" />
            <span class="font-semibold">{{ kategorie(zeile) }}</span>
            <span>{{ zeile.plz }} {{ zeile.ort }}</span>
            <span class="text-sm text-grau">{{ t('koordination.erfasstAm', { zeit: zeit(zeile.erstelltAm) }) }}</span>
            <span class="text-sm text-grau">{{ t('koordination.angefragt', { angefragt: zeile.anzahlAngefragt, vorschlaege: zeile.anzahlVorschlaege }) }}</span>
          </li>
        </ul>
      </template>
    </section>
  </template>

  <section class="mt-8" aria-labelledby="offen-titel">
    <h2 id="offen-titel" class="text-2xl">{{ t('koordination.offen') }}</h2>

    <p v-if="geladen && offene.length === 0" class="karte mt-3 text-grau">{{ t('koordination.nichtsZuPruefen') }}</p>

    <ul class="mt-3 space-y-3">
      <li v-for="eintrag in offene" :key="eintrag.id" class="karte" data-test="pruefung">
        <h3 class="text-xl">
          {{ eintrag.anzeigename }}<template v-if="eintrag.betriebsname"> · {{ eintrag.betriebsname }}</template>
        </h3>
        <p class="mt-1 text-sm text-grau">
          {{ t('koordination.profil', {
            typ: eintrag.typ === 1 ? t('profil.betrieb') : t('profil.privatperson'),
            plz: eintrag.plz,
            ort: eintrag.ort,
            stand: t(`verifizierung.${eintrag.profilstatus}`)
          }) }}
        </p>
        <p class="mt-1 text-sm">
          {{ t(`profil.nachweis.${eintrag.art}`) }} · {{ eintrag.nachweiswert || t('koordination.ohneAngabe') }} ·
          <span class="text-grau">{{ t('koordination.eingereicht', { zeit: zeit(eintrag.eingereichtAm) }) }}</span>
        </p>

        <label :for="`bemerkung-${eintrag.id}`" class="etikett mt-3">{{ t('koordination.bemerkung') }}</label>
        <input :id="`bemerkung-${eintrag.id}`" v-model="bemerkungen[eintrag.id]" class="feld" maxlength="500" />

        <div class="mt-4 flex flex-wrap gap-3">
          <button type="button" class="knopf" :disabled="laeuft !== null" @click="entscheiden(eintrag.id, true)">{{ t('koordination.freigeben') }}</button>
          <button type="button" class="knopf-leise" :disabled="laeuft !== null" @click="entscheiden(eintrag.id, false)">{{ t('koordination.ablehnen') }}</button>
        </div>
      </li>
    </ul>
  </section>

  <!-- Helfende und Betriebe der Region: Profil sperren und Sperre aufheben -->
  <section class="mt-8" aria-labelledby="helfende-titel" data-test="helferprofile">
    <h2 id="helfende-titel" class="text-2xl">{{ t('koordination.helfendeTitel') }}</h2>
    <p class="mt-1 text-sm text-grau">{{ t('koordination.helfendeEinleitung') }}</p>

    <label for="profilsuche" class="etikett mt-3">{{ t('koordination.suchen') }}</label>
    <input id="profilsuche" v-model="suche" type="search" class="feld max-w-md" autocomplete="off" />

    <p v-if="geladen && gefundeneProfile.length === 0" class="karte mt-3 text-grau">{{ t('koordination.keineHelfenden') }}</p>

    <ul class="mt-3 space-y-3">
      <li
        v-for="profil in sichtbareProfile"
        :key="profil.id"
        class="karte"
        :class="profil.verifizierung === 4 ? 'border-l-[5px] border-l-notruf' : ''"
        data-test="helferprofil"
      >
        <div class="flex flex-wrap items-start justify-between gap-3">
          <div>
            <h3 class="text-xl">{{ profil.name }}</h3>
            <p class="mt-1 text-sm text-grau">
              {{ profil.typ === 1 ? t('profil.betrieb') : t('profil.privatperson') }} · {{ profil.plz }} {{ profil.ort }} ·
              {{ t('koordination.einsaetze', { anzahl: profil.anzahlEinsaetze, laufend: profil.laufendeEinsaetze }, profil.anzahlEinsaetze) }}
            </p>
          </div>
          <span
            class="chip text-xs sm:text-sm"
            :class="profil.verifizierung === 4 ? 'bg-[#fbedee] text-notruf' : profil.verifizierung === 2 ? 'bg-erfolg-blass text-erfolg' : 'bg-warten-blass text-warten'"
          >
            <Ikone v-if="profil.verifizierung === 4" name="lock" :groesse="14" />{{ t(`verifizierung.${profil.verifizierung}`) }}
          </span>
        </div>

        <template v-if="profil.verifizierung === 4">
          <p class="mt-2">{{ t('sperre.grund', { grund: profil.sperrgrund }) }}</p>
          <p class="text-sm text-grau">{{ t('koordination.gesperrtSeit', { zeit: zeit(profil.gesperrtAm) }) }}</p>
          <button type="button" class="knopf-leise mt-3" :disabled="laeuft !== null" @click="entsperren(profil)">
            {{ t('koordination.entsperren') }}
          </button>
        </template>

        <form v-else-if="sperrenFuer === profil.id" class="mt-3 rounded-2xl bg-[#fbedee] p-4" novalidate @submit.prevent="sperren(profil)">
          <p class="font-semibold text-notruf">{{ t('koordination.sperrenFrage', { name: profil.name }) }}</p>
          <p class="mt-1 text-sm">{{ t('koordination.sperrenFolgen') }}</p>
          <label :for="`grund-${profil.id}`" class="etikett mt-3">{{ t('koordination.sperrgrund') }}</label>
          <textarea
            :id="`grund-${profil.id}`"
            v-model="sperrgrund"
            class="feld"
            rows="2"
            maxlength="300"
            :placeholder="t('koordination.sperrgrundBeispiel')"
          />
          <div class="mt-3 flex flex-wrap gap-3">
            <button type="submit" class="knopf-dringend" :disabled="laeuft !== null">
              <Ikone name="lock" :groesse="16" />{{ t('koordination.sperrenJa') }}
            </button>
            <button type="button" class="knopf-leise" @click="sperrenFuer = null">{{ t('koordination.abbrechen') }}</button>
          </div>
        </form>

        <button v-else type="button" class="knopf-leise mt-3" @click="sperrenOeffnen(profil)">
          <Ikone name="lock" :groesse="16" />{{ t('koordination.sperren') }}
        </button>
      </li>
    </ul>
    <p v-if="gefundeneProfile.length > hoechstensProfile" class="mt-2 text-sm text-grau">
      {{ t('koordination.mehrHelfende', { anzahl: gefundeneProfile.length - hoechstensProfile }) }}
    </p>
  </section>

  <section class="mt-8" aria-labelledby="protokoll-titel">
    <h2 id="protokoll-titel" class="text-2xl">{{ t('koordination.protokoll') }}</h2>
    <p class="mt-1 text-xs text-grau">{{ t('koordination.protokollHinweis') }}</p>
    <div class="mt-3 overflow-x-auto">
      <table class="w-full border-collapse text-sm">
        <thead>
          <tr class="border-b border-kiesel text-left text-grau">
            <th class="py-2 pr-4 font-medium">{{ t('koordination.zeitpunkt') }}</th>
            <th class="py-2 pr-4 font-medium">{{ t('koordination.aktion') }}</th>
            <th class="py-2 font-medium">{{ t('koordination.detail') }}</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="eintrag in protokoll" :key="eintrag.id" class="border-b border-kiesel">
            <td class="py-2 pr-4 text-grau">{{ zeit(eintrag.zeitpunkt) }}</td>
            <td class="py-2 pr-4">{{ eintrag.aktion }}</td>
            <td class="py-2 text-grau">{{ eintrag.detail || '' }}</td>
          </tr>
        </tbody>
      </table>
    </div>
  </section>
</template>
