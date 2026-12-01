import { defineStore } from 'pinia';

const anzeigedauerMs = 12_000;
const hoechstens = 3;
let laufendeNummer = 0;

/// Empfangene Hinweise in Echtzeit. «letzter» meldet jeden neuen Hinweis an die Seiten, die daraufhin ihre Daten
/// neu laden; «sichtbar» sind die eingeblendeten Meldungen, höchstens drei, jede für einige Sekunden.
export const useHinweise = defineStore('hinweise', {
  state: () => ({
    letzter: null,
    sichtbar: []
  }),

  actions: {
    empfangen(hinweis) {
      const eintrag = { ...hinweis, nummer: ++laufendeNummer };
      this.letzter = eintrag;
      this.sichtbar = [eintrag, ...this.sichtbar].slice(0, hoechstens);
      setTimeout(() => this.schliessen(eintrag.nummer), anzeigedauerMs);
    },

    schliessen(nummer) {
      this.sichtbar = this.sichtbar.filter((h) => h.nummer !== nummer);
    },

    leeren() {
      this.letzter = null;
      this.sichtbar = [];
    }
  }
});
