// Birim etiketleri — mobil src/utils/units.js ile aynı sözlük.
const LABELS: Record<string, string> = {
  Piece: 'Adet',
  KG: 'Kg',
  Kg: 'Kg',
  Gram: 'Gram',
  Litre: 'Litre',
  Box: 'Koli',
  Package: 'Paket',
  Meter: 'Metre',
  SquareMeter: 'm²',
  Ton: 'Ton',
  Roll: 'Rulo',
}

export function unitLabel(unit?: string | null): string {
  if (!unit) return ''
  return LABELS[unit] ?? unit
}
