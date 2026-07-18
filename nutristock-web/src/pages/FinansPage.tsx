import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, apiErrorMessage } from '../lib/api'
import { money } from '../lib/format'
import { PageHeader, Card, ErrorBanner } from '../components/ui'

// ─────────────────────────────────────────────────────────────────
// Finans / Muhasebe özeti (Faz 4G). Nakit akışı (GET /Reports/finance)
// + cari bakiyelerden (GET /Parties/balances) toplam alacak/borç.
// Cari ekstre ve tahsilat/tediye girişi "Cari Hesaplar" sayfasında.
// ─────────────────────────────────────────────────────────────────

interface Summary { cashInMonth: number; cashOutMonth: number; netMonth: number; cashInTotal: number; cashOutTotal: number; paymentCountMonth: number }
interface Bal { id: string; name: string; balance: number }

export default function FinansPage() {
  const [summary, setSummary] = useState<Summary | null>(null)
  const [customers, setCustomers] = useState<Bal[]>([])
  const [suppliers, setSuppliers] = useState<Bal[]>([])
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    Promise.all([
      api.get('/Reports/finance'),
      api.get('/Parties/balances', { params: { partyType: 'Customer', pageSize: 500 } }),
      api.get('/Parties/balances', { params: { partyType: 'Supplier', pageSize: 500 } }),
    ])
      .then(([f, c, s]) => {
        setSummary(f.data?.summary ?? null)
        setCustomers(c.data?.items ?? [])
        setSuppliers(s.data?.items ?? [])
        setError('')
      })
      .catch((e) => setError(apiErrorMessage(e)))
      .finally(() => setLoading(false))
  }, [])

  const receivable = customers.reduce((s, p) => s + (p.balance || 0), 0)
  const payable = suppliers.reduce((s, p) => s + (p.balance || 0), 0)
  const net = receivable - payable

  const topCustomers = [...customers].sort((a, b) => Math.abs(b.balance) - Math.abs(a.balance)).slice(0, 6)
  const topSuppliers = [...suppliers].sort((a, b) => Math.abs(b.balance) - Math.abs(a.balance)).slice(0, 6)

  const Stat = ({ label, value, tone }: { label: string; value: string; tone?: 'good' | 'crit' | 'brand' }) => (
    <div className="bg-white rounded-xl border border-ink-100 p-5 shadow-sm">
      <div className="text-xs uppercase tracking-wide text-ink-400 font-semibold">{label}</div>
      <div className={'text-2xl font-bold mt-1 tabular ' + (tone === 'good' ? 'text-brand-600' : tone === 'crit' ? 'text-crit' : 'text-ink-900')}>{value}</div>
    </div>
  )

  return (
    <div className="p-8">
      <PageHeader
        title="Finans"
        subtitle="Nakit akışı, alacak/borç ve cari pozisyon"
        actions={<Link to="/cari" className="rounded-lg border border-ink-200 hover:bg-ink-50 text-sm px-4 py-2">Cari & Tahsilat →</Link>}
      />
      <ErrorBanner message={error} />

      {loading ? <p className="text-ink-400 text-sm">Yükleniyor…</p> : (
        <>
          <div className="grid grid-cols-2 lg:grid-cols-4 gap-4 mb-6">
            <Stat label="Toplam Alacak" value={money(receivable)} tone="good" />
            <Stat label="Toplam Borç" value={money(payable)} tone="crit" />
            <Stat label="Net Pozisyon" value={money(net)} tone={net >= 0 ? 'good' : 'crit'} />
            <Stat label="Bu Ay Net Nakit" value={money(summary?.netMonth ?? 0)} tone={(summary?.netMonth ?? 0) >= 0 ? 'good' : 'crit'} />
          </div>

          <div className="grid grid-cols-2 lg:grid-cols-3 gap-4 mb-8">
            <Stat label="Bu Ay Tahsilat" value={money(summary?.cashInMonth ?? 0)} tone="brand" />
            <Stat label="Bu Ay Tediye" value={money(summary?.cashOutMonth ?? 0)} tone="brand" />
            <Stat label="Bu Ay Hareket" value={String(summary?.paymentCountMonth ?? 0) + ' işlem'} tone="brand" />
          </div>

          <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
            <Card className="p-5">
              <div className="flex items-center justify-between mb-3">
                <h2 className="font-bold text-ink-900">En Yüksek Alacaklar <span className="text-ink-400 font-normal text-sm">(müşteri)</span></h2>
                <Link to="/cari" className="text-xs text-brand-700 hover:underline">Tümü →</Link>
              </div>
              {topCustomers.length === 0 ? <p className="text-ink-400 text-sm">Kayıt yok.</p> : (
                <ul className="divide-y divide-ink-50">
                  {topCustomers.map((p) => (
                    <li key={p.id} className="flex items-center justify-between py-2.5">
                      <span className="text-sm text-ink-800">{p.name}</span>
                      <span className={'text-sm font-semibold tabular ' + (p.balance >= 0 ? 'text-brand-600' : 'text-crit')}>{money(p.balance)}</span>
                    </li>
                  ))}
                </ul>
              )}
            </Card>

            <Card className="p-5">
              <div className="flex items-center justify-between mb-3">
                <h2 className="font-bold text-ink-900">En Yüksek Borçlar <span className="text-ink-400 font-normal text-sm">(tedarikçi)</span></h2>
                <Link to="/cari" className="text-xs text-brand-700 hover:underline">Tümü →</Link>
              </div>
              {topSuppliers.length === 0 ? <p className="text-ink-400 text-sm">Kayıt yok.</p> : (
                <ul className="divide-y divide-ink-50">
                  {topSuppliers.map((p) => (
                    <li key={p.id} className="flex items-center justify-between py-2.5">
                      <span className="text-sm text-ink-800">{p.name}</span>
                      <span className={'text-sm font-semibold tabular ' + (p.balance >= 0 ? 'text-crit' : 'text-brand-600')}>{money(p.balance)}</span>
                    </li>
                  ))}
                </ul>
              )}
            </Card>
          </div>
        </>
      )}
    </div>
  )
}
