import { useEffect, useRef, useState } from 'react'
import { api, apiErrorMessage } from '../lib/api'
import { unitLabel } from '../lib/units'
import { PageHeader, Card, ErrorBanner } from '../components/ui'

// ─────────────────────────────────────────────────────────────────
// Depo/Raf Transfer (Faz 4F) — mobil TransferScreen'in web eşi.
// POST /api/Inventory/transfer. Parti kimliği (SKT/maliyet) FEFO ile korunur.
// ─────────────────────────────────────────────────────────────────

interface ProductHit { id: string; name: string; barcode: string; unit: string }
interface SourceShelf { shelfId: string; quantity: number; warehouseName?: string; shelfCode?: string }
interface Warehouse { id: string; name: string }
interface TargetShelf { id: string; shelfCode: string }

export default function TransferPage() {
  const [warehouses, setWarehouses] = useState<Warehouse[]>([])
  const [error, setError] = useState('')
  const [ok, setOk] = useState('')

  const [search, setSearch] = useState('')
  const [hits, setHits] = useState<ProductHit[]>([])
  const timer = useRef<number | undefined>(undefined)

  const [product, setProduct] = useState<ProductHit | null>(null)
  const [sourceShelves, setSourceShelves] = useState<SourceShelf[]>([])
  const [fromShelfId, setFromShelfId] = useState('')

  const [toWarehouseId, setToWarehouseId] = useState('')
  const [targetShelves, setTargetShelves] = useState<TargetShelf[]>([])
  const [toShelfId, setToShelfId] = useState('')

  const [quantity, setQuantity] = useState('')
  const [note, setNote] = useState('')
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    api.get('/Warehouses').then((r) => setWarehouses(r.data?.warehouses ?? [])).catch(() => {})
  }, [])

  // Ürün arama (debounce)
  useEffect(() => {
    window.clearTimeout(timer.current)
    if (product || search.trim().length < 2) { setHits([]); return }
    timer.current = window.setTimeout(async () => {
      try {
        const r = await api.get('/Inventory', { params: { search: search.trim(), pageSize: 8 } })
        setHits(r.data?.items ?? [])
      } catch { setHits([]) }
    }, 300)
    return () => window.clearTimeout(timer.current)
  }, [search, product])

  async function pickProduct(p: ProductHit) {
    setProduct(p); setHits([]); setSearch(p.name)
    setFromShelfId(''); setToShelfId('')
    try {
      const r = await api.get(`/Inventory/${p.id}/shelves`)
      setSourceShelves(r.data?.shelves ?? [])
    } catch (e) { setError(apiErrorMessage(e)) }
  }

  function resetProduct() {
    setProduct(null); setSearch(''); setSourceShelves([]); setFromShelfId('')
    setToShelfId(''); setQuantity('')
  }

  async function pickTargetWarehouse(id: string) {
    setToWarehouseId(id); setToShelfId('')
    if (!id) { setTargetShelves([]); return }
    try {
      const r = await api.get(`/Warehouses/${id}/shelves`)
      setTargetShelves(r.data?.shelves ?? [])
    } catch (e) { setError(apiErrorMessage(e)) }
  }

  const fromShelf = sourceShelves.find((s) => s.shelfId === fromShelfId)
  const qty = parseFloat(quantity.replace(',', '.'))
  const qtyValid = Number.isFinite(qty) && qty > 0 && fromShelf ? qty <= fromShelf.quantity : false
  const sameShelf = !!fromShelfId && fromShelfId === toShelfId
  const canSubmit = !!product && !!fromShelfId && !!toShelfId && qtyValid && !sameShelf && !busy

  async function submit() {
    setError(''); setOk('')
    if (!canSubmit) { setError('Ürün, kaynak/hedef raf ve geçerli miktar seçin (hedef ≠ kaynak).'); return }
    setBusy(true)
    try {
      const r = await api.post('/Inventory/transfer', {
        productId: product!.id,
        fromShelfId,
        toShelfId,
        quantity: qty,
        note: note.trim() || null,
      })
      if (r.data?.success) {
        setOk(r.data.message ?? 'Transfer tamamlandı.')
        // kaynak rafları yenile, formu sıfırla
        const fresh = await api.get(`/Inventory/${product!.id}/shelves`)
        setSourceShelves(fresh.data?.shelves ?? [])
        setFromShelfId(''); setToShelfId(''); setQuantity(''); setNote('')
      } else setError(r.data?.message ?? 'Transfer başarısız.')
    } catch (e) { setError(apiErrorMessage(e)) }
    finally { setBusy(false) }
  }

  const inputCls = 'rounded-lg border border-ink-200 bg-white px-3 py-2 text-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100 w-full'
  const labelCls = 'block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5'

  return (
    <div className="p-8 max-w-2xl">
      <PageHeader title="Depo Transfer" subtitle="Raf/depo arası stok taşıma — parti (SKT/maliyet) korunur" />
      <ErrorBanner message={error} />
      {ok && <div className="mb-4 rounded-lg border border-brand-200 bg-brand-50 px-4 py-3 text-sm text-brand-700">{ok}</div>}

      <Card className="p-5">
        {/* Ürün seçimi */}
        <label className={labelCls}>Ürün</label>
        {product ? (
          <div className="flex items-center justify-between rounded-lg border border-brand-200 bg-brand-50 px-3 py-2 mb-4">
            <div className="text-sm">
              <span className="font-medium text-ink-900">{product.name}</span>
              <span className="text-ink-400 ml-2">{product.barcode}</span>
            </div>
            <button className="text-xs text-brand-700 hover:underline" onClick={resetProduct}>Değiştir</button>
          </div>
        ) : (
          <div className="relative mb-4">
            <input className={inputCls} value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Ürün adı veya barkod ara…" />
            {hits.length > 0 && (
              <div className="absolute z-10 mt-1 w-full rounded-lg border border-ink-200 bg-white shadow-lg max-h-64 overflow-y-auto">
                {hits.map((h) => (
                  <button key={h.id} onClick={() => pickProduct(h)} className="block w-full text-left px-3 py-2 text-sm hover:bg-brand-50 border-b border-ink-50 last:border-0">
                    <span className="font-medium text-ink-900">{h.name}</span>
                    <span className="text-ink-400 ml-2">{h.barcode}</span>
                  </button>
                ))}
              </div>
            )}
          </div>
        )}

        {product && (
          <>
            {/* Kaynak raf */}
            <label className={labelCls}>Kaynak Raf</label>
            {sourceShelves.length === 0 ? (
              <p className="text-sm text-ink-400 mb-4">Bu üründe stoklu raf yok.</p>
            ) : (
              <select className={inputCls + ' mb-4'} value={fromShelfId} onChange={(e) => setFromShelfId(e.target.value)}>
                <option value="">— Seçiniz —</option>
                {sourceShelves.map((s) => (
                  <option key={s.shelfId} value={s.shelfId}>
                    {(s.warehouseName ? s.warehouseName + ' / ' : '') + (s.shelfCode ?? '') } — {s.quantity} {unitLabel(product.unit)}
                  </option>
                ))}
              </select>
            )}

            {/* Hedef depo + raf */}
            <div className="grid grid-cols-2 gap-4 mb-4">
              <div>
                <label className={labelCls}>Hedef Depo</label>
                <select className={inputCls} value={toWarehouseId} onChange={(e) => pickTargetWarehouse(e.target.value)}>
                  <option value="">— Seçiniz —</option>
                  {warehouses.map((w) => <option key={w.id} value={w.id}>{w.name}</option>)}
                </select>
              </div>
              <div>
                <label className={labelCls}>Hedef Raf</label>
                <select className={inputCls} value={toShelfId} onChange={(e) => setToShelfId(e.target.value)} disabled={!toWarehouseId}>
                  <option value="">— Seçiniz —</option>
                  {targetShelves.map((s) => <option key={s.id} value={s.id}>{s.shelfCode}</option>)}
                </select>
              </div>
            </div>
            {sameShelf && <p className="text-xs text-crit mb-2">Kaynak ve hedef raf aynı olamaz.</p>}

            <div className="grid grid-cols-2 gap-4 mb-4">
              <div>
                <label className={labelCls}>Miktar {fromShelf && <span className="text-ink-400 normal-case font-normal">(en fazla {fromShelf.quantity})</span>}</label>
                <input className={inputCls} inputMode="decimal" value={quantity} onChange={(e) => setQuantity(e.target.value)} placeholder="0" />
              </div>
              <div>
                <label className={labelCls}>Not (opsiyonel)</label>
                <input className={inputCls} value={note} onChange={(e) => setNote(e.target.value)} />
              </div>
            </div>

            <div className="flex justify-end">
              <button onClick={submit} disabled={!canSubmit} className="rounded-lg bg-brand-600 hover:bg-brand-700 disabled:opacity-50 text-white text-sm font-semibold px-6 py-2.5">
                {busy ? 'Taşınıyor…' : 'Transferi Yap'}
              </button>
            </div>
          </>
        )}
      </Card>
    </div>
  )
}
