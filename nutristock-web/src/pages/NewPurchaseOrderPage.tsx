import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, apiErrorMessage } from '../lib/api'
import { money } from '../lib/format'
import { unitLabel } from '../lib/units'
import { PageHeader, Card, ErrorBanner } from '../components/ui'

// ─────────────────────────────────────────────────────────────────
// Yeni Satın Alma Siparişi (Faz 3A). POST /api/PurchaseOrders → taslak.
// Sipariş stoğu DEĞİŞTİRMEZ; mal kabulde stok girer.
// ─────────────────────────────────────────────────────────────────

interface ProductHit { id: string; name: string; barcode: string; unit: string; totalQuantity: number }
interface PartyOpt { id: string; name: string }
interface DraftLine { productId: string; name: string; unit: string; quantity: string; unitPrice: string; shelfCode: string }

export default function NewPurchaseOrderPage() {
  const nav = useNavigate()
  const [orderNo, setOrderNo] = useState('')
  const [partyId, setPartyId] = useState('')
  const [expectedDate, setExpectedDate] = useState('')
  const [notes, setNotes] = useState('')
  const [lines, setLines] = useState<DraftLine[]>([])
  const [parties, setParties] = useState<PartyOpt[]>([])
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  const [search, setSearch] = useState('')
  const [hits, setHits] = useState<ProductHit[]>([])
  const timer = useRef<number | undefined>(undefined)

  useEffect(() => {
    api.get('/Parties/balances', { params: { pageSize: 200 } }).then((r) => setParties(r.data?.items ?? [])).catch(() => {})
  }, [])

  useEffect(() => {
    window.clearTimeout(timer.current)
    if (search.trim().length < 2) { setHits([]); return }
    timer.current = window.setTimeout(async () => {
      try {
        const r = await api.get('/Inventory', { params: { search: search.trim(), pageSize: 8 } })
        setHits(r.data?.items ?? [])
      } catch { setHits([]) }
    }, 300)
    return () => window.clearTimeout(timer.current)
  }, [search])

  function addLine(p: ProductHit) {
    if (!lines.some((l) => l.productId === p.id))
      setLines([...lines, { productId: p.id, name: p.name, unit: p.unit, quantity: '1', unitPrice: '', shelfCode: '' }])
    setSearch(''); setHits([])
  }
  function upd(id: string, patch: Partial<DraftLine>) { setLines(lines.map((l) => l.productId === id ? { ...l, ...patch } : l)) }
  function rm(id: string) { setLines(lines.filter((l) => l.productId !== id)) }

  const total = lines.reduce((s, l) => s + (parseFloat(l.quantity.replace(',', '.')) || 0) * (parseFloat(l.unitPrice.replace(',', '.')) || 0), 0)
  const canSubmit = lines.length > 0 && lines.every((l) => (parseFloat(l.quantity.replace(',', '.')) || 0) > 0) && !busy

  async function submit() {
    if (!canSubmit) { setError('En az bir kalem ekleyin, miktarlar 0’dan büyük olsun.'); return }
    setBusy(true); setError('')
    try {
      const r = await api.post('/PurchaseOrders', {
        orderNo: orderNo.trim() || null,
        partyId: partyId || null,
        expectedDate: expectedDate ? new Date(expectedDate).toISOString() : null,
        notes: notes.trim() || null,
        lines: lines.map((l) => ({
          productId: l.productId,
          quantity: parseFloat(l.quantity.replace(',', '.')) || 0,
          unitPrice: parseFloat(l.unitPrice.replace(',', '.')) || 0,
          shelfCode: l.shelfCode.trim() || null,
        })),
      })
      if (r.data?.success) nav('/siparisler/' + r.data.id)
      else setError(r.data?.message ?? 'Sipariş oluşturulamadı.')
    } catch (e) { setError(apiErrorMessage(e)) }
    finally { setBusy(false) }
  }

  const inputCls = 'rounded-lg border border-ink-200 bg-white px-3 py-2 text-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100'

  return (
    <div className="p-8 max-w-4xl">
      <PageHeader
        title="Yeni Satın Alma Siparişi"
        subtitle="Taslak oluşturulur; stok mal kabulde girer"
        actions={<button onClick={() => nav('/siparisler')} className="rounded-lg border border-ink-200 hover:bg-ink-50 text-sm px-4 py-2">← Siparişlere dön</button>}
      />
      <ErrorBanner message={error} />

      <Card className="p-5 mb-6">
        <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
          <div>
            <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">Sipariş No</label>
            <input className={inputCls + ' w-full'} value={orderNo} onChange={(e) => setOrderNo(e.target.value)} placeholder="Boşsa otomatik" />
          </div>
          <div>
            <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">Beklenen Teslim</label>
            <input type="date" className={inputCls + ' w-full'} value={expectedDate} onChange={(e) => setExpectedDate(e.target.value)} />
          </div>
          <div>
            <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">Tedarikçi</label>
            <select className={inputCls + ' w-full'} value={partyId} onChange={(e) => setPartyId(e.target.value)}>
              <option value="">— Seçiniz —</option>
              {parties.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}
            </select>
          </div>
        </div>
        <div className="mt-4">
          <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">Not</label>
          <input className={inputCls + ' w-full'} value={notes} onChange={(e) => setNotes(e.target.value)} />
        </div>
      </Card>

      <Card className="p-5 mb-6">
        <h3 className="font-semibold text-ink-900 mb-3">Kalemler</h3>
        <div className="relative mb-4">
          <input className={inputCls + ' w-full'} value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Ürün ekle: isim veya barkod ara…" />
          {hits.length > 0 && (
            <div className="absolute z-10 left-0 right-0 mt-1 bg-white border border-ink-200 rounded-lg shadow-lg overflow-hidden">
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
          <div className="text-ink-400 text-sm py-6 text-center border border-dashed border-ink-200 rounded-lg">Henüz kalem yok.</div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead>
                <tr className="text-left text-xs uppercase tracking-wide text-ink-400">
                  <th className="py-2 font-semibold">Ürün</th>
                  <th className="py-2 font-semibold w-24">Miktar</th>
                  <th className="py-2 font-semibold w-28">Birim Fiyat</th>
                  <th className="py-2 font-semibold w-28">Hedef Raf</th>
                  <th className="py-2 font-semibold w-24 text-right">Tutar</th>
                  <th className="py-2 w-8"></th>
                </tr>
              </thead>
              <tbody>
                {lines.map((l) => {
                  const q = parseFloat(l.quantity.replace(',', '.')) || 0
                  const pr = parseFloat(l.unitPrice.replace(',', '.')) || 0
                  return (
                    <tr key={l.productId} className="border-t border-ink-100">
                      <td className="py-2 pr-2"><div className="font-medium text-ink-800">{l.name}</div><div className="text-xs text-ink-400">{unitLabel(l.unit)}</div></td>
                      <td className="py-2 pr-2"><input className={inputCls + ' w-20'} value={l.quantity} inputMode="decimal" onChange={(e) => upd(l.productId, { quantity: e.target.value })} /></td>
                      <td className="py-2 pr-2"><input className={inputCls + ' w-24'} value={l.unitPrice} inputMode="decimal" placeholder="0" onChange={(e) => upd(l.productId, { unitPrice: e.target.value })} /></td>
                      <td className="py-2 pr-2"><input className={inputCls + ' w-24'} value={l.shelfCode} placeholder="Genel" onChange={(e) => upd(l.productId, { shelfCode: e.target.value })} /></td>
                      <td className="py-2 text-right font-medium tabular">{money(q * pr)}</td>
                      <td className="py-2 text-right"><button onClick={() => rm(l.productId)} className="text-crit hover:text-crit/70 text-lg">×</button></td>
                    </tr>
                  )
                })}
              </tbody>
              <tfoot>
                <tr className="border-t-2 border-ink-200">
                  <td colSpan={4} className="py-3 text-right font-semibold text-ink-600">Toplam</td>
                  <td className="py-3 text-right font-bold text-lg tabular text-ink-900">{money(total)}</td>
                  <td></td>
                </tr>
              </tfoot>
            </table>
          </div>
        )}
      </Card>

      <div className="flex justify-end gap-3">
        <button onClick={() => nav('/siparisler')} disabled={busy} className="rounded-lg border border-ink-200 hover:bg-ink-50 px-5 py-2.5 text-sm font-medium">Vazgeç</button>
        <button onClick={submit} disabled={!canSubmit} className="rounded-lg bg-brand-600 hover:bg-brand-700 disabled:opacity-50 text-white px-6 py-2.5 text-sm font-semibold">
          {busy ? 'Kaydediliyor…' : 'Siparişi Oluştur'}
        </button>
      </div>
    </div>
  )
}
