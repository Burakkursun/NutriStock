import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, apiErrorMessage, STORAGE_KEYS } from '../lib/api'
import { money, num, fmtDate } from '../lib/format'
import { PageHeader, Badge, Card, EmptyRow, ErrorBanner, SearchInput } from '../components/ui'
import { useAuth } from '../lib/auth'

// Faz 4B: e-İrsaliye XML'i yetkili uçtan Bearer header ile blob indir.
async function downloadUbl(docId: string, docNo: string) {
  const token = localStorage.getItem(STORAGE_KEYS.TOKEN)
  const res = await fetch('/api/Documents/' + docId + '/ubl.xml', {
    headers: token ? { Authorization: 'Bearer ' + token } : {},
  })
  const blob = await res.blob()
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = 'eirsaliye-' + (docNo || docId.slice(0, 8)) + '.xml'
  a.click()
  URL.revokeObjectURL(url)
}

// Faz 4H: e-Fatura (UBL Invoice) XML'i indir.
async function downloadEfatura(docId: string, docNo: string) {
  const token = localStorage.getItem(STORAGE_KEYS.TOKEN)
  const res = await fetch('/api/Documents/' + docId + '/efatura.xml', {
    headers: token ? { Authorization: 'Bearer ' + token } : {},
  })
  const blob = await res.blob()
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = 'efatura-' + (docNo || docId.slice(0, 8)) + '.xml'
  a.click()
  URL.revokeObjectURL(url)
}

// ─────────────────────────────────────────────────────────────────
// Belgeler — irsaliye / satış / iade / sayım (salt görüntüleme; oluşturma
// mobilin işi, web denetim + arama yüzeyi). Satıra tıkla → kalem detayı.
//   GET /api/Documents?search=&documentType=&page=&pageSize=  → {items}
//   GET /api/Documents/{id}  → {document: {..., lines[]}}
// ─────────────────────────────────────────────────────────────────

interface DocRow {
  id: string
  documentType: string
  documentNo: string
  partyName: string | null
  documentDate: string
  totalQuantity: number
  totalAmount: number
  lineCount: number
  notes: string | null
}
interface DocLine {
  id: string
  productName: string | null
  sku: string | null
  barcode: string | null
  quantity: number
  unitPrice: number
  lineTotal: number
}
interface DocDetail extends DocRow { lines: DocLine[] }

const TYPE_LABELS: Record<string, string> = {
  PurchaseIn: 'İrsaliye Giriş', Sale: 'Satış / Çıkış', Return: 'İade', Adjustment: 'Sayım Düzeltme',
}
const TYPE_TONE: Record<string, 'ok' | 'brand' | 'warn' | 'ink'> = {
  PurchaseIn: 'ok', Sale: 'brand', Return: 'warn', Adjustment: 'ink',
}
const TYPE_FILTERS = ['', 'PurchaseIn', 'Sale', 'Return', 'Adjustment']

const PAGE_SIZE = 25

export default function DocumentsPage() {
  const nav = useNavigate()
  const { canOperate } = useAuth()
  const [rows, setRows] = useState<DocRow[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [page, setPage] = useState(1)
  const [hasMore, setHasMore] = useState(false)

  const [search, setSearch] = useState('')
  const [debounced, setDebounced] = useState('')
  const [type, setType] = useState('')
  const timer = useRef<number | undefined>(undefined)

  const [openId, setOpenId] = useState<string | null>(null)
  const [detail, setDetail] = useState<DocDetail | null>(null)
  const [detailLoading, setDetailLoading] = useState(false)

  useEffect(() => {
    window.clearTimeout(timer.current)
    timer.current = window.setTimeout(() => { setDebounced(search.trim()); setPage(1) }, 350)
    return () => window.clearTimeout(timer.current)
  }, [search])

  useEffect(() => {
    setLoading(true)
    api.get('/Documents', {
      params: { search: debounced || undefined, documentType: type || undefined, page, pageSize: PAGE_SIZE },
    })
      .then((r) => {
        const items: DocRow[] = r.data?.items ?? []
        setRows(items)
        setHasMore(items.length === PAGE_SIZE)
        setError('')
      })
      .catch((e) => setError(apiErrorMessage(e)))
      .finally(() => setLoading(false))
  }, [debounced, type, page])

  async function toggle(id: string) {
    if (openId === id) { setOpenId(null); setDetail(null); return }
    setOpenId(id); setDetail(null); setDetailLoading(true)
    try {
      const res = await api.get('/Documents/' + id)
      if (res.data?.success) setDetail(res.data.document)
    } catch { /* satır açık kalır, detay boş */ }
    finally { setDetailLoading(false) }
  }

  return (
    <div className="p-8">
      <PageHeader
        title="Belgeler"
        subtitle="İrsaliye, satış, iade ve sayım kayıtları"
        actions={canOperate ? (
          <button onClick={() => nav('/belgeler/yeni')} className="rounded-lg bg-brand-600 hover:bg-brand-700 text-white text-sm font-semibold px-4 py-2">
            + Yeni Belge
          </button>
        ) : undefined}
      />

      <div className="flex flex-wrap gap-3 mb-5">
        <SearchInput value={search} onChange={setSearch} placeholder="Belge no, firma, not…" className="w-72" />
        <div className="flex gap-1.5">
          {TYPE_FILTERS.map((t) => (
            <button
              key={t || 'all'}
              onClick={() => { setType(t); setPage(1) }}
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
                <th className="px-4 py-3 font-semibold">Belge No</th>
                <th className="px-4 py-3 font-semibold">Tür</th>
                <th className="px-4 py-3 font-semibold">Firma</th>
                <th className="px-4 py-3 font-semibold">Tarih</th>
                <th className="px-4 py-3 font-semibold text-right">Kalem</th>
                <th className="px-4 py-3 font-semibold text-right">Tutar</th>
              </tr>
            </thead>
            <tbody>
              {loading && rows.length === 0 ? (
                <EmptyRow colSpan={6} text="Yükleniyor…" />
              ) : rows.length === 0 ? (
                <EmptyRow colSpan={6} text="Belge bulunamadı." />
              ) : (
                rows.map((d) => (
                  <>
                    <tr
                      key={d.id}
                      onClick={() => toggle(d.id)}
                      className="border-t border-ink-100 hover:bg-brand-50/40 cursor-pointer"
                    >
                      <td className="px-4 py-3 font-medium text-ink-900">
                        <span className="text-ink-400 mr-1.5">{openId === d.id ? '▾' : '▸'}</span>
                        {d.documentNo || '(no yok)'}
                      </td>
                      <td className="px-4 py-3"><Badge tone={TYPE_TONE[d.documentType]}>{TYPE_LABELS[d.documentType] ?? d.documentType}</Badge></td>
                      <td className="px-4 py-3 text-ink-600">{d.partyName ?? '—'}</td>
                      <td className="px-4 py-3 text-ink-500">{fmtDate(d.documentDate)}</td>
                      <td className="px-4 py-3 text-right text-ink-500 tabular">{d.lineCount}</td>
                      <td className="px-4 py-3 text-right font-semibold text-ink-900 tabular">{money(d.totalAmount)}</td>
                    </tr>
                    {openId === d.id && (
                      <tr className="bg-ink-50/60">
                        <td colSpan={6} className="px-4 py-3">
                          {detailLoading ? (
                            <div className="text-ink-400 text-sm py-2">Kalemler yükleniyor…</div>
                          ) : detail && detail.lines.length > 0 ? (
                            <div className="rounded-lg border border-ink-200 overflow-hidden bg-white">
                              <table className="w-full text-xs">
                                <thead>
                                  <tr className="text-left text-ink-400 bg-ink-50">
                                    <th className="px-3 py-2 font-semibold">Ürün</th>
                                    <th className="px-3 py-2 font-semibold text-right">Miktar</th>
                                    <th className="px-3 py-2 font-semibold text-right">Birim Fiyat</th>
                                    <th className="px-3 py-2 font-semibold text-right">Tutar</th>
                                  </tr>
                                </thead>
                                <tbody>
                                  {detail.lines.map((l) => (
                                    <tr key={l.id} className="border-t border-ink-100">
                                      <td className="px-3 py-2">
                                        <div className="text-ink-800">{l.productName ?? '—'}</div>
                                        <div className="text-ink-400">{l.barcode ?? l.sku ?? ''}</div>
                                      </td>
                                      <td className="px-3 py-2 text-right tabular">{num(l.quantity)}</td>
                                      <td className="px-3 py-2 text-right tabular">{money(l.unitPrice)}</td>
                                      <td className="px-3 py-2 text-right font-medium tabular">{money(l.lineTotal)}</td>
                                    </tr>
                                  ))}
                                </tbody>
                              </table>
                            </div>
                          ) : (
                            <div className="text-ink-400 text-sm py-2">Kalem yok.</div>
                          )}
                          {detail?.notes && <div className="text-ink-500 text-xs mt-2">Not: {detail.notes}</div>}
                          {/* Faz 4B: belge çıktıları */}
                          <div className="flex gap-2 mt-3">
                            <button
                              onClick={() => window.open('/belgeler/' + d.id + '/yazdir', '_blank')}
                              className="rounded-lg border border-ink-200 bg-white hover:bg-ink-50 text-xs px-3 py-1.5"
                            >
                              🖨 Yazdır / PDF
                            </button>
                            <button
                              onClick={() => downloadUbl(d.id, d.documentNo)}
                              className="rounded-lg border border-ink-200 bg-white hover:bg-ink-50 text-xs px-3 py-1.5"
                            >
                              ⭳ e-İrsaliye (UBL-TR) XML
                            </button>
                            <button
                              onClick={() => downloadEfatura(d.id, d.documentNo)}
                              className="rounded-lg border border-brand-200 text-brand-700 bg-white hover:bg-brand-50 text-xs px-3 py-1.5"
                            >
                              ⭳ e-Fatura (UBL) XML
                            </button>
                          </div>
                        </td>
                      </tr>
                    )}
                  </>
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
