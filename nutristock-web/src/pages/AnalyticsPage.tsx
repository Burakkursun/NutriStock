import { useEffect, useState } from 'react'
import { api, apiErrorMessage, STORAGE_KEYS } from '../lib/api'
import { money, num, fmtDate } from '../lib/format'
import { unitLabel } from '../lib/units'
import { PageHeader, Badge, Card, ErrorBanner } from '../components/ui'

// ─────────────────────────────────────────────────────────────────
// Analiz — ABC + devir hızı + değerleme (Faz 4A).
//   GET /api/Reports/abc | /turnover?from=&to= | /valuation
//   GET /api/Reports/analytics.xlsx  (Excel indir)
// ─────────────────────────────────────────────────────────────────

interface AbcRow { productId: string; productName: string; category: string | null; quantity: number; unitPrice: number; value: number; valuePercent: number; cumulativePercent: number; class: string }
interface Abc { currency: string; totalValue: number; countA: number; countB: number; countC: number; valueA: number; valueB: number; valueC: number; rows: AbcRow[] }
interface TurnRow { productId: string; productName: string; unit: string | null; consumedQuantity: number; consumedValue: number; currentStock: number; turnoverRatio: number }
interface Turnover { from: string; to: string; totalConsumptionValue: number; currentInventoryValue: number; overallTurnover: number; daysOnHand: number; topMovers: TurnRow[]; slowMovers: TurnRow[] }
interface ValRow { label: string; productCount: number; quantity: number; value: number; percent: number }
interface Valuation { totalValue: number; productCount: number; byCategory: ValRow[]; byWarehouse: ValRow[] }

const CLASS_TONE: Record<string, 'brand' | 'ok' | 'ink'> = { A: 'brand', B: 'ok', C: 'ink' }

export default function AnalyticsPage() {
  const [abc, setAbc] = useState<Abc | null>(null)
  const [turnover, setTurnover] = useState<Turnover | null>(null)
  const [valuation, setValuation] = useState<Valuation | null>(null)
  const [error, setError] = useState('')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')

  function loadTurnover() {
    api.get('/Reports/turnover', { params: { from: from || undefined, to: to || undefined } })
      .then((r) => setTurnover(r.data?.report)).catch((e) => setError(apiErrorMessage(e)))
  }

  useEffect(() => {
    api.get('/Reports/abc').then((r) => setAbc(r.data?.report)).catch((e) => setError(apiErrorMessage(e)))
    api.get('/Reports/valuation').then((r) => setValuation(r.data?.report)).catch(() => {})
    loadTurnover()
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  // Excel: yetkili uç, Bearer header ile blob indir.
  async function downloadExcel() {
    try {
      const token = localStorage.getItem(STORAGE_KEYS.TOKEN)
      const res = await fetch('/api/Reports/analytics.xlsx' + (from || to ? ('?from=' + (from || '') + '&to=' + (to || '')) : ''), {
        headers: token ? { Authorization: 'Bearer ' + token } : {},
      })
      const blob = await res.blob()
      const url = URL.createObjectURL(blob)
      const a = document.createElement('a')
      a.href = url
      a.download = 'nutristock-analiz.xlsx'
      a.click()
      URL.revokeObjectURL(url)
    } catch (e) { setError(apiErrorMessage(e)) }
  }

  const cur = abc?.currency ?? 'TRY'

  return (
    <div className="p-8 max-w-6xl">
      <PageHeader
        title="Analiz"
        subtitle="ABC analizi, stok devir hızı ve değerleme"
        actions={
          <button onClick={downloadExcel} className="rounded-lg bg-brand-600 hover:bg-brand-700 text-white text-sm font-semibold px-4 py-2">
            ⭳ Excel İndir
          </button>
        }
      />
      <ErrorBanner message={error} />

      {/* ── ABC ── */}
      <Card className="p-6 mb-6">
        <h2 className="font-semibold text-ink-900 mb-4">ABC Analizi</h2>
        {!abc ? <div className="text-ink-400">Yükleniyor…</div> : (
          <>
            <div className="grid grid-cols-3 gap-4 mb-5">
              <AbcTile cls="A" count={abc.countA} value={abc.valueA} total={abc.totalValue} cur={cur} />
              <AbcTile cls="B" count={abc.countB} value={abc.valueB} total={abc.totalValue} cur={cur} />
              <AbcTile cls="C" count={abc.countC} value={abc.valueC} total={abc.totalValue} cur={cur} />
            </div>
            <div className="overflow-x-auto">
              <table className="w-full text-sm">
                <thead>
                  <tr className="text-left text-xs uppercase tracking-wide text-ink-400 bg-ink-50">
                    <th className="px-3 py-2 font-semibold">Sınıf</th>
                    <th className="px-3 py-2 font-semibold">Ürün</th>
                    <th className="px-3 py-2 font-semibold text-right">Değer</th>
                    <th className="px-3 py-2 font-semibold text-right">Pay %</th>
                    <th className="px-3 py-2 font-semibold text-right">Kümülatif %</th>
                  </tr>
                </thead>
                <tbody>
                  {abc.rows.slice(0, 15).map((r) => (
                    <tr key={r.productId} className="border-t border-ink-100">
                      <td className="px-3 py-2"><Badge tone={CLASS_TONE[r.class]}>{r.class}</Badge></td>
                      <td className="px-3 py-2 font-medium text-ink-800">{r.productName}</td>
                      <td className="px-3 py-2 text-right tabular">{money(r.value, cur)}</td>
                      <td className="px-3 py-2 text-right tabular text-ink-500">%{r.valuePercent}</td>
                      <td className="px-3 py-2 text-right tabular text-ink-400">%{r.cumulativePercent}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {abc.rows.length > 15 && <p className="text-xs text-ink-400 mt-2">İlk 15 gösteriliyor · tümü için Excel indir.</p>}
            </div>
          </>
        )}
      </Card>

      {/* ── Devir Hızı ── */}
      <Card className="p-6 mb-6">
        <div className="flex items-center justify-between flex-wrap gap-3 mb-4">
          <h2 className="font-semibold text-ink-900">Stok Devir Hızı</h2>
          <div className="flex items-center gap-2 text-sm">
            <input type="date" value={from} onChange={(e) => setFrom(e.target.value)} className="rounded-lg border border-ink-200 px-2 py-1.5 outline-none focus:border-brand-500" />
            <span className="text-ink-400">→</span>
            <input type="date" value={to} onChange={(e) => setTo(e.target.value)} className="rounded-lg border border-ink-200 px-2 py-1.5 outline-none focus:border-brand-500" />
            <button onClick={loadTurnover} className="rounded-lg border border-ink-200 hover:bg-ink-50 px-3 py-1.5">Uygula</button>
          </div>
        </div>
        {!turnover ? <div className="text-ink-400">Yükleniyor…</div> : (
          <>
            <div className="grid grid-cols-2 md:grid-cols-4 gap-4 mb-5">
              <Metric label="Dönem Tüketimi" value={money(turnover.totalConsumptionValue, cur)} />
              <Metric label="Envanter Değeri" value={money(turnover.currentInventoryValue, cur)} />
              <Metric label="Devir Oranı" value={String(turnover.overallTurnover)} />
              <Metric label="Tahmini Stok" value={num(turnover.daysOnHand) + ' gün'} />
            </div>
            <div className="text-xs text-ink-400 mb-3">{fmtDate(turnover.from)} → {fmtDate(turnover.to)}</div>
            <h3 className="text-sm font-semibold text-ink-700 mb-2">En Çok Hareket Edenler</h3>
            {turnover.topMovers.length === 0 ? (
              <p className="text-ink-400 text-sm">Bu dönemde tüketim hareketi yok.</p>
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full text-sm">
                  <thead>
                    <tr className="text-left text-xs uppercase tracking-wide text-ink-400">
                      <th className="py-1.5 font-semibold">Ürün</th>
                      <th className="py-1.5 font-semibold text-right">Tüketilen</th>
                      <th className="py-1.5 font-semibold text-right">Değer</th>
                      <th className="py-1.5 font-semibold text-right">Mevcut</th>
                    </tr>
                  </thead>
                  <tbody>
                    {turnover.topMovers.map((r) => (
                      <tr key={r.productId} className="border-t border-ink-100">
                        <td className="py-1.5 text-ink-800">{r.productName}</td>
                        <td className="py-1.5 text-right tabular">{num(r.consumedQuantity)} {unitLabel(r.unit || '')}</td>
                        <td className="py-1.5 text-right tabular font-medium">{money(r.consumedValue, cur)}</td>
                        <td className="py-1.5 text-right tabular text-ink-500">{num(r.currentStock)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </>
        )}
      </Card>

      {/* ── Değerleme ── */}
      <Card className="p-6">
        <h2 className="font-semibold text-ink-900 mb-1">Envanter Değerlemesi</h2>
        {!valuation ? <div className="text-ink-400">Yükleniyor…</div> : (
          <>
            <p className="text-2xl font-bold text-ink-900 tabular mb-5">{money(valuation.totalValue, cur)} <span className="text-sm font-normal text-ink-400">· {num(valuation.productCount)} ürün</span></p>
            <div className="grid grid-cols-1 md:grid-cols-2 gap-6">
              <Breakdown title="Kategoriye Göre" rows={valuation.byCategory} cur={cur} />
              <Breakdown title="Depoya Göre" rows={valuation.byWarehouse} cur={cur} />
            </div>
          </>
        )}
      </Card>
    </div>
  )
}

function AbcTile({ cls, count, value, total, cur }: { cls: string; count: number; value: number; total: number; cur: string }) {
  const pct = total > 0 ? Math.round(value / total * 100) : 0
  const bar = cls === 'A' ? 'bg-brand-600' : cls === 'B' ? 'bg-ok' : 'bg-ink-400'
  return (
    <div className="rounded-xl border border-ink-100 p-4">
      <div className="flex items-center gap-2 mb-2">
        <span className={'w-7 h-7 rounded-lg grid place-items-center text-white font-bold text-sm ' + bar}>{cls}</span>
        <span className="text-sm text-ink-500">{count} ürün</span>
      </div>
      <div className="text-lg font-bold text-ink-900 tabular">{money(value, cur)}</div>
      <div className="text-xs text-ink-400">değerin %{pct}'i</div>
    </div>
  )
}

function Metric({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-xl border border-ink-100 p-4">
      <div className="text-xs font-semibold uppercase tracking-wide text-ink-400">{label}</div>
      <div className="text-lg font-bold text-ink-900 mt-1 tabular">{value}</div>
    </div>
  )
}

function Breakdown({ title, rows, cur }: { title: string; rows: ValRow[]; cur: string }) {
  const max = Math.max(1, ...rows.map((r) => r.value))
  return (
    <div>
      <h3 className="text-sm font-semibold text-ink-700 mb-3">{title}</h3>
      <div className="space-y-2.5">
        {rows.length === 0 ? <p className="text-ink-400 text-sm">Veri yok.</p> : rows.map((r) => (
          <div key={r.label}>
            <div className="flex justify-between text-sm mb-0.5">
              <span className="text-ink-700">{r.label} <span className="text-ink-400">({r.productCount})</span></span>
              <span className="tabular font-medium text-ink-800">{money(r.value, cur)} <span className="text-ink-400 text-xs">%{r.percent}</span></span>
            </div>
            <div className="h-2 rounded-full bg-ink-100 overflow-hidden">
              <div className="h-full bg-brand-500 rounded-full" style={{ width: (r.value / max * 100) + '%' }} />
            </div>
          </div>
        ))}
      </div>
    </div>
  )
}
