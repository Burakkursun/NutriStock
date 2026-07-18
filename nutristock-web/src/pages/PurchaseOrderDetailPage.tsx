import { useEffect, useState, useCallback } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { api, apiErrorMessage } from '../lib/api'
import { money, num, fmtDate } from '../lib/format'
import { unitLabel } from '../lib/units'
import { PageHeader, Badge, Card, ErrorBanner } from '../components/ui'
import { useAuth } from '../lib/auth'

// ─────────────────────────────────────────────────────────────────
// Sipariş Detayı + Mal Kabul (Faz 3A).
//   GET  /api/PurchaseOrders/{id}
//   PUT  /api/PurchaseOrders/{id}/status   (Gönder)
//   POST /api/PurchaseOrders/{id}/receive  (mal kabul → stok)
//   POST /api/PurchaseOrders/{id}/cancel   (iptal, Yönetici+)
// ─────────────────────────────────────────────────────────────────

interface PoLine {
  id: string; productName: string | null; barcode: string | null; unit: string | null
  quantity: number; receivedQuantity: number; remaining: number; unitPrice: number; lineTotal: number; shelfCode: string | null
}
interface Po {
  id: string; orderNo: string; status: string; partyName: string | null
  orderDate: string; expectedDate: string | null; totalAmount: number; notes: string | null
  receivedPercent: number; lines: PoLine[]
}

const STATUS_LABELS: Record<string, string> = {
  Draft: 'Taslak', Sent: 'Gönderildi', PartiallyReceived: 'Kısmi Teslim', Received: 'Teslim Alındı', Cancelled: 'İptal',
}
const STATUS_TONE: Record<string, 'ink' | 'brand' | 'warn' | 'ok' | 'crit'> = {
  Draft: 'ink', Sent: 'brand', PartiallyReceived: 'warn', Received: 'ok', Cancelled: 'crit',
}

export default function PurchaseOrderDetailPage() {
  const { id } = useParams<{ id: string }>()
  const nav = useNavigate()
  const { canOperate, canManage } = useAuth()

  const [po, setPo] = useState<Po | null>(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  // Mal kabul girişleri: lineId → miktar (string)
  const [receiveQty, setReceiveQty] = useState<Record<string, string>>({})

  const load = useCallback(async () => {
    try {
      const r = await api.get('/PurchaseOrders/' + id)
      if (r.data?.success) { setPo(r.data.order); setError('') }
      else setError(r.data?.message ?? 'Sipariş bulunamadı.')
    } catch (e) { setError(apiErrorMessage(e)) }
  }, [id])

  useEffect(() => { load() }, [load])

  async function setStatus(status: string) {
    setBusy(true)
    try {
      const r = await api.put('/PurchaseOrders/' + id + '/status', { status })
      if (r.data?.success) load(); else setError(r.data?.message ?? 'Güncellenemedi.')
    } catch (e) { setError(apiErrorMessage(e)) } finally { setBusy(false) }
  }

  async function cancel() {
    if (!confirm('Sipariş iptal edilsin mi?')) return
    setBusy(true)
    try {
      const r = await api.post('/PurchaseOrders/' + id + '/cancel')
      if (r.data?.success) load(); else setError(r.data?.message ?? 'İptal edilemedi.')
    } catch (e) { setError(apiErrorMessage(e)) } finally { setBusy(false) }
  }

  async function receive() {
    if (!po) return
    const lines = Object.entries(receiveQty)
      .map(([lineId, v]) => ({ lineId, receiveQuantity: parseFloat(v.replace(',', '.')) || 0 }))
      .filter((l) => l.receiveQuantity > 0)
    if (lines.length === 0) { setError('Teslim alınacak miktar girin.'); return }
    setBusy(true); setError('')
    try {
      const r = await api.post('/PurchaseOrders/' + id + '/receive', { lines })
      if (r.data?.success) { setReceiveQty({}); load() }
      else setError(r.data?.message ?? 'Mal kabul başarısız.')
    } catch (e) { setError(apiErrorMessage(e)) } finally { setBusy(false) }
  }

  function fillAll() {
    if (!po) return
    const next: Record<string, string> = {}
    po.lines.forEach((l) => { if (l.remaining > 0) next[l.id] = String(l.remaining) })
    setReceiveQty(next)
  }

  if (!po) {
    return <div className="p-8"><ErrorBanner message={error} /><div className="text-ink-400">Yükleniyor…</div></div>
  }

  const canReceive = po.status === 'Sent' || po.status === 'PartiallyReceived'
  const inputCls = 'rounded-lg border border-ink-200 bg-white px-2.5 py-1.5 text-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100'

  return (
    <div className="p-8 max-w-4xl">
      <PageHeader
        title={po.orderNo}
        subtitle={(po.partyName ?? 'Tedarikçi seçilmedi') + ' · ' + fmtDate(po.orderDate)}
        actions={<button onClick={() => nav('/siparisler')} className="rounded-lg border border-ink-200 hover:bg-ink-50 text-sm px-4 py-2">← Siparişler</button>}
      />
      <ErrorBanner message={error} />

      {/* Durum + işlem butonları */}
      <Card className="p-5 mb-6">
        <div className="flex items-center justify-between flex-wrap gap-3">
          <div className="flex items-center gap-3">
            <Badge tone={STATUS_TONE[po.status]}>{STATUS_LABELS[po.status] ?? po.status}</Badge>
            <div className="flex items-center gap-2">
              <div className="w-40 h-2 rounded-full bg-ink-100 overflow-hidden">
                <div className="h-full bg-brand-500 rounded-full" style={{ width: po.receivedPercent + '%' }} />
              </div>
              <span className="text-sm text-ink-500 tabular">%{po.receivedPercent} teslim</span>
            </div>
          </div>
          <div className="flex gap-2">
            {canOperate && po.status === 'Draft' && (
              <button onClick={() => setStatus('Sent')} disabled={busy} className="rounded-lg bg-brand-600 hover:bg-brand-700 text-white text-sm font-semibold px-4 py-2">Tedarikçiye Gönder</button>
            )}
            {canOperate && po.status === 'Sent' && (
              <button onClick={() => setStatus('Draft')} disabled={busy} className="rounded-lg border border-ink-200 hover:bg-ink-50 text-sm px-4 py-2">Taslağa Al</button>
            )}
            {canManage && (po.status === 'Draft' || po.status === 'Sent') && (
              <button onClick={cancel} disabled={busy} className="rounded-lg border border-ink-200 hover:bg-crit-soft text-crit text-sm px-4 py-2">İptal Et</button>
            )}
          </div>
        </div>
        {po.notes && <p className="text-sm text-ink-500 mt-3">Not: {po.notes}</p>}
      </Card>

      {/* Kalemler + mal kabul */}
      <Card className="overflow-hidden">
        <div className="flex items-center justify-between px-5 py-4 border-b border-ink-100">
          <h3 className="font-semibold text-ink-900">Kalemler</h3>
          {canReceive && (
            <button onClick={fillAll} className="text-sm text-brand-600 hover:text-brand-700 font-medium">Kalanı otomatik doldur</button>
          )}
        </div>
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="text-left text-xs uppercase tracking-wide text-ink-400 bg-ink-50">
                <th className="px-4 py-2.5 font-semibold">Ürün</th>
                <th className="px-4 py-2.5 font-semibold text-right">Sipariş</th>
                <th className="px-4 py-2.5 font-semibold text-right">Teslim</th>
                <th className="px-4 py-2.5 font-semibold text-right">Kalan</th>
                {canReceive && <th className="px-4 py-2.5 font-semibold text-right w-32">Şimdi Al</th>}
                <th className="px-4 py-2.5 font-semibold text-right">Tutar</th>
              </tr>
            </thead>
            <tbody>
              {po.lines.map((l) => (
                <tr key={l.id} className="border-t border-ink-100">
                  <td className="px-4 py-3">
                    <div className="font-medium text-ink-900">{l.productName ?? '—'}</div>
                    <div className="text-xs text-ink-400">{l.barcode}{l.shelfCode ? ' · raf: ' + l.shelfCode : ''}</div>
                  </td>
                  <td className="px-4 py-3 text-right tabular">{num(l.quantity)} {unitLabel(l.unit || '')}</td>
                  <td className="px-4 py-3 text-right tabular text-ok">{num(l.receivedQuantity)}</td>
                  <td className="px-4 py-3 text-right tabular font-medium">{num(l.remaining)}</td>
                  {canReceive && (
                    <td className="px-4 py-3 text-right">
                      {l.remaining > 0 ? (
                        <input
                          className={inputCls + ' w-24 text-right'}
                          inputMode="decimal"
                          value={receiveQty[l.id] ?? ''}
                          placeholder="0"
                          onChange={(e) => setReceiveQty({ ...receiveQty, [l.id]: e.target.value })}
                        />
                      ) : <span className="text-ok text-xs font-semibold">Tamam ✓</span>}
                    </td>
                  )}
                  <td className="px-4 py-3 text-right tabular font-medium">{money(l.lineTotal)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>

        {canReceive && (
          <div className="flex justify-end px-5 py-4 border-t border-ink-100">
            <button onClick={receive} disabled={busy} className="rounded-lg bg-brand-600 hover:bg-brand-700 disabled:opacity-50 text-white text-sm font-semibold px-6 py-2.5">
              {busy ? 'İşleniyor…' : 'Mal Kabul Et → Stoğa İşle'}
            </button>
          </div>
        )}
      </Card>
    </div>
  )
}
