<script setup>
import { ref } from 'vue';
import { useRoute, useRouter, RouterLink } from 'vue-router';
import { useI18n } from 'vue-i18n';
import { useKonto } from '../stores/konto';
import { internesZiel } from '../api/ziel';
import HinweisFeld from '../components/HinweisFeld.vue';
import PasswortFeld from '../components/PasswortFeld.vue';

const konto = useKonto();
const route = useRoute();
const router = useRouter();
const { t } = useI18n();

const eMail = ref('');
const passwort = ref('');
const fehler = ref('');
const laeuft = ref(false);

async function anmelden() {
  fehler.value = '';
  laeuft.value = true;
  try {
    await konto.anmelden(eMail.value.trim(), passwort.value);
    // Jede Rolle landet auf ihrer Arbeitsseite: Anfragen, Helfen (mit Hinweis, falls noch kein Profil besteht) oder
    // Koordination
    const standardziel = konto.istHilfesuchende
      ? { name: 'meine-anfragen' }
      : konto.istHelfende
        ? { name: 'helfen' }
        : konto.istKoordination
          ? { name: 'koordination' }
          : konto.istMandantenadministration
            ? { name: 'konten' }
            : konto.istPlattformbetrieb
              ? { name: 'regionen' }
              : { name: 'startseite' };
    router.push(internesZiel(route.query.weiter) ?? standardziel);
  } catch (problem) {
    fehler.value = problem.message;
  } finally {
    laeuft.value = false;
  }
}
</script>

<template>
  <div class="max-w-md">
    <h1 class="text-3xl">{{ t('anmeldung.titel') }}</h1>

    <form class="karte mt-6 space-y-4" @submit.prevent="anmelden">
      <div>
        <label for="email" class="etikett">{{ t('anmeldung.email') }}</label>
        <input id="email" v-model="eMail" type="email" class="feld" autocomplete="email" required />
      </div>

      <div>
        <label for="passwort" class="etikett">{{ t('anmeldung.passwort') }}</label>
        <PasswortFeld v-model="passwort" kennung="passwort" autocomplete="current-password" />
      </div>

      <HinweisFeld v-if="route.query.abgelaufen && !fehler" art="hinweis" :meldung="t('anmeldung.sitzungAbgelaufen')" />
      <HinweisFeld v-if="fehler" art="fehler" :meldung="fehler" />

      <button type="submit" class="knopf w-full" :disabled="laeuft">
        {{ laeuft ? t('anmeldung.pruefen') : t('anmeldung.knopf') }}
      </button>
    </form>

    <p class="mt-4 text-sm text-grau">
      {{ t('anmeldung.keinKonto') }}
      <RouterLink :to="{ name: 'registrierung', query: route.query }" class="underline underline-offset-2">
        {{ t('anmeldung.registrieren') }}
      </RouterLink>
    </p>
  </div>
</template>
