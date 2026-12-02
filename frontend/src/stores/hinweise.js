import { defineStore } from 'pinia';

const anzeigedauerMs = 12_000;
const hoechstens = 3;
let laufendeNummer = 0;

/// Empfangene Hinweise und Chat-Nachrichten in Echtzeit. «letzter» meldet jeden neuen Hinweis an die Seiten, die
/// daraufhin ihre Daten neu laden; «letzteNachricht» meldet Nachrichten an offene Chats. «sichtbar» sind die
/// eingeblendeten Meldungen, höchstens drei, jede für einige Sekunden; eine Nachricht erscheint dort nur, wenn ihr
/// Chat gerade nicht offen ist.
export const useHinweise = defineStore('hinweise', {
  state: () => ({
    letzter: null,
    letzteNachricht: null,
    sichtbar: [],
    // Anfragen, deren Chat gerade angezeigt wird, mit Anzahl der Ansichten
    offeneChats: {}
  }),

  actions: {
    empfangen(hinweis) {
      this.letzter = this.einblenden(hinweis);
    },

    nachrichtEmpfangen(nachricht) {
      this.letzteNachricht = nachricht;
      if (!nachricht.eigene && !this.offeneChats[nachricht.anfrageId]) {
        this.einblenden({ art: 'nachricht', anfrageId: nachricht.anfrageId });
      }
    },

    chatOeffnen(anfrageId) {
      this.offeneChats[anfrageId] = (this.offeneChats[anfrageId] ?? 0) + 1;
    },

    chatSchliessen(anfrageId) {
      const anzahl = (this.offeneChats[anfrageId] ?? 1) - 1;
      if (anzahl > 0) {
        this.offeneChats[anfrageId] = anzahl;
      } else {
        delete this.offeneChats[anfrageId];
      }
    },

    einblenden(hinweis) {
      const eintrag = { ...hinweis, nummer: ++laufendeNummer };
      this.sichtbar = [eintrag, ...this.sichtbar].slice(0, hoechstens);
      setTimeout(() => this.schliessen(eintrag.nummer), anzeigedauerMs);
      return eintrag;
    },

    schliessen(nummer) {
      this.sichtbar = this.sichtbar.filter((h) => h.nummer !== nummer);
    },

    leeren() {
      this.letzter = null;
      this.letzteNachricht = null;
      this.sichtbar = [];
    }
  }
});
