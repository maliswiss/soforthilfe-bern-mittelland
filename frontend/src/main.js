import { createApp } from 'vue';
import { createPinia } from 'pinia';
import App from './App.vue';
import router from './router';
import { i18n, gewuenschteSprache, importierteSprachenLaden, spracheSetzen } from './i18n';
// Schriften werden mit der Anwendung ausgeliefert (kein Abruf bei Drittanbietern).
import '@fontsource/archivo/latin-500.css';
import '@fontsource/archivo/latin-600.css';
import '@fontsource/archivo/latin-700.css';
import '@fontsource/archivo/latin-800.css';
import '@fontsource/source-sans-3/latin-400.css';
import '@fontsource/source-sans-3/latin-500.css';
import '@fontsource/source-sans-3/latin-600.css';
import './style.css';

// Sprache vor dem ersten Anzeigen wählen, damit kein Text in der falschen Sprache aufblitzt
spracheSetzen(gewuenschteSprache(), { merken: false });

const anwendung = createApp(App);
anwendung.use(createPinia());
anwendung.use(i18n);
anwendung.use(router);
anwendung.mount('#app');

// Importierte Sprachen kommen danach; ohne Verbindung bleiben Deutsch und Französisch
importierteSprachenLaden();
