import { useEffect, useRef, useState } from 'react'
import { api, apiErrorMessage } from '../lib/api'
import { fmtDateTime } from '../lib/format'
import { PageHeader, Badge, Card, EmptyRow, ErrorBanner, SearchInput } from '../components/ui'

// ─────────────────────────────────────────────────────────────────
// Denetim İzi — Admin'e özel (mobil AuditLogScreen web hali).
//   GET /api/Audit?search=&action=&failedOnly=&page=&pageSize=
//   GET /api/Audit/actions
// ─────────────────────────────────────────────────────────────────

interface AuditRow {
  id: string
  createdAtUtc: string
  userId: string | null
  username: string | null
  ipAddress: string | null
  action: string
  success: boolean
  detail: string | null
}

const ACTION_LABELS: Record<string, string> = {
  Login: 'Giriş', Logout: 'Çıkış', ChangePassword: 'Parola Değişimi',
  Register: 'Kullanıcı Kaydı', UpdateUser: 'Kullanıcı Güncelleme', ResetPassword: 'Parola Reset',
  AddStock: 'Stok Girişi', UpdateStockQuantity: 'Stok Düzeltme', ConsumeInventory: 'Stok Tüketimi',
  WithdrawStock: 'Stok Çıkışı', DeleteProduct: 'Ürün Silme', TransferStock: 'Transfer',
  WipeInventory: 'Toplu Silme', ImportInventory: 'Excel İçe Aktarım', SetProductImage: 'Ürün Fotoğrafı',
  CreateDocument: 'Belge Oluşturma', DeleteDocument: 'Belge Silme', CreateParty: 'Cari Kartı',
  CreatePayment: 'Ödeme', UpsertCompanyProfile: 'Firma Profili', CreateWarehouse: 'Depo Açma',
  UpdateWarehouse: 'Depo Güncelleme', DeleteWarehouse: 'Depo Silme', CreateShelf: 'Raf Ekleme',
  DeleteShelf: 'Raf Silme', RenameCategory: 'Kategori Adlandırma', ClearCategory: 'Kategori Kaldırma',
  SyncPrices: 'Fiyat Eşitleme',
}
function actionLabel(a: string) { return ACTION_LABELS[a] ?? a }

function summarizeDetail(detail: string | null): string {
  if (!detail) return ''
  try {
    const obj = JSON.parse(detail) as Record<string, unknown>
    const parts: string[] = []
    for (const [k, v] of Object.entries(obj)) {
      if (v === null || v === '' || v === '***') continue
      let s = String(v)
      if (s.length > 40) s = s.slice(0, 40) + '…'
      parts.push(k + ': ' + s)
    }
    return parts.slice(0, 5).join('  ·  ')
  } catch {
    return ''
  }
}

const PAGE_SIZE = 40

export default function AuditPage() {
  const [rows, setRows] = useState<AuditRow[]>([])
  const [actions, setActions] = useState<string[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [hasMore, setHasMore] = useState(false)
  const [page, setPage] = useState(1)

  const [search, setSearch] = useState('')
  const [debounced, setDebounced] = useState('')
  const [action, setAction] = useState('')
  const [failedOnly, setFailedOnly] = useState(false)
  const timer = useRef<number | undefined>(undefined)

  useEffect(() => {
    window.clearTimeout(timer.current)
    timer.current = window.setTimeout(() => { setDebounced(search.trim()); setPage(1) }, 350)
    return () => window.clearTimeout(timer.current)
  }, [search])

  useEffect(() => {
    api.get('/Audit/actions').then((r) => setActions(r.data?.actions ?? [])).catch(() => {})
  }, [])

  useEffect(() => {
    setLoading(true)
    api.get('/Audit', {
      params: {
        search: debounced || undefined,
        action: action || undefined,
        failedOnly: failedOnly || undefined,
        page, pageSize: PAGE_SIZE,
      },
    })
      .then((r) => { setRows(r.data?.items ?? []); setHasMore(!!r.data?.hasMore); setError('') })
      .catch((e) => setError(apiErrorMessage(e)))
      .finally(() => setLoading(false))
  }, [debounced, action, failedOnly, page])

  return (
    <div className="p-8">
      <PageHeader title="Denetim İzi" subtitle="Kim, ne zaman, nereden, ne yaptı" />

      <div className="flex flex-wrap gap-3 mb-5">
        <SearchInput value={search} onChange={setSearch} placeholder="Kullanıcı, işlem, IP, detay…" className="w-72" />
        <select
          value={action}
          onChange={(e) => { setAction(e.target.value); setPage(1) }}
          className="rounded-lg border border-ink-200 bg-white px-3 py-2 text-sm outline-none focus:border-brand-500"
        >
          <option value="">Tüm işlemler</option>
          {actions.map((a) => <option key={a} value={a}>{actionLabel(a)}</option>)}
        </select>
        <label className="flex items-center gap-2 text-sm text-ink-600 cursor-pointer select-none">
          <input type="checkbox" checked={failedOnly} onChange={(e) => { setFailedOnly(e.target.checked); setPage(1) }} className="accent-crit w-4 h-4" />
          Sadece başarısız
        </label>
      </div>

      <ErrorBanner message={error} />

      <Card className="overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="text-left text-xs uppercase tracking-wide text-ink-400 bg-ink-50">
                <th className="px-4 py-3 font-semibold">Zaman</th>
                <th className="px-4 py-3 font-semibold">İşlem</th>
                <th className="px-4 py-3 font-semibold">Kullanıcı</th>
                <th className="px-4 py-3 font-semibold">IP</th>
                <th className="px-4 py-3 font-semibold">Detay</th>
              </tr>
            </thead>
            <tbody>
              {loading && rows.length === 0 ? (
                <EmptyRow colSpan={5} text="Yükleniyor…" />
              ) : rows.length === 0 ? (
                <EmptyRow colSpan={5} text="Filtreye uyan kayıt yok." />
              ) : (
                rows.map((r) => (
                  <tr key={r.id} className={'border-t border-ink-100 ' + (!r.success ? 'bg-crit-soft/40' : '')}>
                    <td className="px-4 py-3 text-ink-500 whitespace-nowrap">{fmtDateTime(r.createdAtUtc)}</td>
                    <td className="px-4 py-3">
                      {r.success
                        ? <Badge tone="brand">{actionLabel(r.action)}</Badge>
                        : <Badge tone="crit">{actionLabel(r.action)} · başarısız</Badge>}
                    </td>
                    <td className="px-4 py-3 font-medium text-ink-700">{r.username ? '@' + r.username : '(anonim)'}</td>
                    <td className="px-4 py-3 text-ink-400 tabular">{r.ipAddress ?? '—'}</td>
                    <td className="px-4 py-3 text-ink-500 max-w-md truncate">{summarizeDetail(r.detail)}</td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>

        {(page > 1 || hasMore) && (
          <div className="flex items-center justify-between px-4 py-3 border-t border-ink-100 text-sm">
            <span className="text-ink-500">Sayfa {page}</span>
            <div className="flex gap-2">
              <button disabled={page <= 1} onClick={() => setPage(page - 1)} className="rounded-lg border border-ink-200 px-3 py-1.5 disabled:opacity-40 hover:bg-ink-50">← Önceki</button>
              <button disabled={!hasMore} onClick={() => setPage(page + 1)} className="rounded-lg border border-ink-200 px-3 py-1.5 disabled:opacity-40 hover:bg-ink-50">Sonraki →</button>
            </div>
          </div>
        )}
      </Card>
    </div>
  )
}
