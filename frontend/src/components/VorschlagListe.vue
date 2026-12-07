<script setup>
/// Vorschläge des Smart-Matchings zu einer Anfrage: Rang, Name, Stand, Begründung, Entfernung, Verfügbarkeit,
/// Punktzahl und bei kostenpflichtigen Kategorien die Preisangaben (Anforderung A9). Die Teilpunkte je Kriterium
/// stehen als Balken und zugeklappt als Zahlen. Solange die Anfrage offen ist, fragt die Person hier einzeln an;
/// nach der Zusage erscheinen die Kontaktdaten der zusagenden Person.
import { useI18n } from 'vue-i18n';
import { vorschlagBegruendung } from '../api/servertexte';
import PreisAngaben from './PreisAngaben.vue';
import Ikone from './Ikone.vue';
import { zahl, zahl2 } from '../api/betrag';
import { anzeigen as telefonAnzeigen } from '../api/telefon';
import { kultur } from '../i18n';

defineProps({
  vorschlaege: { type: Array, required: true },
  // Anfrage noch offen: Anfragen ist möglich
  offen: { type: Boolean, default: false },
  // Kennung des Vorschlags, der gerade angefragt wird
  laeuft: { type: String, default: null },
  // Kategorie der Anfrage in der gewählten Sprache, für die Begründung
  kategorie: { type: String, default: '' }
});

const emit = defineEmits(['anfragen']);
const { t } = useI18n();

// Stand eines Vorschlags: 0 vorgeschlagen, 1 angefragt, 2 zugesagt, 3 abgesagt, 4 nicht mehr aktuell
const standFarbe = ['bg-[#f1f3f0] text-grau', 'bg-warten-blass text-warten', 'bg-erfolg-blass text-erfolg', 'bg-[#fbedee] text-notruf', 'bg-[#f1f3f0] text-[#8b958f]'];

function abstand(meter) {
  if (meter <= 0) {
    return t('anfrage.gleichePlz');
  }
  return meter < 1000
    ? t('anfrage.entfernungMeter', { meter: zahl(meter) })
    : t('anfrage.entfernungKm', { km: zahl(Math.round(meter / 100) / 10) });
}

// Ende der Frist für die Kontaktdaten nach dem Abschluss, als Datum
const datum = (wert) => new Date(wert).toLocaleDateString(kultur(), { dateStyle: 'medium' });
</script>

<template>
  <section aria-labelledby="vorschlaege-titel">
    <h2 id="vorschlaege-titel" class="auf-foto mb-3 text-[22px]">{{ t('anfrage.vorschlaege') }}</h2>

    <p v-if="vorschlaege.length === 0" class="karte text-grau">{{ t('anfrage.keineVorschlaege') }}</p>

    <ol v-else class="space-y-3.5">
      <li
        v-for="vorschlag in vorschlaege"
        :key="vorschlag.id"
        class="karte px-5 py-5 sm:px-6"
        :class="{ 'opacity-60': vorschlag.status === 3 || vorschlag.status === 4 }"
        data-test="vorschlag"
      >
        <div class="flex flex-wrap items-center gap-3.5">
          <span class="grid h-[42px] w-[42px] shrink-0 place-items-center rounded-full bg-tanne font-titel font-extrabold text-white" aria-hidden="true">
            {{ vorschlag.rang }}
          </span>
          <div class="min-w-0 flex-1">
            <h3 class="text-[19px]">{{ vorschlag.rang }}. {{ vorschlag.betriebsname ?? vorschlag.anzeigename }}</h3>
            <p class="text-[14.5px] text-grau">
              {{ vorschlag.typ === 1 ? t('vorschau.betrieb') : t('vorschau.privatperson') }} ·
              {{ abstand(vorschlag.distanzMeter) }} ·
              {{ vorschlag.jetztVerfuegbar ? t('anfrage.verfuegbar') : t('anfrage.nichtVerfuegbar') }}
            </p>
          </div>
          <span class="chip text-xs sm:text-sm" :class="standFarbe[vorschlag.status] ?? standFarbe[0]" data-test="stand">
            {{ t(`vermittlung.stand.${vorschlag.status ?? 0}`) }}
          </span>
          <span class="text-right">
            <b class="block font-titel text-[22px] leading-none text-tanne">{{ zahl2(vorschlag.punktzahl) }}</b>
            <span class="text-xs text-grau">{{ t('anfrage.summe') }}</span>
          </span>
        </div>

        <!-- Teilpunkte als Balken; die Zahlen stehen zugeklappt weiter unten -->
        <div class="mt-4 grid grid-cols-3 gap-2.5 sm:grid-cols-5" aria-hidden="true">
          <div v-for="k in vorschlag.kriterien" :key="k.kriterium" class="text-[12.5px] text-grau">
            {{ t(`anfrage.teil.${k.kriterium}`) }}
            <progress class="balken mt-1" max="1" :value="k.teilpunkte"></progress>
          </div>
        </div>

        <p class="mt-3 text-[14.5px] text-[#33403b]">{{ vorschlagBegruendung(vorschlag, kategorie) }}</p>
        <p v-if="vorschlag.partnerBevorzugt" class="mt-1 text-sm">{{ t('anfrage.partner') }}</p>

        <!-- Preisangaben schon vor der Zusage -->
        <PreisAngaben v-if="vorschlag.preis" :preis="vorschlag.preis" class="mt-3 rounded-xl bg-papier px-3.5 py-2.5" />

        <!-- Nach der Zusage: Kontaktdaten der zusagenden Person -->
        <div v-if="vorschlag.kontakt" class="mt-4 rounded-2xl border border-[#cfe7da] bg-[#f3faf6] p-4" data-test="kontakt">
          <dl class="grid gap-3 text-[14.5px] sm:grid-cols-2">
            <div><dt class="font-titel font-semibold text-tanne">{{ t('vermittlung.name') }}</dt><dd>{{ vorschlag.kontakt.name }}</dd></div>
            <div v-if="vorschlag.kontakt.telefon">
              <dt class="font-titel font-semibold text-tanne">{{ t('vermittlung.telefon') }}</dt>
              <dd><a :href="`tel:${vorschlag.kontakt.telefon}`" class="underline underline-offset-2">{{ telefonAnzeigen(vorschlag.kontakt.telefon) }}</a></dd>
            </div>
            <div>
              <dt class="font-titel font-semibold text-tanne">{{ t('vermittlung.eMail') }}</dt>
              <dd><a :href="`mailto:${vorschlag.kontakt.eMail}`" class="break-all underline underline-offset-2">{{ vorschlag.kontakt.eMail }}</a></dd>
            </div>
            <div v-if="vorschlag.kontakt.adresse"><dt class="font-titel font-semibold text-tanne">{{ t('vermittlung.adresse') }}</dt><dd>{{ vorschlag.kontakt.adresse }}</dd></div>
          </dl>
          <a v-if="vorschlag.kontakt.telefon" :href="`tel:${vorschlag.kontakt.telefon}`" class="knopf mt-4">
            <Ikone name="phone" :groesse="18" />{{ t('vermittlung.anrufen') }}
          </a>
          <p v-if="vorschlag.kontaktBis" class="mt-3 text-sm text-grau" data-test="kontakt-bis">
            {{ t('vermittlung.kontaktBis', { datum: datum(vorschlag.kontaktBis) }) }}
          </p>
        </div>
        <!-- Nach dem Abschluss und dem Ende der Frist: keine Kontaktdaten mehr -->
        <p v-else-if="vorschlag.kontaktBis" class="mt-4 flex items-center gap-1.5 border-t border-kiesel pt-4 text-sm text-grau" data-test="kontakt-bis">
          <Ikone name="lock" :groesse="14" />{{ t('vermittlung.kontaktAbgelaufen', { datum: datum(vorschlag.kontaktBis) }) }}
        </p>
        <p v-else class="mt-4 flex items-center gap-1.5 border-t border-kiesel pt-4 text-sm text-grau">
          <Ikone name="lock" :groesse="14" />{{ t('anfrage.telefonNachZusage') }}
        </p>

        <div v-if="offen && vorschlag.status === 0" class="mt-4">
          <button type="button" class="knopf" :disabled="laeuft !== null" @click="emit('anfragen', vorschlag)">
            <Ikone name="send" :groesse="17" />
            {{ vorschlag.typ === 1 ? t('vermittlung.betriebAnfragen') : t('vermittlung.personAnfragen') }}
          </button>
        </div>
        <p v-else-if="vorschlag.status === 1" class="mt-3 flex items-center gap-1.5 text-sm text-grau">
          <Ikone name="send" :groesse="14" />{{ t('vermittlung.gesendet') }}
        </p>

        <!-- Zugeklappt; der Pfeil dreht sich beim Aufklappen -->
        <details class="group mt-3 text-sm">
          <summary class="flex cursor-pointer list-none items-center gap-1 font-semibold text-tanne-hell [&::-webkit-details-marker]:hidden">
            {{ t('anfrage.reihenfolge') }}
            <svg class="h-4 w-4 transition-transform group-open:rotate-180" viewBox="0 0 20 20" fill="currentColor" aria-hidden="true">
              <path d="M5.3 7.3a1 1 0 0 1 1.4 0L10 10.6l3.3-3.3a1 1 0 1 1 1.4 1.4l-4 4a1 1 0 0 1-1.4 0l-4-4a1 1 0 0 1 0-1.4Z" />
            </svg>
          </summary>
          <dl class="mt-2 max-w-xs divide-y divide-kiesel border-y border-kiesel" data-test="kriterien">
            <div v-for="k in vorschlag.kriterien" :key="k.kriterium" class="flex justify-between py-1">
              <dt class="text-grau">{{ t(`anfrage.teil.${k.kriterium}`) }}</dt>
              <dd>{{ zahl2(k.teilpunkte) }}</dd>
            </div>
            <div class="flex justify-between py-1 font-medium">
              <dt>{{ t('anfrage.summe') }}</dt>
              <dd>{{ zahl2(vorschlag.punktzahl) }}</dd>
            </div>
          </dl>
        </details>
      </li>
    </ol>
  </section>
</template>
