import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, apiErrorMessage } from '../lib/api'
import { money } from '../lib/format'
import { unitLabel } from '../lib/units'
import { PageHeader, Card, ErrorBanner } from '../components/ui'

// ─────────────────────────────────────────────────────────────────
// Yeni Belge — web'den irsaliye/satış/iade/sayım oluşturma.
// (Kullanıcı geri bildirimi: web'de belge eklenemiyordu.)
//   POST /api/Documents  (CanOperate) → stok hareketleri otomatik işlenir.
// Kalemler ürün aramasıyla eklenir; belge no boşsa backend otomatik üretir.
// ─────────────────────────────────────────────────────────────────

interface ProductHit {
  id: string
  name: string
  barcode: string
  unit: string
  totalQuantity: number
}
interface PartyOpt { id: string; name: string; partyType: string }
interface DraftLine {
  productId: string
  name: string
  unit: string
  quantity: string
  unitPrice: string
}

const TYPES = [
  { id: 'PurchaseIn', label: 'İrsaliye Giriş', hint: 'Tedarikçiden mal girişi — stok artar' },
  { id: 'Sale', label: 'Satış / Çıkış', hint: 'Müşteriye/sahaya çıkış — stok azalır' },
  { id: 'Return', label: 'İade', hint: 'Geri gelen mal' },
  { id: 'Adjustment', label: 'Sayım Düzeltme', hint: 'Fiziksel sayım farkı' },
]

export default function NewDocumentPage() {
  const nav = useNavigate()

  const [type, setType] = useState('PurchaseIn')
  const [docNo, setDocNo] = useState('')
  const [partyId, setPartyId] = useState('')
  const [docDate, setDocDate] = useState(() => new Date().toISOString().slice(0, 10))
  const [notes, setNotes] = useState('')
  const [lines, setLines] = useState<DraftLine[]>([])
  const [parties, setParties] = useState<PartyOpt[]>([])

  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  // Ürün arama
  const [search, setSearch] = useState('')
  const [hits, setHits] = useState<ProductHit[]>([])
  const [searching, setSearching] = useState(false)
  const timer = useRef<number | undefined>(undefined)

  useEffect(() => {
    api.get('/Parties/balances', { params: { pageSize: 200 } })
      .then((r) => setParties(r.data?.items ?? []))
      .catch(() => {})
  }, [])

  useEffect(() => {
    window.clearTimeout(timer.current)
    if (search.trim().length < 2) { setHits([]); return }
    timer.current = window.setTimeout(async () => {
      setSearching(true)
      try {
        const r = await api.get('/Inventory', { params: { search: search.trim(), pageSize: 8 } })
        setHits(r.data?.items ?? [])
      } catch { setHits([]) }
      finally { setSearching(false) }
    }, 300)
    return () => window.clearTimeout(timer.current)
  }, [search])

  function addLine(p: ProductHit) {
    if (lines.some((l) => l.productId === p.id)) {
      setSearch(''); setHits([]); return
    }
    setLines([...lines, { productId: p.id, name: p.name, unit: p.unit, quantity: '1', unitPrice: '' }])
    setSearch(''); setHits([])
  }
  function updateLine(id: string, patch: Partial<DraftLine>) {
    setLines(lines.map((l) => (l.productId === id ? { ...l, ...patch } : l)))
  }
  function removeLine(id: string) {
    setLines(lines.filter((l) => l.productId !== id))
  }

  const total = lines.reduce((sum, l) => {
    const q = parseFloat(l.quantity.replace(',', '.')) || 0
    const p = parseFloat(l.unitPrice.replace(',', '.')) || 0
    return sum + q * p
  }, 0)

  const canSubmit = lines.length > 0 &&
    lines.every((l) => (parseFloat(l.quantity.replace(',', '.')) || 0) > 0) && !busy

  async function submit() {
    setError('')
    if (!canSubmit) { setError('En az bir kalem ekleyin ve miktarların 0’dan büyük olduğundan emin olun.'); return }
    setBusy(true)
    try {
      const body = {
        documentType: type,
        documentNo: docNo.trim(),
        partyId: partyId || null,
        documentDate: docDate ? new Date(docDate).toISOString() : null,
        notes: notes.trim() || null,
        lines: lines.map((l) => ({
          productId: l.productId,
          quantity: parseFloat(l.quantity.replace(',', '.')) || 0,
          unitPrice: parseFloat(l.unitPrice.replace(',', '.')) || 0,
        })),
      }
      const res = await api.post('/Documents', body)
      if (res.data?.success) nav('/belgeler')
      else setError(res.data?.message ?? 'Belge oluşturulamadı.')
    } catch (e) {
      setError(apiErrorMessage(e))
    } finally {
      setBusy(false)
    }
  }

  const inputCls = 'rounded-lg border border-ink-200 bg-white px-3 py-2 text-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100'

  return (
    <div className="p-8 max-w-4xl">
      <PageHeader
        title="Yeni Belge"
        subtitle="Belge oluşturunca stok hareketleri otomatik işlenir"
        actions={
          <button onClick={() => nav('/belgeler')} className="rounded-lg border border-ink-200 hover:bg-ink-50 text-sm px-4 py-2">
            ← Belgelere dön
          </button>
        }
      />

      <ErrorBanner message={error} />

      {/* ── Belge türü ── */}
      <div className="grid grid-cols-2 md:grid-cols-4 gap-2 mb-6">
        {TYPES.map((t) => (
          <button
            key={t.id}
            onClick={() => setType(t.id)}
            className={
              'text-left rounded-xl border p-3 transition-colors ' +
              (type === t.id ? 'border-brand-500 bg-brand-50 ring-2 ring-brand-100' : 'border-ink-200 bg-white hover:bg-ink-50')
            }
          >
            <div className="font-semibold text-sm text-ink-900">{t.label}</div>
            <div className="text-xs text-ink-400 mt-1 leading-snug">{t.hint}</div>
          </button>
        ))}
      </div>

      {/* ── Başlık alanları ── */}
      <Card className="p-5 mb-6">
        <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
          <div>
            <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">Belge No</label>
            <input className={inputCls + ' w-full'} value={docNo} onChange={(e) => setDocNo(e.target.value)} placeholder="Boşsa otomatik" />
          </div>
          <div>
            <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">Tarih</label>
            <input type="date" className={inputCls + ' w-full'} value={docDate} onChange={(e) => setDocDate(e.target.value)} />
          </div>
          <div>
            <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">Cari (opsiyonel)</label>
            <select className={inputCls + ' w-full'} value={partyId} onChange={(e) => setPartyId(e.target.value)}>
              <option value="">— Seçiniz —</option>
              {parties.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}
            </select>
          </div>
        </div>
        <div className="mt-4">
          <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">Not</label>
          <input className={inputCls + ' w-full'} value={notes} onChange={(e) => setNotes(e.target.value)} placeholder="Opsiyonel açıklama" />
        </div>
      </Card>

      {/* ── Kalemler ── */}
      <Card className="p-5 mb-6">
        <h3 className="font-semibold text-ink-900 mb-3">Kalemler</h3>

        {/* Ürün ara */}
        <div className="relative mb-4">
          <input
            className={inputCls + ' w-full'}
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Ürün ekle: isim veya barkod ara…"
          />
          {(hits.length > 0 || searching) && (
            <div className="absolute z-10 left-0 right-0 mt-1 bg-white border border-ink-200 rounded-lg shadow-lg overflow-hidden">
              {searching && <div className="px-3 py-2 text-sm text-ink-400">Aranıyor…</div>}
              {hits.map((h) => (
                <button key={h.id} onClick={() => addLine(h)} className="block w-full text-left px-3 py-2 hover:bg-brand-50 border-b border-ink-100 last:border-0">
                  <div className="text-sm font-medium text-ink-800">{h.name}</div>
                  <div className="text-xs text-ink-400">{h.barcode} · stok: {h.totalQuantity} {unitLabel(h.unit)}</div>
                </button>
              ))}
            </div>
          )}
        </div>

        {lines.length === 0 ? (
          <div className="text-ink-400 text-sm py-6 text-center border border-dashed border-ink-200 rounded-lg">
            Henüz kalem yok. Yukarıdan ürün arayıp ekleyin.
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead>
                <tr className="text-left text-xs uppercase tracking-wide text-ink-400">
                  <th className="py-2 font-semibold">Ürün</th>
                  <th className="py-2 font-semibold w-28">Miktar</th>
                  <th className="py-2 font-semibold w-32">Birim Fiyat</th>
                  <th className="py-2 font-semibold w-28 text-right">Tutar</th>
                  <th className="py-2 w-10"></th>
                </tr>
              </thead>
              <tbody>
                {lines.map((l) => {
                  const q = parseFloat(l.quantity.replace(',', '.')) || 0
                  const p = parseFloat(l.unitPrice.replace(',', '.')) || 0
                  return (
                    <tr key={l.productId} className="border-t border-ink-100">
                      <td className="py-2 pr-2">
                        <div className="font-medium text-ink-800">{l.name}</div>
                        <div className="text-xs text-ink-400">{unitLabel(l.unit)}</div>
                      </td>
                      <td className="py-2 pr-2">
                        <input className={inputCls + ' w-24'} value={l.quantity} inputMode="decimal"
                          onChange={(e) => updateLine(l.productId, { quantity: e.target.value })} />
                      </td>
                      <td className="py-2 pr-2">
                        <input className={inputCls + ' w-28'} value={l.unitPrice} inputMode="decimal" placeholder="0"
                          onChange={(e) => updateLine(l.productId, { unitPrice: e.target.value })} />
                      </td>
                      <td className="py-2 text-right font-medium tabular text-ink-900">{money(q * p)}</td>
                      <td className="py-2 text-right">
                        <button onClick={() => removeLine(l.productId)} className="text-crit hover:text-crit/70 text-lg leading-none">×</button>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
              <tfoot>
                <tr className="border-t-2 border-ink-200">
                  <td colSpan={3} className="py-3 text-right font-semibold text-ink-600">Toplam</td>
                  <td className="py-3 text-right font-bold text-lg tabular text-ink-900">{money(total)}</td>
                  <td></td>
                </tr>
              </tfoot>
            </table>
          </div>
        )}
      </Card>

      <div className="flex justify-end gap-3">
        <button onClick={() => nav('/belgeler')} disabled={busy} className="rounded-lg border border-ink-200 hover:bg-ink-50 px-5 py-2.5 text-sm font-medium">
          Vazgeç
        </button>
        <button onClick={submit} disabled={!canSubmit}
          className="rounded-lg bg-brand-600 hover:bg-brand-700 disabled:opacity-50 text-white px-6 py-2.5 text-sm font-semibold">
          {busy ? 'Kaydediliyor…' : 'Belgeyi Oluştur'}
        </button>
      </div>
    </div>
  )
}
