import { useEffect, useRef, useState } from 'react'
import { api, apiErrorMessage } from '../lib/api'
import { money, fmtDate } from '../lib/format'
import { PageHeader, Badge, Card, EmptyRow, ErrorBanner, SearchInput } from '../components/ui'
import { useAuth } from '../lib/auth'

// ─────────────────────────────────────────────────────────────────
// Cari — tedarikçi/müşteri bakiyeleri + ekstre (mobil PartiesList/Detail web).
//   GET /api/Parties/balances?search=&partyType=  → {items}
//   GET /api/Parties/{id}/ledger?take=100         → {ledger}
// ─────────────────────────────────────────────────────────────────

interface PartyRow {
  id: string
  name: string
  partyType: string
  phone: string | null
  city: string | null
  balance: number
}
interface LedgerEntry {
  date: string
  kind: string
  subKind: string
  reference: string | null
  notes: string | null
  amount: number
  runningBalance: number
}
interface Ledger {
  partyName: string
  balance: number
  totalPurchases: number
  totalSales: number
  totalIncoming: number
  totalOutgoing: number
  documentCount: number
  paymentCount: number
  entries: LedgerEntry[]
}

const TYPE_LABELS: Record<string, string> = { Supplier: 'Tedarikçi', Customer: 'Müşteri', Both: 'Her ikisi' }
const TYPE_FILTERS = ['', 'Supplier', 'Customer']

// Bakiye işareti: pozitif = bizim alacağımız (yeşil), negatif = borcumuz (kırmızı).
function balanceTone(v: number): 'ok' | 'crit' | 'ink' {
  if (v > 0.005) return 'ok'
  if (v < -0.005) return 'crit'
  return 'ink'
}

export default function PartiesPage() {
  const { canOperate } = useAuth()
  const [rows, setRows] = useState<PartyRow[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [showCreate, setShowCreate] = useState(false)

  const [search, setSearch] = useState('')
  const [debounced, setDebounced] = useState('')
  const [type, setType] = useState('')
  const timer = useRef<number | undefined>(undefined)

  const [selected, setSelected] = useState<PartyRow | null>(null)
  const [ledger, setLedger] = useState<Ledger | null>(null)
  const [ledgerLoading, setLedgerLoading] = useState(false)

  useEffect(() => {
    window.clearTimeout(timer.current)
    timer.current = window.setTimeout(() => setDebounced(search.trim()), 350)
    return () => window.clearTimeout(timer.current)
  }, [search])

  function reload() {
    setLoading(true)
    api.get('/Parties/balances', { params: { search: debounced || undefined, partyType: type || undefined, pageSize: 100 } })
      .then((r) => { setRows(r.data?.items ?? []); setError('') })
      .catch((e) => setError(apiErrorMessage(e)))
      .finally(() => setLoading(false))
  }
  useEffect(reload, [debounced, type])

  async function openLedger(p: PartyRow) {
    setSelected(p); setLedger(null); setLedgerLoading(true)
    try {
      const res = await api.get('/Parties/' + p.id + '/ledger', { params: { take: 100 } })
      if (res.data?.success) setLedger(res.data.ledger)
    } catch { /* boş kalır */ }
    finally { setLedgerLoading(false) }
  }

  return (
    <div className="p-8">
      <PageHeader
        title="Cari Hesaplar"
        subtitle="Tedarikçi ve müşteri bakiyeleri"
        actions={canOperate ? (
          <button onClick={() => setShowCreate(true)} className="rounded-lg bg-brand-600 hover:bg-brand-700 text-white text-sm font-semibold px-4 py-2">
            + Yeni Cari
          </button>
        ) : undefined}
      />

      <div className="flex flex-wrap gap-3 mb-5">
        <SearchInput value={search} onChange={setSearch} placeholder="Firma adı ara…" className="w-72" />
        <div className="flex gap-1.5">
          {TYPE_FILTERS.map((t) => (
            <button
              key={t || 'all'}
              onClick={() => setType(t)}
              className={
                'rounded-lg px-3 py-2 text-sm font-medium transition-colors ' +
                (type === t ? 'bg-brand-600 text-white' : 'bg-white border border-ink-200 text-ink-600 hover:bg-ink-50')
              }
            >
              {t ? TYPE_LABELS[t] : 'Tümü'}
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
                <th className="px-4 py-3 font-semibold">Firma</th>
                <th className="px-4 py-3 font-semibold">Tür</th>
                <th className="px-4 py-3 font-semibold">İletişim</th>
                <th className="px-4 py-3 font-semibold text-right">Bakiye</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                <EmptyRow colSpan={4} text="Yükleniyor…" />
              ) : rows.length === 0 ? (
                <EmptyRow colSpan={4} text="Cari kaydı bulunamadı." />
              ) : (
                rows.map((p) => (
                  <tr key={p.id} onClick={() => openLedger(p)} className="border-t border-ink-100 hover:bg-brand-50/40 cursor-pointer">
                    <td className="px-4 py-3 font-medium text-ink-900">{p.name}</td>
                    <td className="px-4 py-3"><Badge tone="ink">{TYPE_LABELS[p.partyType] ?? p.partyType}</Badge></td>
                    <td className="px-4 py-3 text-ink-500">{[p.phone, p.city].filter(Boolean).join(' · ') || '—'}</td>
                    <td className="px-4 py-3 text-right">
                      <Badge tone={balanceTone(p.balance)}>{money(p.balance)}</Badge>
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </Card>

      {showCreate && (
        <CreatePartyModal
          onClose={() => setShowCreate(false)}
          onDone={() => { setShowCreate(false); reload() }}
          onError={setError}
        />
      )}

      {/* Ekstre çekmecesi */}
      {selected && (
        <div className="fixed inset-0 bg-ink-950/40 z-50 flex justify-end" onClick={() => setSelected(null)}>
          <div className="bg-ink-50 w-full max-w-2xl h-full overflow-auto shadow-xl" onClick={(e) => e.stopPropagation()}>
            <div className="bg-white border-b border-ink-100 px-6 py-4 flex items-start justify-between sticky top-0">
              <div>
                <h2 className="text-lg font-bold text-ink-900">{selected.name}</h2>
                <p className="text-sm text-ink-500">{TYPE_LABELS[selected.partyType] ?? selected.partyType} ekstresi</p>
              </div>
              <button onClick={() => setSelected(null)} className="text-ink-400 hover:text-ink-700 text-xl leading-none">✕</button>
            </div>

            {ledgerLoading ? (
              <div className="p-8 text-center text-ink-400">Ekstre yükleniyor…</div>
            ) : !ledger ? (
              <div className="p-8 text-center text-ink-400">Ekstre alınamadı.</div>
            ) : (
              <div className="p-6">
                <div className="grid grid-cols-2 gap-3 mb-6">
                  <SummaryTile label="Güncel Bakiye" value={money(ledger.balance)} tone={balanceTone(ledger.balance)} />
                  <SummaryTile label="Belge / Ödeme" value={ledger.documentCount + ' / ' + ledger.paymentCount} />
                  <SummaryTile label="Toplam Alış" value={money(ledger.totalPurchases)} />
                  <SummaryTile label="Toplam Satış" value={money(ledger.totalSales)} />
                </div>

                <Card className="overflow-hidden">
                  <div className="px-4 py-3 border-b border-ink-100 font-semibold text-ink-900 text-sm">Hareketler</div>
                  <div className="overflow-x-auto">
                    <table className="w-full text-xs">
                      <thead>
                        <tr className="text-left text-ink-400 bg-ink-50">
                          <th className="px-3 py-2 font-semibold">Tarih</th>
                          <th className="px-3 py-2 font-semibold">Tür</th>
                          <th className="px-3 py-2 font-semibold">Referans</th>
                          <th className="px-3 py-2 font-semibold text-right">Tutar</th>
                          <th className="px-3 py-2 font-semibold text-right">Bakiye</th>
                        </tr>
                      </thead>
                      <tbody>
                        {ledger.entries.length === 0 ? (
                          <EmptyRow colSpan={5} text="Hareket yok." />
                        ) : (
                          ledger.entries.map((e, i) => (
                            <tr key={i} className="border-t border-ink-100">
                              <td className="px-3 py-2 text-ink-500 whitespace-nowrap">{fmtDate(e.date)}</td>
                              <td className="px-3 py-2">{e.kind === 'Payment' ? 'Ödeme' : (e.subKind || 'Belge')}</td>
                              <td className="px-3 py-2 text-ink-500">{e.reference ?? '—'}</td>
                              <td className={'px-3 py-2 text-right tabular font-medium ' + (e.amount >= 0 ? 'text-ok' : 'text-crit')}>
                                {money(e.amount)}
                              </td>
                              <td className="px-3 py-2 text-right tabular text-ink-600">{money(e.runningBalance)}</td>
                            </tr>
                          ))
                        )}
                      </tbody>
                    </table>
                  </div>
                </Card>
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  )
}

function CreatePartyModal({ onClose, onDone, onError }: { onClose: () => void; onDone: () => void; onError: (m: string) => void }) {
  const [name, setName] = useState('')
  const [partyType, setPartyType] = useState('Supplier')
  const [taxNo, setTaxNo] = useState('')
  const [phone, setPhone] = useState('')
  const [city, setCity] = useState('')
  const [busy, setBusy] = useState(false)

  async function submit() {
    if (name.trim().length < 2) return onError('Firma adı en az 2 karakter.')
    setBusy(true)
    try {
      const r = await api.post('/Parties', {
        name: name.trim(), partyType,
        taxNo: taxNo.trim() || null, phone: phone.trim() || null, city: city.trim() || null,
      })
      if (r.data?.success) onDone()
      else onError(r.data?.message ?? 'Oluşturulamadı.')
    } catch (e) { onError(apiErrorMessage(e)) }
    finally { setBusy(false) }
  }

  const inputCls = 'w-full rounded-lg border border-ink-200 bg-white px-3 py-2 text-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100'
  return (
    <div className="fixed inset-0 bg-ink-950/40 grid place-items-center z-50 p-4" onClick={onClose}>
      <div className="bg-white rounded-xl w-full max-w-md p-6" onClick={(e) => e.stopPropagation()}>
        <h3 className="text-lg font-bold text-ink-900 mb-4">Yeni Cari</h3>
        <div className="space-y-3">
          <div>
            <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">Firma adı</label>
            <input className={inputCls} value={name} onChange={(e) => setName(e.target.value)} />
          </div>
          <div>
            <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">Tür</label>
            <div className="flex gap-2">
              {[['Supplier', 'Tedarikçi'], ['Customer', 'Müşteri'], ['Both', 'Her ikisi']].map(([v, l]) => (
                <button key={v} onClick={() => setPartyType(v)}
                  className={'rounded-lg px-3 py-2 text-sm ' + (partyType === v ? 'bg-brand-600 text-white' : 'border border-ink-200 hover:bg-ink-50')}>
                  {l}
                </button>
              ))}
            </div>
          </div>
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">Vergi No</label>
              <input className={inputCls} value={taxNo} onChange={(e) => setTaxNo(e.target.value)} />
            </div>
            <div>
              <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">Telefon</label>
              <input className={inputCls} value={phone} onChange={(e) => setPhone(e.target.value)} />
            </div>
          </div>
          <div>
            <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">Şehir</label>
            <input className={inputCls} value={city} onChange={(e) => setCity(e.target.value)} />
          </div>
        </div>
        <div className="flex justify-end gap-2 mt-5">
          <button onClick={onClose} disabled={busy} className="rounded-lg border border-ink-200 hover:bg-ink-50 text-sm px-4 py-2">Vazgeç</button>
          <button onClick={submit} disabled={busy} className="rounded-lg bg-brand-600 hover:bg-brand-700 disabled:opacity-60 text-white text-sm font-semibold px-4 py-2">
            {busy ? '…' : 'Oluştur'}
          </button>
        </div>
      </div>
    </div>
  )
}

function SummaryTile({ label, value, tone }: { label: string; value: string; tone?: 'ok' | 'crit' | 'ink' }) {
  const color = tone === 'ok' ? 'text-ok' : tone === 'crit' ? 'text-crit' : 'text-ink-900'
  return (
    <div className="bg-white rounded-xl border border-ink-100 p-4">
      <div className="text-xs font-semibold uppercase tracking-wide text-ink-400">{label}</div>
      <div className={'text-lg font-bold mt-1 tabular ' + color}>{value}</div>
    </div>
  )
}
