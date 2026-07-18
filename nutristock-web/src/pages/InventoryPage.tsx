import { useEffect, useRef, useState } from 'react'
import { api, apiErrorMessage } from '../lib/api'
import { unitLabel } from '../lib/units'

// ─────────────────────────────────────────────────────────────────
// Envanter — web panelinin ana çalışma yüzeyi.
// Arama + depo/kategori filtresi + sayfalama; mobil ile aynı endpoint
// (GET /api/Inventory), yani her iki istemci de aynı gerçeği görür.
// ─────────────────────────────────────────────────────────────────

interface InventoryItem {
  id: string
  barcode: string
  name: string
  unit: string
  totalQuantity: number
  nearestExpirationDate: string | null
  warehouseName: string
  shelfCode: string
  batchCount: number
  minStockLevel: number
  category: string | null
  brand: string | null
  sku: string | null
  hasImage: boolean
}

interface Paged {
  items: InventoryItem[]
  totalCount: number
  page: number
  pageSize: number
  totalPages: number
  hasMore: boolean
}

interface Warehouse { id: string; name: string }
interface Category { name: string; productCount: number }

const PAGE_SIZE = 25

function fmtDate(iso: string | null) {
  if (!iso) return '—'
  const d = new Date(iso)
  return d.toLocaleDateString('tr-TR')
}

function expiryTone(iso: string | null): string {
  if (!iso) return 'text-ink-400'
  const days = (new Date(iso).getTime() - Date.now()) / 86400000
  if (days < 0) return 'text-crit font-semibold'
  if (days <= 7) return 'text-warn font-semibold'
  return 'text-ink-600'
}

export default function InventoryPage() {
  const [data, setData] = useState<Paged | null>(null)
  const [warehouses, setWarehouses] = useState<Warehouse[]>([])
  const [categories, setCategories] = useState<Category[]>([])
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(true)

  const [search, setSearch] = useState('')
  const [debounced, setDebounced] = useState('')
  const [warehouseId, setWarehouseId] = useState('')
  const [category, setCategory] = useState('')
  const [lowOnly, setLowOnly] = useState(false)
  const [page, setPage] = useState(1)
  const timer = useRef<number | undefined>(undefined)

  // ─── Faz 4D: satır işlemleri (düzenle / sil / hızlı stok) ───
  const [reload, setReload] = useState(0)          // artınca liste yeniden yüklenir
  const [editing, setEditing] = useState<InventoryItem | null>(null)
  const [busyId, setBusyId] = useState<string | null>(null)
  const [toast, setToast] = useState('')

  function flash(msg: string) { setToast(msg); window.setTimeout(() => setToast(''), 2500) }

  async function adjust(p: InventoryItem, delta: number) {
    setBusyId(p.id)
    try {
      await api.post(`/Inventory/${p.id}/adjust`, { delta })
      setReload((n) => n + 1)
    } catch (e) { setError(apiErrorMessage(e)) }
    finally { setBusyId(null) }
  }

  async function remove(p: InventoryItem) {
    if (!window.confirm(`“${p.name}” ürününü silmek (tüm partilerini sıfırlamak) istediğinize emin misiniz?`)) return
    setBusyId(p.id)
    try {
      await api.delete(`/Inventory/${p.id}`)
      flash(`“${p.name}” silindi.`)
      setReload((n) => n + 1)
    } catch (e) { setError(apiErrorMessage(e)) }
    finally { setBusyId(null) }
  }

  // Arama debounce
  useEffect(() => {
    window.clearTimeout(timer.current)
    timer.current = window.setTimeout(() => { setDebounced(search.trim()); setPage(1) }, 350)
    return () => window.clearTimeout(timer.current)
  }, [search])

  // Filtre kaynakları bir kez
  useEffect(() => {
    api.get('/Warehouses').then((r) => setWarehouses(r.data?.warehouses ?? [])).catch(() => {})
    api.get('/Categories').then((r) => setCategories(r.data?.categories ?? [])).catch(() => {})
  }, [])

  // Liste
  useEffect(() => {
    setLoading(true)
    api.get('/Inventory', {
      params: {
        search: debounced || undefined,
        warehouseId: warehouseId || undefined,
        category: category || undefined,
        lowStockOnly: lowOnly || undefined,
        page,
        pageSize: PAGE_SIZE,
      },
    })
      .then((r) => { setData(r.data); setError('') })
      .catch((e) => setError(apiErrorMessage(e)))
      .finally(() => setLoading(false))
  }, [debounced, warehouseId, category, lowOnly, page, reload])

  const selectCls =
    'rounded-lg border border-ink-200 bg-white px-3 py-2 text-sm outline-none ' +
    'focus:border-brand-500 focus:ring-2 focus:ring-brand-100'

  return (
    <div className="p-8">
      <header className="mb-6 flex items-baseline justify-between flex-wrap gap-2">
        <div>
          <h1 className="text-2xl font-bold text-ink-900">Envanter</h1>
          <p className="text-ink-500 text-sm mt-1">
            {data ? data.totalCount.toLocaleString('tr-TR') + ' ürün' : ' '}
          </p>
        </div>
      </header>

      {/* ── Filtre çubuğu ── */}
      <div className="flex flex-wrap gap-3 mb-5">
        <input
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          placeholder="Ürün adı veya barkod ara…"
          className={selectCls + ' w-72'}
        />
        <select
          value={warehouseId}
          onChange={(e) => { setWarehouseId(e.target.value); setPage(1) }}
          className={selectCls}
        >
          <option value="">Tüm depolar</option>
          {warehouses.map((w) => <option key={w.id} value={w.id}>{w.name}</option>)}
        </select>
        <select
          value={category}
          onChange={(e) => { setCategory(e.target.value); setPage(1) }}
          className={selectCls}
        >
          <option value="">Tüm kategoriler</option>
          {categories.map((c) => (
            <option key={c.name} value={c.name}>{c.name} ({c.productCount})</option>
          ))}
        </select>
        <label className="flex items-center gap-2 text-sm text-ink-600 select-none cursor-pointer">
          <input
            type="checkbox"
            checked={lowOnly}
            onChange={(e) => { setLowOnly(e.target.checked); setPage(1) }}
            className="accent-brand-600 w-4 h-4"
          />
          Sadece kritik stok
        </label>
      </div>

      {error && (
        <div className="rounded-lg bg-crit-soft text-crit text-sm px-4 py-3 mb-4">{error}</div>
      )}

      {/* ── Tablo ── */}
      <div className="bg-white rounded-xl border border-ink-100 overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="text-left text-xs uppercase tracking-wide text-ink-400 bg-ink-50">
                <th className="px-4 py-3 font-semibold">Ürün</th>
                <th className="px-4 py-3 font-semibold">Kategori</th>
                <th className="px-4 py-3 font-semibold">Lokasyon</th>
                <th className="px-4 py-3 font-semibold text-right">Stok</th>
                <th className="px-4 py-3 font-semibold text-right">Parti</th>
                <th className="px-4 py-3 font-semibold">Yakın SKT</th>
                <th className="px-4 py-3 font-semibold text-right">İşlemler</th>
              </tr>
            </thead>
            <tbody>
              {loading && !data ? (
                <tr><td colSpan={7} className="px-4 py-10 text-center text-ink-400">Yükleniyor…</td></tr>
              ) : !data || data.items.length === 0 ? (
                <tr><td colSpan={7} className="px-4 py-10 text-center text-ink-400">Filtreye uyan ürün yok.</td></tr>
              ) : (
                data.items.map((p) => {
                  const low = p.minStockLevel > 0 && p.totalQuantity <= p.minStockLevel
                  return (
                    <tr key={p.id} className="border-t border-ink-100 hover:bg-brand-50/40">
                      <td className="px-4 py-3">
                        <div className="flex items-center gap-2">
                          {p.hasImage && <span title="Fotoğraflı" className="text-brand-500">◈</span>}
                          <div>
                            <div className="font-medium text-ink-900">{p.name}</div>
                            <div className="text-xs text-ink-400">
                              {p.barcode}{p.brand ? ' · ' + p.brand : ''}{p.sku ? ' · ' + p.sku : ''}
                            </div>
                          </div>
                        </div>
                      </td>
                      <td className="px-4 py-3 text-ink-600">{p.category || '—'}</td>
                      <td className="px-4 py-3 text-ink-600">
                        {p.warehouseName ? p.warehouseName + ' / ' + p.shelfCode : '—'}
                      </td>
                      <td className="px-4 py-3 text-right">
                        <span className={
                          'inline-block rounded-full px-2.5 py-0.5 font-semibold tabular ' +
                          (low ? 'bg-crit-soft text-crit' : 'bg-ink-100 text-ink-700')
                        }>
                          {p.totalQuantity.toLocaleString('tr-TR')} {unitLabel(p.unit)}
                        </span>
                      </td>
                      <td className="px-4 py-3 text-right text-ink-500 tabular">{p.batchCount}</td>
                      <td className={'px-4 py-3 ' + expiryTone(p.nearestExpirationDate)}>
                        {fmtDate(p.nearestExpirationDate)}
                      </td>
                      <td className="px-4 py-3">
                        <div className="flex items-center justify-end gap-1">
                          <button
                            title="Stok −1"
                            disabled={busyId === p.id}
                            onClick={() => adjust(p, -1)}
                            className="w-7 h-7 rounded-md border border-ink-200 text-ink-600 hover:bg-ink-50 disabled:opacity-40 font-semibold leading-none"
                          >−</button>
                          <button
                            title="Stok +1"
                            disabled={busyId === p.id}
                            onClick={() => adjust(p, 1)}
                            className="w-7 h-7 rounded-md border border-ink-200 text-ink-600 hover:bg-ink-50 disabled:opacity-40 font-semibold leading-none"
                          >+</button>
                          <button
                            title="Düzenle"
                            onClick={() => setEditing(p)}
                            className="ml-1 px-2.5 h-7 rounded-md border border-brand-200 text-brand-700 hover:bg-brand-50 text-xs font-medium"
                          >Düzenle</button>
                          <button
                            title="Sil"
                            disabled={busyId === p.id}
                            onClick={() => remove(p)}
                            className="px-2.5 h-7 rounded-md border border-crit/30 text-crit hover:bg-crit-soft disabled:opacity-40 text-xs font-medium"
                          >Sil</button>
                        </div>
                      </td>
                    </tr>
                  )
                })
              )}
            </tbody>
          </table>
        </div>

        {/* ── Sayfalama ── */}
        {data && data.totalPages > 1 && (
          <div className="flex items-center justify-between px-4 py-3 border-t border-ink-100 text-sm">
            <span className="text-ink-500">
              Sayfa {data.page} / {data.totalPages}
            </span>
            <div className="flex gap-2">
              <button
                disabled={page <= 1}
                onClick={() => setPage(page - 1)}
                className="rounded-lg border border-ink-200 px-3 py-1.5 disabled:opacity-40 hover:bg-ink-50"
              >
                ← Önceki
              </button>
              <button
                disabled={!data.hasMore}
                onClick={() => setPage(page + 1)}
                className="rounded-lg border border-ink-200 px-3 py-1.5 disabled:opacity-40 hover:bg-ink-50"
              >
                Sonraki →
              </button>
            </div>
          </div>
        )}
      </div>

      {toast && (
        <div className="fixed bottom-6 right-6 z-50 rounded-lg bg-ink-900 text-white text-sm px-4 py-2.5 shadow-lg">{toast}</div>
      )}

      {editing && (
        <EditProductModal
          item={editing}
          onClose={() => setEditing(null)}
          onSaved={(msg) => { setEditing(null); flash(msg); setReload((n) => n + 1) }}
          onError={(msg) => { setEditing(null); setError(msg) }}
        />
      )}
    </div>
  )
}

// ─────────────────────────────────────────────────────────────────
// Ürün düzenleme modalı (Faz 4D) — PUT /api/Inventory/{id}.
// Ad, birim, min-stok, kategori, marka, SKU önceden dolu gelir.
// Fiyat listede taşınmadığı için opsiyoneldir: boş = değişmez.
// ─────────────────────────────────────────────────────────────────
const UNIT_OPTIONS = ['Piece', 'Kg', 'Gram', 'Litre', 'Box', 'Package', 'Meter', 'SquareMeter', 'Ton', 'Roll']

function EditProductModal({
  item, onClose, onSaved, onError,
}: {
  item: InventoryItem
  onClose: () => void
  onSaved: (msg: string) => void
  onError: (msg: string) => void
}) {
  const [name, setName] = useState(item.name)
  const [unit, setUnit] = useState(item.unit || 'Piece')
  const [minStock, setMinStock] = useState(String(item.minStockLevel ?? 0))
  const [unitPrice, setUnitPrice] = useState('')
  const [category, setCategory] = useState(item.category ?? '')
  const [brand, setBrand] = useState(item.brand ?? '')
  const [sku, setSku] = useState(item.sku ?? '')
  const [busy, setBusy] = useState(false)

  const inputCls = 'rounded-lg border border-ink-200 bg-white px-3 py-2 text-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100 w-full'
  const labelCls = 'block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5'

  async function save() {
    if (!name.trim()) { onError('Ürün adı boş olamaz.'); return }
    const body: Record<string, unknown> = {
      name: name.trim(),
      unit,
      minStockLevel: parseInt(minStock, 10) || 0,
      category, brand, sku,   // "" gönderilirse backend alanı temizler
    }
    const price = parseFloat(unitPrice.replace(',', '.'))
    if (unitPrice.trim() && Number.isFinite(price) && price >= 0) body.unitPrice = price
    setBusy(true)
    try {
      const r = await api.put(`/Inventory/${item.id}`, body)
      if (r.data?.success) onSaved(`“${name.trim()}” güncellendi.`)
      else onError(r.data?.message ?? 'Güncellenemedi.')
    } catch (e) { onError(apiErrorMessage(e)) }
    finally { setBusy(false) }
  }

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4" onClick={onClose}>
      <div className="bg-white rounded-xl shadow-xl w-full max-w-lg p-6" onClick={(e) => e.stopPropagation()}>
        <div className="flex items-start justify-between mb-1">
          <h2 className="text-lg font-bold text-ink-900">Ürünü Düzenle</h2>
          <button onClick={onClose} className="text-ink-400 hover:text-ink-700 text-xl leading-none">×</button>
        </div>
        <p className="text-xs text-ink-400 mb-4">Barkod: {item.barcode} (değiştirilemez)</p>

        <div className="space-y-4">
          <div>
            <label className={labelCls}>Ürün Adı</label>
            <input className={inputCls} value={name} onChange={(e) => setName(e.target.value)} />
          </div>
          <div className="grid grid-cols-2 gap-4">
            <div>
              <label className={labelCls}>Birim</label>
              <select className={inputCls} value={unit} onChange={(e) => setUnit(e.target.value)}>
                {UNIT_OPTIONS.map((u) => <option key={u} value={u}>{unitLabel(u)}</option>)}
              </select>
            </div>
            <div>
              <label className={labelCls}>Min. Stok</label>
              <input className={inputCls} inputMode="numeric" value={minStock} onChange={(e) => setMinStock(e.target.value)} />
            </div>
          </div>
          <div className="grid grid-cols-2 gap-4">
            <div>
              <label className={labelCls}>Satış Fiyatı (₺)</label>
              <input className={inputCls} inputMode="decimal" value={unitPrice} onChange={(e) => setUnitPrice(e.target.value)} placeholder="Boş = değişmez" />
            </div>
            <div>
              <label className={labelCls}>Kategori</label>
              <input className={inputCls} value={category} onChange={(e) => setCategory(e.target.value)} />
            </div>
          </div>
          <div className="grid grid-cols-2 gap-4">
            <div>
              <label className={labelCls}>Marka</label>
              <input className={inputCls} value={brand} onChange={(e) => setBrand(e.target.value)} />
            </div>
            <div>
              <label className={labelCls}>SKU</label>
              <input className={inputCls} value={sku} onChange={(e) => setSku(e.target.value)} />
            </div>
          </div>
        </div>

        <div className="flex justify-end gap-2 mt-6">
          <button onClick={onClose} className="rounded-lg border border-ink-200 hover:bg-ink-50 text-sm px-4 py-2">İptal</button>
          <button onClick={save} disabled={busy} className="rounded-lg bg-brand-600 hover:bg-brand-700 disabled:opacity-60 text-white text-sm font-semibold px-5 py-2">
            {busy ? 'Kaydediliyor…' : 'Kaydet'}
          </button>
        </div>
      </div>
    </div>
  )
}
