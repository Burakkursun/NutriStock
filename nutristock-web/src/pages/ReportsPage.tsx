import { useEffect, useState } from 'react'
import { api, apiErrorMessage } from '../lib/api'
import { money, num } from '../lib/format'
import { unitLabel } from '../lib/units'
import { PageHeader, Card, ErrorBanner } from '../components/ui'

// ─────────────────────────────────────────────────────────────────
// Raporlar — aylık Z-raporu: "ne aldık / ne harcadık / ne durumdayız".
//   GET /api/Reports/monthly?year=&month=  → MonthlyReportDto (sarmalanmamış)
// Günlük seriler hafif bir SVG bar grafikle çizilir (kütüphane yok).
// ─────────────────────────────────────────────────────────────────

interface ReportLine { productId: string; productName: string; unit: string; quantity: number; value: number }
interface DailyValue { date: string; value: number }
interface MonthlyReport {
  year: number; month: number; periodLabel: string; currency: string
  totalPurchaseValue: number; purchaseBatchCount: number; totalPurchaseQuantity: number
  topPurchasedProducts: ReportLine[]
  totalConsumptionValue: number; consumptionTransactionCount: number; totalConsumptionQuantity: number
  topConsumedProducts: ReportLine[]
  currentInventoryValue: number; inStockProductCount: number; totalProductCount: number
  lowStockProductCount: number; expiringSoonBatchCount: number; netValueChange: number
  dailyPurchaseSeries: DailyValue[]; dailyConsumptionSeries: DailyValue[]
}

const MONTHS = ['Ocak', 'Şubat', 'Mart', 'Nisan', 'Mayıs', 'Haziran', 'Temmuz', 'Ağustos', 'Eylül', 'Ekim', 'Kasım', 'Aralık']

export default function ReportsPage() {
  const now = new Date()
  const [year, setYear] = useState(now.getFullYear())
  const [month, setMonth] = useState(now.getMonth() + 1)
  const [data, setData] = useState<MonthlyReport | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')

  useEffect(() => {
    setLoading(true)
    api.get('/Reports/monthly', { params: { year, month } })
      .then((r) => { setData(r.data); setError('') })
      .catch((e) => setError(apiErrorMessage(e)))
      .finally(() => setLoading(false))
  }, [year, month])

  function shift(delta: number) {
    let m = month + delta, y = year
    if (m < 1) { m = 12; y-- }
    if (m > 12) { m = 1; y++ }
    setMonth(m); setYear(y)
  }

  const cur = data?.currency ?? 'TRY'

  return (
    <div className="p-8 max-w-6xl">
      <PageHeader
        title="Aylık Rapor"
        subtitle="Ne aldık, ne harcadık, ne durumdayız"
        actions={
          <div className="flex items-center gap-2">
            <button onClick={() => shift(-1)} className="rounded-lg border border-ink-200 hover:bg-ink-50 px-3 py-2 text-sm">←</button>
            <div className="min-w-40 text-center font-semibold text-ink-800">{MONTHS[month - 1]} {year}</div>
            <button onClick={() => shift(1)} className="rounded-lg border border-ink-200 hover:bg-ink-50 px-3 py-2 text-sm">→</button>
          </div>
        }
      />

      <ErrorBanner message={error} />

      {loading ? (
        <div className="text-ink-400 text-center py-16">Yükleniyor…</div>
      ) : !data ? null : (
        <>
          {/* ── Üç ana metrik ── */}
          <div className="grid grid-cols-1 md:grid-cols-3 gap-4 mb-6">
            <BigStat label="Ne Aldık?" value={money(data.totalPurchaseValue, cur)}
              hint={num(data.purchaseBatchCount) + ' parti · ' + num(data.totalPurchaseQuantity) + ' birim'} tone="ok" />
            <BigStat label="Ne Harcadık?" value={money(data.totalConsumptionValue, cur)}
              hint={num(data.consumptionTransactionCount) + ' hareket · ' + num(data.totalConsumptionQuantity) + ' birim'} tone="brand" />
            <BigStat label="Ne Durumdayız?" value={money(data.currentInventoryValue, cur)}
              hint={num(data.inStockProductCount) + ' üründe stok var'} tone="ink" />
          </div>

          {/* ── İkincil metrikler ── */}
          <div className="grid grid-cols-2 md:grid-cols-4 gap-3 mb-8">
            <MiniStat label="Net Değer Değişimi" value={money(data.netValueChange, cur)} accent={data.netValueChange >= 0} />
            <MiniStat label="Kritik Stok" value={num(data.lowStockProductCount) + ' ürün'} />
            <MiniStat label="Yakın SKT" value={num(data.expiringSoonBatchCount) + ' parti'} />
            <MiniStat label="Toplam Katalog" value={num(data.totalProductCount) + ' ürün'} />
          </div>

          {/* ── Günlük seri grafikleri ── */}
          <div className="grid grid-cols-1 lg:grid-cols-2 gap-4 mb-8">
            <SeriesCard title="Günlük Alım" series={data.dailyPurchaseSeries} color="var(--color-ok)" currency={cur} />
            <SeriesCard title="Günlük Tüketim" series={data.dailyConsumptionSeries} color="var(--color-brand-600)" currency={cur} />
          </div>

          {/* ── En çok listeler ── */}
          <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
            <TopList title="En Çok Alınan" lines={data.topPurchasedProducts} currency={cur} />
            <TopList title="En Çok Tüketilen" lines={data.topConsumedProducts} currency={cur} />
          </div>
        </>
      )}
    </div>
  )
}

function BigStat({ label, value, hint, tone }: { label: string; value: string; hint: string; tone: 'ok' | 'brand' | 'ink' }) {
  const bar = tone === 'ok' ? 'bg-ok' : tone === 'brand' ? 'bg-brand-600' : 'bg-ink-400'
  return (
    <Card className="p-5 relative overflow-hidden">
      <div className={'absolute left-0 top-0 bottom-0 w-1 ' + bar} />
      <div className="text-xs font-semibold uppercase tracking-wide text-ink-400">{label}</div>
      <div className="text-2xl font-bold text-ink-900 mt-2 tabular">{value}</div>
      <div className="text-xs text-ink-400 mt-1">{hint}</div>
    </Card>
  )
}

function MiniStat({ label, value, accent }: { label: string; value: string; accent?: boolean }) {
  return (
    <Card className="p-4">
      <div className="text-xs font-semibold uppercase tracking-wide text-ink-400">{label}</div>
      <div className={'text-base font-bold mt-1 tabular ' + (accent === undefined ? 'text-ink-900' : accent ? 'text-ok' : 'text-crit')}>{value}</div>
    </Card>
  )
}

function SeriesCard({ title, series, color, currency }: { title: string; series: DailyValue[]; color: string; currency: string }) {
  const max = Math.max(1, ...series.map((s) => s.value))
  const total = series.reduce((a, s) => a + s.value, 0)
  return (
    <Card className="p-5">
      <div className="flex items-baseline justify-between mb-4">
        <h3 className="font-semibold text-ink-900">{title}</h3>
        <span className="text-sm text-ink-500 tabular">{money(total, currency)}</span>
      </div>
      {series.length === 0 ? (
        <div className="text-ink-400 text-sm py-8 text-center">Bu ay hareket yok.</div>
      ) : (
        <div className="flex items-end gap-0.5 h-28">
          {series.map((s, i) => (
            <div
              key={i}
              title={new Date(s.date).toLocaleDateString('tr-TR') + ': ' + money(s.value, currency)}
              style={{ height: Math.max(2, (s.value / max) * 100) + '%', backgroundColor: color }}
              className="flex-1 rounded-t-sm opacity-80 hover:opacity-100 transition-opacity"
            />
          ))}
        </div>
      )}
    </Card>
  )
}

function TopList({ title, lines, currency }: { title: string; lines: ReportLine[]; currency: string }) {
  return (
    <Card className="overflow-hidden">
      <div className="px-5 py-4 border-b border-ink-100 font-semibold text-ink-900">{title}</div>
      {lines.length === 0 ? (
        <div className="p-8 text-center text-ink-400 text-sm">Veri yok.</div>
      ) : (
        <table className="w-full text-sm">
          <tbody>
            {lines.map((l, i) => (
              <tr key={l.productId} className="border-t border-ink-100">
                <td className="pl-5 pr-2 py-2.5 text-ink-300 tabular w-8">{i + 1}</td>
                <td className="px-2 py-2.5 text-ink-800 font-medium">{l.productName}</td>
                <td className="px-2 py-2.5 text-right text-ink-500 tabular whitespace-nowrap">{num(l.quantity)} {unitLabel(l.unit)}</td>
                <td className="pr-5 pl-2 py-2.5 text-right font-semibold text-ink-900 tabular">{money(l.value, currency)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </Card>
  )
}
