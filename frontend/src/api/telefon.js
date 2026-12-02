/// Kostenpflichtige Mehrwertnummern der Schweiz (Anforderung A10). Gleiche Regel wie auf dem Server.
/// Der Hinweistext steht in sprachen/de.json unter «telefon.kostenpflichtig».

const kostenpflichtigeVorwahlen = ['0900', '0901', '0906'];

export function vereinheitlichen(nummer) {
  const ziffern = String(nummer ?? '').replace(/[^\d+]/g, '');
  if (ziffern.startsWith('+41')) {
    return `0${ziffern.slice(3)}`;
  }
  if (ziffern.startsWith('0041')) {
    return `0${ziffern.slice(4)}`;
  }
  return ziffern;
}

export function istKostenpflichtig(nummer) {
  const einheitlich = vereinheitlichen(nummer);
  return kostenpflichtigeVorwahlen.some((vorwahl) => einheitlich.startsWith(vorwahl));
}

/// Schweizer Nummern lesbar anzeigen: «031 555 02 02», auch für Nummern mit +41 oder 0041. Andere Nummern bleiben,
/// wie sie gespeichert sind. Für Links (tel:) gilt weiter die gespeicherte Nummer.
export function anzeigen(nummer) {
  const einheitlich = vereinheitlichen(nummer);
  const teile = /^(0\d{2})(\d{3})(\d{2})(\d{2})$/.exec(einheitlich);
  return teile ? teile.slice(1).join(' ') : String(nummer ?? '').trim();
}
