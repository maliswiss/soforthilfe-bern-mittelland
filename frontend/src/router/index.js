import { createRouter, createWebHistory } from 'vue-router';
import { useKonto } from '../stores/konto';

const routen = [
  { path: '/', name: 'startseite', component: () => import('../views/StartseiteView.vue') },
  { path: '/anmeldung', name: 'anmeldung', component: () => import('../views/AnmeldungView.vue') },
  { path: '/registrierung', name: 'registrierung', component: () => import('../views/RegistrierungView.vue') },
  // Unverbindliche Vorschau, auch ohne Anmeldung
  { path: '/vorschau', name: 'vorschau', component: () => import('../views/VorschauView.vue') },
  {
    path: '/anfrage/erfassen',
    name: 'anfrage-erfassen',
    component: () => import('../views/AnfrageErfassenView.vue'),
    meta: { anmeldung: true, rolle: 'Hilfesuchende' }
  },
  {
    path: '/anfragen',
    name: 'meine-anfragen',
    component: () => import('../views/MeineAnfragenView.vue'),
    meta: { anmeldung: true, rolle: 'Hilfesuchende' }
  },
  {
    path: '/anfragen/:id',
    name: 'anfrage',
    component: () => import('../views/AnfrageView.vue'),
    // Eigene Gestaltung: Karten direkt auf dem Hintergrundbild
    meta: { anmeldung: true, rolle: 'Hilfesuchende', freieFlaeche: true }
  },
  {
    path: '/helfen',
    name: 'helfen',
    component: () => import('../views/HelfenView.vue'),
    meta: { anmeldung: true, rolle: 'Helfende', freieFlaeche: true }
  },
  {
    path: '/helfen/profil',
    name: 'helferprofil',
    component: () => import('../views/HelferProfilView.vue'),
    meta: { anmeldung: true, rolle: 'Helfende' }
  },
  {
    path: '/koordination',
    name: 'koordination',
    component: () => import('../views/KoordinationView.vue'),
    meta: { anmeldung: true, rolle: 'Koordination' }
  },
  {
    path: '/auswertung',
    name: 'auswertung',
    component: () => import('../views/AuswertungView.vue'),
    // Koordination: eigene Region; Plattformbetrieb: alle Regionen
    meta: { anmeldung: true, rolle: ['Koordination', 'Plattformbetrieb'] }
  },
  {
    path: '/sprachen',
    name: 'sprachen',
    component: () => import('../views/SprachenView.vue'),
    meta: { anmeldung: true, rolle: 'Plattformbetrieb' }
  },
  {
    path: '/konten',
    name: 'konten',
    component: () => import('../views/KontenView.vue'),
    // Mandantenadministration: Konten der eigenen Region; Plattformbetrieb: alle Regionen
    meta: { anmeldung: true, rolle: ['Mandantenadministration', 'Plattformbetrieb'] }
  },
  {
    path: '/regionen',
    name: 'regionen',
    component: () => import('../views/RegionenView.vue'),
    meta: { anmeldung: true, rolle: 'Plattformbetrieb' }
  },
  {
    path: '/meine-daten',
    name: 'meine-daten',
    component: () => import('../views/MeineDatenView.vue'),
    // Auskunft und Löschung des eigenen Kontos, in jeder Rolle
    meta: { anmeldung: true }
  },
  { path: '/so-funktioniert-es', name: 'ablauf', component: () => import('../views/AblaufView.vue') },
  // Rechtliches, ohne Anmeldung
  { path: '/impressum', name: 'impressum', component: () => import('../views/ImpressumView.vue') },
  { path: '/nutzungsbedingungen', name: 'nutzungsbedingungen', component: () => import('../views/NutzungsbedingungenView.vue') },
  { path: '/datenschutz', name: 'datenschutz', component: () => import('../views/DatenschutzView.vue') },
  { path: '/notfall', name: 'notfall', component: () => import('../views/NotfallView.vue') },
  // Unbekannte Pfade: Hinweis «Seite nicht gefunden» mit Weg zur Startseite
  { path: '/:pfad(.*)*', name: 'nicht-gefunden', component: () => import('../views/NichtGefundenView.vue') }
];

const router = createRouter({
  history: createWebHistory(),
  routes: routen,
  // Sprungmarken wie «#quellen» führen zum Abschnitt, sonst an den Anfang
  scrollBehavior: (ziel) => (ziel.hash ? { el: ziel.hash } : { top: 0 })
});

// Geschützte Seiten: ohne Anmeldung zur Anmeldung, danach zurück zum gewünschten Ziel.
// Seiten einer bestimmten Rolle führen ohne diese Rolle zur Startseite; die Schnittstelle prüft zusätzlich.
router.beforeEach((ziel) => {
  const konto = useKonto();
  konto.wiederherstellen();

  if (ziel.meta.anmeldung && !konto.angemeldet) {
    return { name: 'anmeldung', query: { weiter: ziel.fullPath } };
  }

  // «rolle» ist eine Rolle oder eine Liste von Rollen, von denen eine genügt
  const rollen = [ziel.meta.rolle ?? []].flat();
  if (rollen.length > 0 && !rollen.some((rolle) => konto.benutzer?.rollen?.includes(rolle))) {
    return { name: 'startseite' };
  }

  return true;
});

export default router;
