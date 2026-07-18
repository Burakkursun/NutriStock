import { useEffect, useState } from 'react'
import { api, apiErrorMessage } from '../lib/api'
import { unitLabel } from '../lib/units'

// ─────────────────────────────────────────────────────────────────
// Genel Bakış — yönetici masaya oturunca gördüğü ilk ekran.
// Kaynak: GET /api/Dashboard/summary (mobil ile aynı endpoint).
// ─────────────────────────────────────────────────────────────────

interface LowStockProduct {
  id: string
  name: string
  barcode: string
  unit: string
  totalQuantity: number
  shelfCode: string
  warehouseName: string
}

interface Summary {
  totalInventoryValue: number
  currency: string
  totalProductCount: number
  activeLocationsCount: number
  lowStockProducts: LowStockProduct[]
}

function money(v: number, currency: string) {
  try {
    return new Intl.NumberFormat('tr-TR', { style: 'currency', currency, maximumFractionDigits: 0 }).format(v)
  } catch {
    return v.toLocaleString('tr-TR') + ' ' + currency
  }
}

export default function DashboardPage() {
  const [data, setData] = useState<Summary | null>(null)
  const [error, setError] = useState('')

  useEffect(() => {
    api.get('/Dashboard/summary')
      .then((res) => setData(res.data))
      .catch((e) => setError(apiErrorMessage(e)))
  }, [])

  return (
    <div className="p-8 max-w-6xl">
      <header className="mb-8">
        <h1 className="text-2xl font-bold text-ink-900">Genel Bakış</h1>
        <p className="text-ink-500 text-sm mt-1">Deponuzun anlık durumu</p>
      </header>

      {error && (
        <div className="rounded-lg bg-crit-soft text-crit text-sm px-4 py-3 mb-6">{error}</div>
      )}

      {/* ── KPI kartları ── */}
      <div className="grid grid-cols-1 sm:grid-cols-3 gap-4 mb-8">
        <StatCard
          label="Toplam Envanter Değeri"
          value={data ? money(data.totalInventoryValue, data.currency) : '—'}
          hint="Mevcut stok × birim fiyat"
        />
        <StatCard
          label="Ürün Çeşidi"
          value={data ? data.totalProductCount.toLocaleString('tr-TR') : '—'}
          hint="Kayıtlı katalog"
        />
        <StatCard
          label="Aktif Lokasyon"
          value={data ? String(data.activeLocationsCount) : '—'}
          hint="Stok barındıran raflar"
        />
      </div>

      {/* ── Kritik stok ── */}
      <section className="bg-white rounded-xl border border-ink-100 overflow-hidden">
        <div className="flex items-baseline justify-between px-5 py-4 border-b border-ink-100">
          <h2 className="font-semibold text-ink-900">Kritik Stok</h2>
          <span className="text-xs text-ink-400">
            {data ? data.lowStockProducts.length + ' ürün eşiğin altında' : ''}
          </span>
        </div>

        {!data ? (
          <div className="p-8 text-center text-ink-400 text-sm">Yükleniyor…</div>
        ) : data.lowStockProducts.length === 0 ? (
          <div className="p-8 text-center text-sm text-ok">Tüm ürünler güvenli stok seviyesinde ✓</div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead>
                <tr className="text-left text-xs uppercase tracking-wide text-ink-400">
                  <th className="px-5 py-2.5 font-semibold">Ürün</th>
                  <th className="px-5 py-2.5 font-semibold">Lokasyon</th>
                  <th className="px-5 py-2.5 font-semibold text-right">Kalan</th>
                </tr>
              </thead>
              <tbody>
                {data.lowStockProducts.map((p) => (
                  <tr key={p.id} className="border-t border-ink-100 hover:bg-ink-50">
                    <td className="px-5 py-3">
                      <div className="font-medium text-ink-900">{p.name}</div>
                      <div className="text-xs text-ink-400">{p.barcode}</div>
                    </td>
                    <td className="px-5 py-3 text-ink-600">
                      {p.warehouseName} / {p.shelfCode}
                    </td>
                    <td className="px-5 py-3 text-right">
                      <span className="inline-block rounded-full bg-crit-soft text-crit font-semibold px-2.5 py-0.5 tabular">
                        {p.totalQuantity} {unitLabel(p.unit)}
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </div>
  )
}

function StatCard({ label, value, hint }: { label: string; value: string; hint: string }) {
  return (
    <div className="bg-white rounded-xl border border-ink-100 p-5">
      <div className="text-xs font-semibold uppercase tracking-wide text-ink-400">{label}</div>
      <div className="text-2xl font-bold text-ink-900 mt-2 tabular">{value}</div>
      <div className="text-xs text-ink-400 mt-1">{hint}</div>
    </div>
  )
}
