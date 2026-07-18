// ─────────────────────────────────────────────────────────────────
// Faz 4C — GS1-128 / GS1 DataMatrix ayrıştırıcı (web)
//
// Mobil eşdeğeri: NutriStockMobile/src/utils/gs1.js (aynı mantık).
// Depo kabulünde USB barkod tarayıcısı (klavye gibi yazar) ya da elle
// yapıştırılan GS1 dizesini Application Identifier alanlarına ayırır:
// GTIN (01), parti/lot (10), son kullanma (17), miktar (30/37/3xxn).
// Hem FNC1 (GS=\x1d) hem "(01)...(17)..." parantezli biçimi destekler.
// ─────────────────────────────────────────────────────────────────

const GS = String.fromCharCode(29);

const AI2: Record<string, number | 'var'> = {
  '00': 18, '01': 14, '02': 14,
  '10': 'var', '11': 6, '12': 6, '13': 6, '15': 6, '16': 6, '17': 6,
  '20': 2, '21': 'var', '22': 'var',
  '30': 'var', '37': 'var',
};
const AI3: Record<string, number | 'var'> = {
  '240': 'var', '241': 'var', '242': 'var', '250': 'var', '251': 'var',
  '253': 'var', '254': 'var', '400': 'var', '401': 'var', '410': 13, '414': 13,
};

interface AiDef { ai: string; aiLen: number; valLen: number | 'var'; decimals?: number; measure?: boolean }

function detectAi(s: string, pos: number): AiDef | null {
  const four = s.substr(pos, 4);
  if (/^3[1-6]\d\d$/.test(four)) {
    return { ai: four, aiLen: 4, valLen: 6, decimals: parseInt(four.charAt(3), 10), measure: true };
  }
  const three = s.substr(pos, 3);
  if (Object.prototype.hasOwnProperty.call(AI3, three)) {
    return { ai: three, aiLen: 3, valLen: AI3[three] };
  }
  const two = s.substr(pos, 2);
  if (Object.prototype.hasOwnProperty.call(AI2, two)) {
    return { ai: two, aiLen: 2, valLen: AI2[two] };
  }
  return null;
}

export function parseGs1Date(v: string): Date | null {
  if (!/^\d{6}$/.test(v)) return null;
  const yy = parseInt(v.substr(0, 2), 10);
  const mm = parseInt(v.substr(2, 2), 10);
  const dd = parseInt(v.substr(4, 2), 10);
  if (mm < 1 || mm > 12) return null;
  const year = 2000 + yy;
  // Yerel öğlen: gece-yarısı UTC'ye çevrilince gün kaymasın.
  if (dd === 0) return new Date(year, mm, 0, 12, 0, 0);
  return new Date(year, mm - 1, dd, 12, 0, 0);
}

interface AiVal { value: string; decimals?: number; measure?: boolean }

function extractAis(raw: string): Record<string, AiVal> {
  let s = String(raw || '');
  if (s.charAt(0) === ']') s = s.substr(3);
  s = s.replace(new RegExp('^' + GS + '+'), '');

  if (s.indexOf('(') !== -1) {
    let out = '';
    const re = /\((\d{2,4})\)([^(]*)/g;
    let m: RegExpExecArray | null;
    while ((m = re.exec(s)) !== null) {
      out += m[1] + m[2] + GS;
    }
    s = out;
  }

  const ais: Record<string, AiVal> = {};
  let pos = 0;
  let guard = 0;
  while (pos < s.length && guard++ < 64) {
    if (s.charAt(pos) === GS) { pos++; continue; }
    const d = detectAi(s, pos);
    if (!d) break;
    const start = pos + d.aiLen;
    let value: string;
    if (d.valLen === 'var') {
      const gsIdx = s.indexOf(GS, start);
      const end = gsIdx === -1 ? s.length : gsIdx;
      value = s.substring(start, end);
      pos = gsIdx === -1 ? end : end + 1;
    } else {
      value = s.substr(start, d.valLen);
      pos = start + d.valLen;
      if (s.charAt(pos) === GS) pos++;
    }
    ais[d.ai] = { value, decimals: d.decimals, measure: d.measure };
  }
  return ais;
}

export interface Gs1Result {
  isGs1: boolean;
  raw: string;
  gtin?: string;
  lot?: string;
  serial?: string;
  expiry?: Date;
  productionDate?: Date;
  quantity?: number;
}

export function parseGs1(raw: string): Gs1Result {
  const ais = extractAis(raw);
  const keys = Object.keys(ais);
  const isGs1 = keys.length > 0 && !!(ais['01'] || ais['10'] || ais['17'] || ais['21']);
  if (!isGs1) return { isGs1: false, raw: String(raw || '') };

  const result: Gs1Result = { isGs1: true, raw: String(raw || '') };
  if (ais['01']) result.gtin = ais['01'].value;
  if (ais['10']) result.lot = ais['10'].value;
  if (ais['21']) result.serial = ais['21'].value;
  if (ais['17']) result.expiry = parseGs1Date(ais['17'].value) || undefined;
  if (ais['15'] && !result.expiry) result.expiry = parseGs1Date(ais['15'].value) || undefined;
  if (ais['11']) result.productionDate = parseGs1Date(ais['11'].value) || undefined;

  if (ais['30']) {
    const q = parseInt(ais['30'].value, 10);
    if (!isNaN(q)) result.quantity = q;
  } else if (ais['37']) {
    const q2 = parseInt(ais['37'].value, 10);
    if (!isNaN(q2)) result.quantity = q2;
  } else {
    const measureKey = keys.filter((k) => ais[k].measure)[0];
    if (measureKey) {
      const mv = parseInt(ais[measureKey].value, 10);
      const dec = ais[measureKey].decimals || 0;
      if (!isNaN(mv)) result.quantity = mv / Math.pow(10, dec);
    }
  }
  return result;
}

export default parseGs1;
