// Bilder der Kategorien (3D-Ikonen von 3dicons, CC0, und eigene Grafik für die Pannenhilfe). Vite liefert sie mit
// Prüfsumme im Namen aus; unbekannte Kategorien erhalten kein Bild.
const kategorien = import.meta.glob('../assets/kategorien/*.webp', { eager: true, import: 'default' });

export function kategorieBild(code) {
  return code ? kategorien[`../assets/kategorien/${code}.webp`] ?? null : null;
}
