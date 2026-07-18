import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, apiErrorMessage } from '../lib/api'
import { money, fmtDate } from '../lib/format'
import { PageHeader, Badge, Card, EmptyRow, ErrorBanner, SearchInput } from '../components/ui'
import { useAuth } from '../lib/auth'

// ─────────────────────────────────────────────────────────────────
// Satın Alma Siparişleri — liste + durum/ilerleme (Faz 3A).
//   GET /api/PurchaseOrders?search=&status=  → {items}
// Satıra tıkla → detay sayfası (/siparisler/{id}).
// ─────────────────────────────────────────────────────────────────

interface PoRow {
  id: string
  orderNo: string
  status: string
  partyName: string | null
  orderDate: string
  totalAmount: number
  lineCount: number
  receivedPercent: number
}

const STATUS_LABELS: Record<string, string> = {
  Draft: 'Taslak', Sent: 'Gönderildi', PartiallyReceived: 'Kısmi Teslim',
  Received: 'Teslim Alındı', Cancelled: 'İptal',
}
const STATUS_TONE: Record<string, 'ink' | 'brand' | 'warn' | 'ok' | 'crit'> = {
  Draft: 'ink', Sent: 'brand', PartiallyReceived: 'warn', Received: 'ok', Cancelled: 'crit',
}
const STATUS_FILTERS = ['', 'Draft', 'Sent', 'PartiallyReceived', 'Received', 'Cancelled']

export default function PurchaseOrdersPage() {
  const nav = useNavigate()
  const { canOperate } = useAuth()
  const [rows, setRows] = useState<PoRow[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [search, setSearch] = useState('')
  const [debounced, setDebounced] = useState('')
  const [status, setStatus] = useState('')
  const timer = useRef<number | undefined>(undefined)

  useEffect(() => {
    window.clearTimeout(timer.current)
    timer.current = window.setTimeout(() => setDebounced(search.trim()), 350)
    return () => window.clearTimeout(timer.current)
  }, [search])

  useEffect(() => {
    setLoading(true)
    api.get('/PurchaseOrders', { params: { search: debounced || undefined, status: status || undefined, pageSize: 100 } })
      .then((r) => { setRows(r.data?.items ?? []); setError('') })
      .catch((e) => setError(apiErrorMessage(e)))
      .finally(() => setLoading(false))
  }, [debounced, status])

  return (
    <div className="p-8">
      <PageHeader
        title="Satın Alma Siparişleri"
        subtitle="Sipariş → gönder → mal kabul → stok"
        actions={canOperate ? (
          <button onClick={() => nav('/siparisler/yeni')} className="rounded-lg bg-brand-600 hover:bg-brand-700 text-white text-sm font-semibold px-4 py-2">
            + Yeni Sipariş
          </button>
        ) : undefined}
      />

      <div className="flex flex-wrap gap-3 mb-5">
        <SearchInput value={search} onChange={setSearch} placeholder="Sipariş no veya tedarikçi…" className="w-72" />
        <div className="flex gap-1.5 flex-wrap">
          {STATUS_FILTERS.map((s) => (
            <button
              key={s || 'all'}
              onClick={() => setStatus(s)}
              className={
                'rounded-lg px-3 py-2 text-sm font-medium transition-colors ' +
                (status === s ? 'bg-brand-600 text-white' : 'bg-white border border-ink-200 text-ink-600 hover:bg-ink-50')
              }
            >
              {s ? STATUS_LABELS[s] : 'Tümü'}
            </button>
          ))}
        </div>
      </div>

      <ErrorBanner message={error} />

      <Card className="overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="text-left text-xs uppercase tracking-wide text-ink-400 bg-ink-50">
                <th className="px-4 py-3 font-semibold">Sipariş No</th>
                <th className="px-4 py-3 font-semibold">Tedarikçi</th>
                <th className="px-4 py-3 font-semibold">Tarih</th>
                <th className="px-4 py-3 font-semibold">Durum</th>
                <th className="px-4 py-3 font-semibold w-40">İlerleme</th>
                <th className="px-4 py-3 font-semibold text-right">Tutar</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                <EmptyRow colSpan={6} text="Yükleniyor…" />
              ) : rows.length === 0 ? (
                <EmptyRow colSpan={6} text="Sipariş bulunamadı." />
              ) : (
                rows.map((p) => (
                  <tr key={p.id} onClick={() => nav('/siparisler/' + p.id)} className="border-t border-ink-100 hover:bg-brand-50/40 cursor-pointer">
                    <td className="px-4 py-3 font-medium text-ink-900">{p.orderNo}</td>
                    <td className="px-4 py-3 text-ink-600">{p.partyName ?? '—'}</td>
                    <td className="px-4 py-3 text-ink-500">{fmtDate(p.orderDate)}</td>
                    <td className="px-4 py-3"><Badge tone={STATUS_TONE[p.status]}>{STATUS_LABELS[p.status] ?? p.status}</Badge></td>
                    <td className="px-4 py-3">
                      <div className="flex items-center gap-2">
                        <div className="flex-1 h-2 rounded-full bg-ink-100 overflow-hidden">
                          <div className="h-full bg-brand-500 rounded-full" style={{ width: p.receivedPercent + '%' }} />
                        </div>
                        <span className="text-xs text-ink-500 tabular w-9 text-right">%{p.receivedPercent}</span>
                      </div>
                    </td>
                    <td className="px-4 py-3 text-right font-semibold text-ink-900 tabular">{money(p.totalAmount)}</td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </Card>
    </div>
  )
}
