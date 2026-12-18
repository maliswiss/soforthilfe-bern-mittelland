<script setup>
/// Meine Daten: Auskunft über alles, was die Plattform zum eigenen Konto speichert, als Übersicht und als Datei zum
/// Herunterladen, dazu die Löschung des Kontos nach Bestätigung mit dem Passwort. Gilt für jede Rolle; das Konto des
/// Plattformbetriebs wird nicht über die Oberfläche gelöscht.
import { computed, onMounted, ref } from 'vue';
import { useI18n } from 'vue-i18n';
import { useRouter } from 'vue-router';
import { holen, senden } from '../api/klient';
import { kultur } from '../i18n';
import { anzeigen as telefonAnzeigen } from '../api/telefon';
import { regionKurzname, useKonto } from '../stores/konto';
import HinweisFeld from '../components/HinweisFeld.vue';
import PasswortFeld from '../components/PasswortFeld.vue';
import Ikone from '../components/Ikone.vue';

const konto = useKonto();
const router = useRouter();
const { t } = useI18n();

const daten = ref(null);
const fehler = ref('');
const passwort = ref('');
const bestaetigt = ref(false);
const loeschFehler = ref('');
const loescht = ref(false);

// Was beim Löschen geschieht, in dieser Reihenfolge
const folgen = ['name', 'offen', 'abgeschlossen', 'profil', 'laufend'];

onMounted(async () => {
  try {
    daten.value = await holen('/konten/ich/daten', konto.token);
  } catch (problem) {
    fehler.value = problem.message;
  }
});

const datum = (wert) => new Date(wert).toLocaleDateString(kultur(), { dateStyle: 'medium' });
const umfang = computed(() => {
  const d = daten.value;
  if (!d) return [];
  return [
    t('meineDaten.anzahlAnfragen', { anzahl: d.anfragen.length }, d.anfragen.length),
    t('meineDaten.anzahlEinsaetze', { anzahl: d.einsaetze.length }, d.einsaetze.length),
    t('meineDaten.anzahlNachrichten', { anzahl: d.nachrichten.length }, d.nachrichten.length),
    t('meineDaten.anzahlNachweise', { anzahl: d.nachweise.length }, d.nachweise.length),
    t('meineDaten.anzahlBewertungen', { anzahl: d.erhalteneBewertungen.length }, d.erhalteneBewertungen.length)
  ];
});

// Alle Angaben als JSON-Datei, so wie die Schnittstelle sie liefert
function herunterladen() {
  const datei = new Blob([JSON.stringify(daten.value, null, 2)], { type: 'application/json;charset=utf-8' });
  const link = document.createElement('a');
  link.href = URL.createObjectURL(datei);
  link.download = `meine-daten-${new Date().toISOString().slice(0, 10)}.json`;
  link.click();
  URL.revokeObjectURL(link.href);
}

async function loeschen() {
  loeschFehler.value = '';
  if (!bestaetigt.value) {
    loeschFehler.value = t('meineDaten.fehlerBestaetigen');
    return;
  }
  if (!passwort.value) {
    loeschFehler.value = t('meineDaten.fehlerPasswort');
    return;
  }
  loescht.value = true;
  try {
    await senden('/konten/ich', { passwort: passwort.value }, konto.token, 'DELETE');
    konto.abmelden();
    await router.push({ name: 'startseite', query: { konto: 'geloescht' } });
  } catch (problem) {
    loeschFehler.value = problem.message;
  } finally {
    loescht.value = false;
  }
}
</script>

<template>
  <h1 class="text-3xl">{{ t('meineDaten.titel') }}</h1>
  <p class="mt-1 max-w-lesen text-grau">{{ t('meineDaten.einleitung') }}</p>

  <HinweisFeld v-if="fehler" art="fehler" :meldung="fehler" class="mt-4" />
  <p v-else-if="!daten" class="mt-6 text-grau">{{ t('allgemein.laden') }}</p>

  <template v-if="daten">
    <section class="karte mt-6 max-w-2xl" aria-labelledby="meine-daten-konto">
      <h2 id="meine-daten-konto" class="text-2xl">{{ t('meineDaten.konto') }}</h2>
      <dl class="mt-3 grid gap-3 sm:grid-cols-2" data-test="konto">
        <div><dt class="etikett">{{ t('meineDaten.name') }}</dt><dd>{{ daten.konto.anzeigename }}</dd></div>
        <div><dt class="etikett">{{ t('meineDaten.eMail') }}</dt><dd class="break-all">{{ daten.konto.eMail }}</dd></div>
        <div><dt class="etikett">{{ t('meineDaten.telefon') }}</dt><dd>{{ daten.konto.telefon ? telefonAnzeigen(daten.konto.telefon) : t('meineDaten.keineAngabe') }}</dd></div>
        <div><dt class="etikett">{{ t('meineDaten.rolle') }}</dt><dd>{{ t(`rollen.${daten.konto.rolle}`) }}</dd></div>
        <div v-if="daten.konto.region"><dt class="etikett">{{ t('meineDaten.region') }}</dt><dd>{{ regionKurzname(daten.konto.region) }}</dd></div>
        <div><dt class="etikett">{{ t('meineDaten.seit') }}</dt><dd>{{ datum(daten.konto.erstelltAm) }}</dd></div>
      </dl>
    </section>

    <section class="karte mt-4 max-w-2xl" aria-labelledby="meine-daten-umfang">
      <h2 id="meine-daten-umfang" class="text-2xl">{{ t('meineDaten.umfang') }}</h2>
      <ul class="mt-3 list-disc space-y-1 pl-5" data-test="umfang">
        <li v-if="daten.helferprofil">{{ t('meineDaten.profil', { plz: daten.helferprofil.plz, ort: daten.helferprofil.ort }) }}</li>
        <li v-for="zeile in umfang" :key="zeile">{{ zeile }}</li>
      </ul>
      <button type="button" class="knopf mt-4" data-test="herunterladen" @click="herunterladen">
        <Ikone name="download" :groesse="18" />{{ t('meineDaten.herunterladen') }}
      </button>
      <p class="mt-2 text-sm text-grau">{{ t('meineDaten.herunterladenHinweis') }}</p>
      <p class="mt-2 text-sm text-grau">{{ t('meineDaten.protokoll') }}</p>
    </section>

    <section class="karte mt-4 max-w-2xl" aria-labelledby="meine-daten-loeschen">
      <h2 id="meine-daten-loeschen" class="text-2xl">{{ t('meineDaten.loeschenTitel') }}</h2>
      <p v-if="konto.istPlattformbetrieb" class="mt-2">{{ t('meineDaten.plattformbetrieb') }}</p>
      <form v-else class="mt-2 space-y-4" novalidate @submit.prevent="loeschen">
        <p>{{ t('meineDaten.loeschenText') }}</p>
        <ul class="list-disc space-y-1 pl-5 text-[15px]">
          <li v-for="folge in folgen" :key="folge">{{ t(`meineDaten.folgen.${folge}`) }}</li>
        </ul>
        <div>
          <label for="loeschen-passwort" class="etikett">{{ t('meineDaten.passwort') }}</label>
          <PasswortFeld v-model="passwort" kennung="loeschen-passwort" />
        </div>
        <label class="flex items-start gap-2.5">
          <input v-model="bestaetigt" type="checkbox" class="mt-1 h-4 w-4 accent-notruf" />
          <span>{{ t('meineDaten.bestaetigen') }}</span>
        </label>
        <HinweisFeld v-if="loeschFehler" art="fehler" :meldung="loeschFehler" />
        <button type="submit" class="knopf bg-notruf hover:bg-notruf" :disabled="loescht" data-test="konto-loeschen">
          <Ikone name="trash-2" :groesse="18" />{{ loescht ? t('meineDaten.loescht') : t('meineDaten.loeschen') }}
        </button>
      </form>
    </section>
  </template>
</template>
