import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, apiErrorMessage } from '../lib/api'
import { unitLabel } from '../lib/units'
import { PageHeader, Card, ErrorBanner } from '../components/ui'
import { parseGs1 } from '../utils/gs1'

// ─────────────────────────────────────────────────────────────────
// Stok Girişi (Faz 4C) — web panelinden ürün/parti stok girişi.
// POST /api/Inventory (mobil AddStockScreen ile aynı sözleşme).
//
// GS1-128: USB barkod tarayıcısı barkodu klavye gibi yazıp Enter'a basar;
// ya da elle yapıştırılır. "GS1 Çöz" ile GTIN + parti(lot) + SKT + miktar
// tek adımda forma dağılır. Düz barkod (EAN-13) yalnız barkod alanını doldurur.
// ─────────────────────────────────────────────────────────────────

const UNIT_OPTIONS = ['Piece', 'Kg', 'Gram', 'Litre', 'Box', 'Package', 'Meter', 'SquareMeter', 'Ton', 'Roll']

function toDateInput(d: Date): string {
  const y = d.getFullYear()
  const m = String(d.getMonth() + 1).padStart(2, '0')
  const day = String(d.getDate()).padStart(2, '0')
  return `${y}-${m}-${day}`
}

export default function StokGirisiPage() {
  const nav = useNavigate()

  const [barcode, setBarcode] = useState('')
  const [lotNumber, setLotNumber] = useState('')
  const [name, setName] = useState('')
  const [quantity, setQuantity] = useState('')
  const [unit, setUnit] = useState('Piece')
  const [unitPrice, setUnitPrice] = useState('')
  const [purchasePrice, setPurchasePrice] = useState('')
  const [location, setLocation] = useState('')
  const [expiration, setExpiration] = useState('')

  const [scanInfo, setScanInfo] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [okMsg, setOkMsg] = useState('')

  // Barkod alanındaki değeri GS1 olarak çözmeyi dene, forma dağıt.
  function applyGs1(raw: string) {
    const g = parseGs1(raw)
    if (!g.isGs1) { setScanInfo(''); return }
    if (g.gtin) setBarcode(g.gtin)
    if (g.lot) setLotNumber(g.lot)
    if (g.expiry) setExpiration(toDateInput(g.expiry))
    if (typeof g.quantity === 'number' && g.quantity > 0) setQuantity(String(g.quantity))
    const parts: string[] = []
    if (g.gtin) parts.push('GTIN ✓')
    if (g.lot) parts.push('Lot: ' + g.lot)
    if (g.expiry) parts.push('SKT: ' + toDateInput(g.expiry))
    if (typeof g.quantity === 'number' && g.quantity > 0) parts.push('Miktar: ' + g.quantity)
    setScanInfo('GS1-128 çözüldü — ' + (parts.join('  ·  ') || 'alan yok'))
    setError('')
  }

  async function submit() {
    setError(''); setOkMsg('')
    if (!barcode.trim()) { setError('Barkod gerekli (elle girin, tarayın veya GS1 çözün).'); return }
    if (!name.trim()) { setError('Ürün adı gerekli.'); return }
    const qty = parseFloat(quantity.replace(',', '.'))
    if (!Number.isFinite(qty) || qty <= 0) { setError('Miktar 0’dan büyük bir sayı olmalı.'); return }

    const price = parseFloat(unitPrice.replace(',', '.'))
    const finalPrice = Number.isFinite(price) && price >= 0 ? price : 0
    const purch = parseFloat(purchasePrice.replace(',', '.'))
    const finalPurch = Number.isFinite(purch) && purch >= 0 ? purch : finalPrice

    // Tarih: gün kaymasın diye yerel öğlen kabul edip ISO'ya çevir.
    let expIso: string | null = null
    if (expiration) {
      const [y, m, d] = expiration.split('-').map((s) => parseInt(s, 10))
      if (y && m && d) expIso = new Date(y, m - 1, d, 12, 0, 0).toISOString()
    }

    const payload: Record<string, unknown> = {
      barcode: barcode.trim(),
      name: name.trim(),
      quantity: qty,
      unit,
      unitPrice: finalPrice,
      purchasePrice: finalPurch,
      location: location.trim() || 'Genel',
      expirationDate: expIso,
    }
    if (lotNumber.trim()) payload.lotNumber = lotNumber.trim()

    setBusy(true)
    try {
      const r = await api.post('/Inventory', payload)
      const ok = r.data?.success === true && Number(r.data?.id) >= 1
      if (!ok) throw new Error(r.data?.message ?? 'Sunucu kaydı doğrulamadı.')
      setOkMsg(`“${payload.name}” kaydedildi${lotNumber.trim() ? ' (Lot: ' + lotNumber.trim() + ')' : ''}.`)
      // Formu temizle (tekrar giriş için hazır).
      setBarcode(''); setLotNumber(''); setName(''); setQuantity('')
      setUnitPrice(''); setPurchasePrice(''); setExpiration(''); setScanInfo('')
    } catch (e) {
      setError(apiErrorMessage(e))
    } finally {
      setBusy(false)
    }
  }

  const inputCls = 'rounded-lg border border-ink-200 bg-white px-3 py-2 text-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100 w-full'
  const labelCls = 'block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5'

  return (
    <div className="p-8 max-w-3xl">
      <PageHeader
        title="Stok Girişi"
        subtitle="Ürün/parti stok girişi — GS1-128 barkod desteği ile"
        actions={<button onClick={() => nav('/envanter')} className="rounded-lg border border-ink-200 hover:bg-ink-50 text-sm px-4 py-2">← Envantere dön</button>}
      />
      <ErrorBanner message={error} />
      {okMsg && (
        <div className="mb-4 rounded-lg border border-brand-200 bg-brand-50 px-4 py-3 text-sm text-brand-700">{okMsg}</div>
      )}

      <Card className="p-5 mb-6">
        <label className={labelCls}>Barkod / GS1-128</label>
        <div className="flex gap-2">
          <input
            className={inputCls}
            value={barcode}
            onChange={(e) => setBarcode(e.target.value)}
            onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); applyGs1(barcode) } }}
            placeholder="Tarayıcı ile okutun veya GS1 dizesini yapıştırın"
            autoFocus
          />
          <button
            type="button"
            onClick={() => applyGs1(barcode)}
            className="shrink-0 rounded-lg bg-brand-600 hover:bg-brand-700 text-white text-sm font-medium px-4 py-2"
          >
            GS1 Çöz
          </button>
        </div>
        {scanInfo && (
          <div className="mt-3 rounded-lg border-l-4 border-brand-600 bg-brand-50 px-3 py-2 text-sm font-semibold text-brand-700">
            {scanInfo}
          </div>
        )}

        <div className="mt-4 grid grid-cols-1 md:grid-cols-2 gap-4">
          <div>
            <label className={labelCls}>Parti / Lot No <span className="text-ink-400 normal-case font-normal">(opsiyonel)</span></label>
            <input className={inputCls} value={lotNumber} onChange={(e) => setLotNumber(e.target.value.toUpperCase())} placeholder="GS1 (10) alanından otomatik" />
          </div>
          <div>
            <label className={labelCls}>Ürün Adı</label>
            <input className={inputCls} value={name} onChange={(e) => setName(e.target.value)} />
          </div>
        </div>

        <div className="mt-4 grid grid-cols-2 md:grid-cols-4 gap-4">
          <div>
            <label className={labelCls}>Miktar</label>
            <input className={inputCls} inputMode="decimal" value={quantity} onChange={(e) => setQuantity(e.target.value)} placeholder="0" />
          </div>
          <div>
            <label className={labelCls}>Birim</label>
            <select className={inputCls} value={unit} onChange={(e) => setUnit(e.target.value)}>
              {UNIT_OPTIONS.map((u) => <option key={u} value={u}>{unitLabel(u)}</option>)}
            </select>
          </div>
          <div>
            <label className={labelCls}>Satış Fiyatı (₺)</label>
            <input className={inputCls} inputMode="decimal" value={unitPrice} onChange={(e) => setUnitPrice(e.target.value)} placeholder="0" />
          </div>
          <div>
            <label className={labelCls}>Alış Fiyatı (₺)</label>
            <input className={inputCls} inputMode="decimal" value={purchasePrice} onChange={(e) => setPurchasePrice(e.target.value)} placeholder="Boşsa satış" />
          </div>
        </div>

        <div className="mt-4 grid grid-cols-1 md:grid-cols-2 gap-4">
          <div>
            <label className={labelCls}>Konum / Raf</label>
            <input className={inputCls} value={location} onChange={(e) => setLocation(e.target.value)} placeholder="Boşsa “Genel”" />
          </div>
          <div>
            <label className={labelCls}>Son Kullanma Tarihi</label>
            <input type="date" className={inputCls} value={expiration} onChange={(e) => setExpiration(e.target.value)} />
          </div>
        </div>
      </Card>

      <div className="flex justify-end">
        <button
          onClick={submit}
          disabled={busy}
          className="rounded-lg bg-brand-600 hover:bg-brand-700 disabled:opacity-60 text-white text-sm font-semibold px-6 py-2.5"
        >
          {busy ? 'Kaydediliyor…' : 'Stok Girişi Yap'}
        </button>
      </div>
    </div>
  )
}
