import { useEffect, useState, useCallback, useRef } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { api, apiErrorMessage } from '../lib/api'
import { num, fmtDateTime } from '../lib/format'
import { unitLabel } from '../lib/units'
import { PageHeader, Badge, Card, ErrorBanner } from '../components/ui'
import { useAuth } from '../lib/auth'

// ─────────────────────────────────────────────────────────────────
// Sayım Detayı — kalem say + fark + onayla (Faz 3B).
//   POST /api/Stocktake/{id}/count   {productId|barcode, countedQuantity}
//   POST /api/Stocktake/{id}/complete   (Yönetici+)
//   POST /api/Stocktake/{id}/cancel
// ─────────────────────────────────────────────────────────────────

interface Count {
  id: string; productId: string; productName: string | null; barcode: string | null; unit: string | null
  systemQuantityAtCount: number; countedQuantity: number; variance: number
}
interface Session {
  id: string; sessionNo: string; status: string; createdAt: string; completedAt: string | null
  countedItems: number; varianceItems: number; notes: string | null; counts: Count[]
}
interface ProductHit { id: string; name: string; barcode: string; unit: string; totalQuantity: number }

const STATUS_LABELS: Record<string, string> = { Open: 'Açık', Completed: 'Tamamlandı', Cancelled: 'İptal' }
const STATUS_TONE: Record<string, 'brand' | 'ok' | 'crit'> = { Open: 'brand', Completed: 'ok', Cancelled: 'crit' }

export default function StocktakeDetailPage() {
  const { id } = useParams<{ id: string }>()
  const nav = useNavigate()
  const { canManage } = useAuth()
  const [session, setSession] = useState<Session | null>(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  const [search, setSearch] = useState('')
  const [hits, setHits] = useState<ProductHit[]>([])
  const [countQty, setCountQty] = useState('')
  const [selected, setSelected] = useState<ProductHit | null>(null)
  const timer = useRef<number | undefined>(undefined)

  const load = useCallback(async () => {
    try {
      const r = await api.get('/Stocktake/' + id)
      if (r.data?.success) { setSession(r.data.session); setError('') }
      else setError(r.data?.message ?? 'Bulunamadı.')
    } catch (e) { setError(apiErrorMessage(e)) }
  }, [id])
  useEffect(() => { load() }, [load])

  useEffect(() => {
    window.clearTimeout(timer.current)
    if (search.trim().length < 2) { setHits([]); return }
    timer.current = window.setTimeout(async () => {
      try { const r = await api.get('/Inventory', { params: { search: search.trim(), pageSize: 8 } }); setHits(r.data?.items ?? []) }
      catch { setHits([]) }
    }, 300)
    return () => window.clearTimeout(timer.current)
  }, [search])

  async function submitCount() {
    if (!selected) { setError('Önce ürün seçin.'); return }
    const qty = parseFloat(countQty.replace(',', '.'))
    if (isNaN(qty) || qty < 0) { setError('Geçerli bir miktar girin.'); return }
    setBusy(true); setError('')
    try {
      const r = await api.post('/Stocktake/' + id + '/count', { productId: selected.id, countedQuantity: qty })
      if (r.data?.success) { setSelected(null); setSearch(''); setCountQty(''); setHits([]); load() }
      else setError(r.data?.message ?? 'Sayım eklenemedi.')
    } catch (e) { setError(apiErrorMessage(e)) } finally { setBusy(false) }
  }

  async function delCount(cid: string) {
    try { const r = await api.delete('/Stocktake/' + id + '/count/' + cid); if (r.data?.success) load() }
    catch (e) { setError(apiErrorMessage(e)) }
  }

  async function complete() {
    if (!confirm('Sayım onaylanacak ve farklar stoğa uygulanacak. Emin misin?')) return
    setBusy(true)
    try {
      const r = await api.post('/Stocktake/' + id + '/complete')
      if (r.data?.success) { load() } else setError(r.data?.message ?? 'Onaylanamadı.')
    } catch (e) { setError(apiErrorMessage(e)) } finally { setBusy(false) }
  }
  async function cancel() {
    if (!confirm('Sayım iptal edilsin mi? (Stok değişmez)')) return
    setBusy(true)
    try { const r = await api.post('/Stocktake/' + id + '/cancel'); if (r.data?.success) load(); else setError(r.data?.message ?? '') }
    catch (e) { setError(apiErrorMessage(e)) } finally { setBusy(false) }
  }

  if (!session) return <div className="p-8"><ErrorBanner message={error} /><div className="text-ink-400">Yükleniyor…</div></div>

  const isOpen = session.status === 'Open'
  const inputCls = 'rounded-lg border border-ink-200 bg-white px-3 py-2 text-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100'

  return (
    <div className="p-8 max-w-4xl">
      <PageHeader
        title={session.sessionNo}
        subtitle={fmtDateTime(session.createdAt)}
        actions={<button onClick={() => nav('/sayim')} className="rounded-lg border border-ink-200 hover:bg-ink-50 text-sm px-4 py-2">← Sayımlar</button>}
      />
      <ErrorBanner message={error} />

      <Card className="p-5 mb-6">
        <div className="flex items-center justify-between flex-wrap gap-3">
          <div className="flex items-center gap-3">
            <Badge tone={STATUS_TONE[session.status]}>{STATUS_LABELS[session.status] ?? session.status}</Badge>
            <span className="text-sm text-ink-500">{session.countedItems} kalem sayıldı · <span className="text-warn font-medium">{session.varianceItems} farklı</span></span>
          </div>
          {isOpen && (
            <div className="flex gap-2">
              <button onClick={cancel} disabled={busy} className="rounded-lg border border-ink-200 hover:bg-crit-soft text-crit text-sm px-4 py-2">İptal</button>
              {canManage && (
                <button onClick={complete} disabled={busy || session.countedItems === 0} className="rounded-lg bg-brand-600 hover:bg-brand-700 disabled:opacity-50 text-white text-sm font-semibold px-4 py-2">
                  Onayla → Stoğu Düzelt
                </button>
              )}
            </div>
          )}
        </div>
      </Card>

      {/* Kalem sayma */}
      {isOpen && (
        <Card className="p-5 mb-6">
          <h3 className="font-semibold text-ink-900 mb-3">Ürün Say</h3>
          <div className="flex gap-3 items-start">
            <div className="relative flex-1">
              <input className={inputCls + ' w-full'} value={selected ? selected.name : search}
                onChange={(e) => { setSelected(null); setSearch(e.target.value) }}
                placeholder="Ürün adı veya barkod ara…" />
              {!selected && hits.length > 0 && (
                <div className="absolute z-10 left-0 right-0 mt-1 bg-white border border-ink-200 rounded-lg shadow-lg overflow-hidden">
                  {hits.map((h) => (
                    <button key={h.id} onClick={() => { setSelected(h); setHits([]); setCountQty(String(h.totalQuantity)) }} className="block w-full text-left px-3 py-2 hover:bg-brand-50 border-b border-ink-100 last:border-0">
                      <div className="text-sm font-medium text-ink-800">{h.name}</div>
                      <div className="text-xs text-ink-400">{h.barcode} · kitap: {h.totalQuantity} {unitLabel(h.unit)}</div>
                    </button>
                  ))}
                </div>
              )}
            </div>
            <input className={inputCls + ' w-32'} value={countQty} inputMode="decimal" placeholder="Sayılan" onChange={(e) => setCountQty(e.target.value)} />
            <button onClick={submitCount} disabled={busy || !selected} className="rounded-lg bg-brand-600 hover:bg-brand-700 disabled:opacity-50 text-white text-sm font-semibold px-5 py-2">Kaydet</button>
          </div>
          <p className="text-xs text-ink-400 mt-2">Ürün seçince kutuya sistem miktarı gelir; fiziksel saydığın değeri yaz.</p>
        </Card>
      )}

      {/* Sayılan kalemler + fark */}
      <Card className="overflow-hidden">
        <div className="px-5 py-4 border-b border-ink-100 font-semibold text-ink-900">Sayılan Kalemler</div>
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="text-left text-xs uppercase tracking-wide text-ink-400 bg-ink-50">
                <th className="px-4 py-2.5 font-semibold">Ürün</th>
                <th className="px-4 py-2.5 font-semibold text-right">Sistem</th>
                <th className="px-4 py-2.5 font-semibold text-right">Sayılan</th>
                <th className="px-4 py-2.5 font-semibold text-right">Fark</th>
                {isOpen && <th className="px-4 py-2.5 w-10"></th>}
              </tr>
            </thead>
            <tbody>
              {session.counts.length === 0 ? (
                <tr><td colSpan={isOpen ? 5 : 4} className="px-4 py-8 text-center text-ink-400">Henüz kalem sayılmadı.</td></tr>
              ) : session.counts.map((c) => (
                <tr key={c.id} className="border-t border-ink-100">
                  <td className="px-4 py-3">
                    <div className="font-medium text-ink-900">{c.productName}</div>
                    <div className="text-xs text-ink-400">{c.barcode}</div>
                  </td>
                  <td className="px-4 py-3 text-right tabular text-ink-500">{num(c.systemQuantityAtCount)} {unitLabel(c.unit || '')}</td>
                  <td className="px-4 py-3 text-right tabular font-medium">{num(c.countedQuantity)}</td>
                  <td className="px-4 py-3 text-right">
                    {c.variance === 0
                      ? <span className="text-ink-400 tabular">0</span>
                      : <span className={'tabular font-semibold ' + (c.variance > 0 ? 'text-ok' : 'text-crit')}>{c.variance > 0 ? '+' : ''}{num(c.variance)}</span>}
                  </td>
                  {isOpen && <td className="px-4 py-3 text-right"><button onClick={() => delCount(c.id)} className="text-crit hover:text-crit/70">×</button></td>}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Card>
    </div>
  )
}
