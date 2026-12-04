/// Texte, die die Schnittstelle auf Deutsch liefert, in der gewählten Sprache: Fehlermeldungen über ihren «code»,
/// Begründungen von Vorschlägen aus den mitgelieferten Werten, die Begründung der Einordnung und der Grund eines
/// Notfall-Stopps. Auf Deutsch gilt der Text der Schnittstelle; fehlt eine Übersetzung, ebenfalls.
import { aktuelleSprache, grundsprache, i18n, kultur } from '../i18n';

const te = (schluessel) => i18n.global.te(schluessel);
const t = (schluessel, werte = {}, anzahl) =>
  anzahl === undefined ? i18n.global.t(schluessel, werte) : i18n.global.t(schluessel, werte, anzahl);
const deutsch = () => aktuelleSprache() === grundsprache;

/// Fehlermeldung eines Problem-Dokuments; «werte» füllt Platzhalter wie {plz} oder {minuten}.
export function fehlerText(inhalt, ersatz) {
  const code = inhalt?.code;
  if (!deutsch() && code && te(`fehler.${code}`)) {
    const werte = inhalt.werte ?? {};
    const anzahl = Object.values(werte).find(Number.isInteger);
    return t(`fehler.${code}`, werte, anzahl);
  }
  return inhalt?.fehler ?? ersatz;
}

function zahl(wert, stellen) {
  return new Intl.NumberFormat(kultur(), { minimumFractionDigits: stellen, maximumFractionDigits: stellen }).format(wert);
}

/// Begründung eines Vorschlags aus Distanz, Fähigkeit, Bewertung, Verfügbarkeit und Einsätzen, mit den aktuellen
/// Werten des Profils, in jeder Sprache gleich aufgebaut.
export function vorschlagBegruendung(eintrag, kategorie) {
  const meter = Math.round(eintrag.distanzMeter ?? 0);
  const teile = [
    meter <= 0
      ? t('begruendung.gleichePlz')
      : meter < 1000
        ? t('begruendung.meter', { meter: zahl(meter, 0) })
        : t('begruendung.km', { km: zahl(Math.round(meter / 100) / 10, 1) })
  ];
  if (kategorie) {
    teile.push(t('begruendung.faehigkeit', { kategorie }));
  }
  teile.push(
    eintrag.anzahlBewertungen > 0
      ? t('begruendung.bewertung', { schnitt: zahl(eintrag.bewertungsschnitt, 1), anzahl: eintrag.anzahlBewertungen }, eintrag.anzahlBewertungen)
      : t('begruendung.keineBewertungen'),
    t('begruendung.verifiziert'),
    eintrag.jetztVerfuegbar ? t('begruendung.verfuegbar') : t('begruendung.nichtVerfuegbar'),
    t('begruendung.einsaetze', { anzahl: eintrag.anzahlEinsaetze }, eintrag.anzahlEinsaetze)
  );
  if (eintrag.partnerBevorzugt) {
    teile.push(t('begruendung.partner'));
  }
  return teile.join(' · ');
}

/// Begründung der Einordnung einer Beschreibung. Das erkannte Wort steht im deutschen Text zwischen « und ».
export function einordnungBegruendung(einordnung, kategorie) {
  const text = einordnung?.begruendung ?? '';
  if (deutsch()) {
    return text;
  }
  const wort = /«([^»]+)»/.exec(text)?.[1] ?? '';
  switch (einordnung?.weg) {
    case 0:
      return t('einordnung.gewaehlt', { kategorie });
    case 1:
      return text.includes('ähnlich') ? t('einordnung.regelAehnlich', { wort }) : t('einordnung.regel', { wort });
    case 2:
      return t('einordnung.ml', { kategorie, aehnlichkeit: zahl(einordnung.konfidenz ?? 0, 2) });
    case 3:
      return t('einordnung.sprachmodell');
    default:
      return einordnung?.kategorieId ? text : t('einordnung.unsicher');
  }
}

/// Grund eines Notfall-Stopps, zum Beispiel «Erkanntes Schlüsselwort: Atemnot».
export function notfallGrund(grund) {
  const wort = /^Erkanntes Schlüsselwort: (.+)$/.exec(grund ?? '')?.[1];
  return !deutsch() && wort ? t('notfall.schluesselwort', { wort }) : grund ?? '';
}
