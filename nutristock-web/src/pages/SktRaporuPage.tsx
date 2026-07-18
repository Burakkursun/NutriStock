import { useEffect, useState } from 'react'
import { api, apiErrorMessage } from '../lib/api'
import { unitLabel } from '../lib/units'
import { PageHeader, Card, ErrorBanner } from '../components/ui'

// ─────────────────────────────────────────────────────────────────
// Parti / SKT Raporu (Faz 4F) — GET /api/Reports/expiry.
// GS1-128 lot verisini FEFO (en yakın SKT önce) listeler; geri çağırma
// ve son-kullanma yönetimi için. Lot no ile de aranır.
// ─────────────────────────────────────────────────────────────────

interface ExpiryRow {
  productName: string; barcode: string; lotNumber: string | null
  quantity: number; unit: string; expirationDate: string
  daysToExpiry: number; warehouseName: string; shelfCode: string
}

const WINDOWS = [
  { v: '', l: 'Tümü' }, { v: '7', l: '7 gün' }, { v: '30', l: '30 gün' }, { v: '90', l: '90 gün' },
]

function fmt(iso: string) { return new Date(iso).toLocaleDateString('tr-TR') }
function tone(d: number) {
  if (d < 0) return 'bg-crit-soft text-crit font-semibold'
  if (d <= 7) return 'bg-warn-soft text-warn font-semibold'
  if (d <= 30) return 'text-warn'
  return 'text-ink-600'
}

export default function SktRaporuPage() {
  const [rows, setRows] = useState<ExpiryRow[]>([])
  const [within, setWithin] = useState('30')
  const [search, setSearch] = useState('')
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')

  useEffect(() => {
    setLoading(true)
    api.get('/Reports/expiry', { params: { withinDays: within || undefined, search: search.trim() || undefined } })
      .then((r) => { setRows(r.data?.rows ?? []); setError('') })
      .catch((e) => setError(apiErrorMessage(e)))
      .finally(() => setLoading(false))
  }, [within, search])

  const expired = rows.filter((r) => r.daysToExpiry < 0).length
  const soon = rows.filter((r) => r.daysToExpiry >= 0 && r.daysToExpiry <= 7).length

  const selectCls = 'rounded-lg border border-ink-200 bg-white px-3 py-2 text-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100'

  return (
    <div className="p-8">
      <PageHeader title="Parti / SKT Raporu" subtitle="Parti (lot) ve son kullanma takibi — en yakın önce (FEFO)" />
      <ErrorBanner message={error} />

      <div className="flex flex-wrap items-center gap-3 mb-5">
        <input value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Ürün, barkod veya lot ara…" className={selectCls + ' w-72'} />
        <select value={within} onChange={(e) => setWithin(e.target.value)} className={selectCls}>
          {WINDOWS.map((w) => <option key={w.v} value={w.v}>SKT: {w.l}</option>)}
        </select>
        <div className="flex gap-2 text-sm">
          {expired > 0 && <span className="rounded-full bg-crit-soft text-crit px-3 py-1 font-semibold">{expired} süresi geçmiş</span>}
          {soon > 0 && <span className="rounded-full bg-warn-soft text-warn px-3 py-1 font-semibold">{soon} bu hafta doluyor</span>}
        </div>
      </div>

      <div className="bg-white rounded-xl border border-ink-100 overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="text-left text-xs uppercase tracking-wide text-ink-400 bg-ink-50">
                <th className="px-4 py-3">Ürün</th><th className="px-4 py-3">Parti / Lot</th>
                <th className="px-4 py-3">Lokasyon</th><th className="px-4 py-3 text-right">Miktar</th>
                <th className="px-4 py-3">SKT</th><th className="px-4 py-3 text-right">Kalan Gün</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                <tr><td colSpan={6} className="px-4 py-10 text-center text-ink-400">Yükleniyor…</td></tr>
              ) : rows.length === 0 ? (
                <tr><td colSpan={6} className="px-4 py-10 text-center text-ink-400">Kayıt yok.</td></tr>
              ) : rows.map((r, i) => (
                <tr key={i} className="border-t border-ink-100 hover:bg-brand-50/40">
                  <td className="px-4 py-3">
                    <div className="font-medium text-ink-900">{r.productName}</div>
                    <div className="text-xs text-ink-400">{r.barcode}</div>
                  </td>
                  <td className="px-4 py-3">{r.lotNumber ? <code className="text-ink-700">{r.lotNumber}</code> : <span className="text-ink-300">—</span>}</td>
                  <td className="px-4 py-3 text-ink-600">{r.warehouseName} / {r.shelfCode}</td>
                  <td className="px-4 py-3 text-right tabular">{r.quantity} {unitLabel(r.unit)}</td>
                  <td className="px-4 py-3">{fmt(r.expirationDate)}</td>
                  <td className="px-4 py-3 text-right">
                    <span className={'inline-block rounded-full px-2.5 py-0.5 text-xs ' + tone(r.daysToExpiry)}>
                      {r.daysToExpiry < 0 ? `${-r.daysToExpiry} gün geçti` : `${r.daysToExpiry} gün`}
                    </span>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  )
}
