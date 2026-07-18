import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, apiErrorMessage } from '../lib/api'
import { fmtDateTime } from '../lib/format'
import { PageHeader, Badge, Card, EmptyRow, ErrorBanner } from '../components/ui'
import { useAuth } from '../lib/auth'

// ─────────────────────────────────────────────────────────────────
// Sayım Oturumları — liste (Faz 3B).
//   GET /api/Stocktake  → {items}
//   POST /api/Stocktake — yeni oturum
// ─────────────────────────────────────────────────────────────────

interface StRow {
  id: string
  sessionNo: string
  status: string
  warehouseName: string | null
  createdAt: string
  countedItems: number
  varianceItems: number
}

const STATUS_LABELS: Record<string, string> = { Open: 'Açık', Completed: 'Tamamlandı', Cancelled: 'İptal' }
const STATUS_TONE: Record<string, 'brand' | 'ok' | 'crit'> = { Open: 'brand', Completed: 'ok', Cancelled: 'crit' }

export default function StocktakePage() {
  const nav = useNavigate()
  const { canOperate } = useAuth()
  const [rows, setRows] = useState<StRow[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  async function load() {
    setLoading(true)
    try {
      const r = await api.get('/Stocktake', { params: { pageSize: 100 } })
      setRows(r.data?.items ?? []); setError('')
    } catch (e) { setError(apiErrorMessage(e)) } finally { setLoading(false) }
  }
  useEffect(() => { load() }, [])

  async function startSession() {
    setBusy(true)
    try {
      const r = await api.post('/Stocktake', {})
      if (r.data?.success) nav('/sayim/' + r.data.id)
      else setError(r.data?.message ?? 'Oturum açılamadı.')
    } catch (e) { setError(apiErrorMessage(e)) } finally { setBusy(false) }
  }

  return (
    <div className="p-8">
      <PageHeader
        title="Sayım Oturumları"
        subtitle="Başlat → say → fark → onayla"
        actions={canOperate ? (
          <button onClick={startSession} disabled={busy} className="rounded-lg bg-brand-600 hover:bg-brand-700 disabled:opacity-60 text-white text-sm font-semibold px-4 py-2">
            + Yeni Sayım Başlat
          </button>
        ) : undefined}
      />
      <ErrorBanner message={error} />

      <Card className="overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="text-left text-xs uppercase tracking-wide text-ink-400 bg-ink-50">
                <th className="px-4 py-3 font-semibold">Oturum No</th>
                <th className="px-4 py-3 font-semibold">Başlangıç</th>
                <th className="px-4 py-3 font-semibold">Durum</th>
                <th className="px-4 py-3 font-semibold text-right">Sayılan</th>
                <th className="px-4 py-3 font-semibold text-right">Farklı</th>
              </tr>
            </thead>
            <tbody>
              {loading ? <EmptyRow colSpan={5} text="Yükleniyor…" />
                : rows.length === 0 ? <EmptyRow colSpan={5} text="Henüz sayım oturumu yok." />
                : rows.map((s) => (
                  <tr key={s.id} onClick={() => nav('/sayim/' + s.id)} className="border-t border-ink-100 hover:bg-brand-50/40 cursor-pointer">
                    <td className="px-4 py-3 font-medium text-ink-900">{s.sessionNo}</td>
                    <td className="px-4 py-3 text-ink-500">{fmtDateTime(s.createdAt)}</td>
                    <td className="px-4 py-3"><Badge tone={STATUS_TONE[s.status]}>{STATUS_LABELS[s.status] ?? s.status}</Badge></td>
                    <td className="px-4 py-3 text-right tabular">{s.countedItems}</td>
                    <td className="px-4 py-3 text-right tabular">
                      {s.varianceItems > 0 ? <span className="text-warn font-semibold">{s.varianceItems}</span> : <span className="text-ink-400">0</span>}
                    </td>
                  </tr>
                ))}
            </tbody>
          </table>
        </div>
      </Card>
    </div>
  )
}
