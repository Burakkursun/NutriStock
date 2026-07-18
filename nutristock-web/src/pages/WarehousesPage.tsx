import { useEffect, useState } from 'react'
import { api, apiErrorMessage } from '../lib/api'
import { num } from '../lib/format'
import { PageHeader, Badge, Card, ErrorBanner } from '../components/ui'
import { useAuth } from '../lib/auth'

// ─────────────────────────────────────────────────────────────────
// Depolar — web'den depo/raf yönetimi (mobil WarehouseManagement web hali).
// Görüntüleme herkese; düzenleme Yönetici+ (backend policy zorlar).
//   GET /api/Warehouses,  POST /api/Warehouses,  DELETE /api/Warehouses/{id}
//   GET /api/Warehouses/{id}/shelves,  POST .../shelves,  DELETE /shelves/{id}
// ─────────────────────────────────────────────────────────────────

interface Warehouse { id: string; name: string; tempType: string; shelfCount: number; productCount: number; totalQuantity: number }
interface Shelf { id: string; shelfCode: string; productCount: number; totalQuantity: number }

const TEMP_LABELS: Record<string, string> = { Cold: 'Soğuk', Dry: 'Kuru', Frozen: 'Donuk' }
const TEMPS = ['Cold', 'Dry', 'Frozen']

export default function WarehousesPage() {
  const { canManage } = useAuth()
  const [warehouses, setWarehouses] = useState<Warehouse[]>([])
  const [error, setError] = useState('')
  const [openId, setOpenId] = useState<string | null>(null)
  const [shelves, setShelves] = useState<Shelf[]>([])
  const [newShelf, setNewShelf] = useState('')

  const [showCreate, setShowCreate] = useState(false)
  const [wName, setWName] = useState('')
  const [wTemp, setWTemp] = useState('Dry')

  async function load() {
    try {
      const r = await api.get('/Warehouses')
      if (r.data?.success) setWarehouses(r.data.warehouses ?? [])
      setError('')
    } catch (e) { setError(apiErrorMessage(e)) }
  }
  useEffect(() => { load() }, [])

  async function loadShelves(id: string) {
    try {
      const r = await api.get('/Warehouses/' + id + '/shelves')
      setShelves(r.data?.shelves ?? [])
    } catch { setShelves([]) }
  }
  function toggle(w: Warehouse) {
    if (openId === w.id) { setOpenId(null); setShelves([]) }
    else { setOpenId(w.id); setNewShelf(''); loadShelves(w.id) }
  }

  async function createWarehouse() {
    if (wName.trim().length < 2) return setError('Depo adı en az 2 karakter.')
    try {
      const r = await api.post('/Warehouses', { name: wName.trim(), tempType: wTemp })
      if (r.data?.success) { setShowCreate(false); setWName(''); setWTemp('Dry'); load() }
      else setError(r.data?.message ?? 'Oluşturulamadı.')
    } catch (e) { setError(apiErrorMessage(e)) }
  }
  async function addShelf() {
    if (!openId || !newShelf.trim()) return
    try {
      const r = await api.post('/Warehouses/' + openId + '/shelves', { shelfCode: newShelf.trim() })
      if (r.data?.success) { setNewShelf(''); loadShelves(openId); load() }
      else setError(r.data?.message ?? 'Raf eklenemedi.')
    } catch (e) { setError(apiErrorMessage(e)) }
  }
  async function delShelf(s: Shelf) {
    if (!confirm(s.shelfCode + ' rafı silinsin mi? (Yalnız boş raflar silinebilir.)')) return
    try {
      const r = await api.delete('/Warehouses/shelves/' + s.id)
      if (r.data?.success && openId) { loadShelves(openId); load() }
      else setError(r.data?.message ?? 'Silinemedi.')
    } catch (e) { setError(apiErrorMessage(e)) }
  }

  const inputCls = 'rounded-lg border border-ink-200 bg-white px-3 py-2 text-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100'

  return (
    <div className="p-8 max-w-4xl">
      <PageHeader
        title="Depolar"
        subtitle={warehouses.length + ' depo'}
        actions={canManage ? (
          <button onClick={() => setShowCreate(true)} className="rounded-lg bg-brand-600 hover:bg-brand-700 text-white text-sm font-semibold px-4 py-2">
            + Yeni Depo
          </button>
        ) : undefined}
      />

      <ErrorBanner message={error} />

      <div className="space-y-3">
        {warehouses.map((w) => (
          <Card key={w.id} className="overflow-hidden">
            <button onClick={() => toggle(w)} className="w-full flex items-center justify-between px-5 py-4 hover:bg-ink-50 text-left">
              <div>
                <div className="font-semibold text-ink-900">{w.name}</div>
                <div className="flex items-center gap-2 mt-1">
                  <Badge tone="ink">{TEMP_LABELS[w.tempType] ?? w.tempType}</Badge>
                  <span className="text-xs text-ink-400">
                    {w.shelfCount} raf · {w.productCount} ürün · {num(w.totalQuantity)} birim
                  </span>
                </div>
              </div>
              <span className="text-ink-300 text-lg">{openId === w.id ? '▾' : '▸'}</span>
            </button>

            {openId === w.id && (
              <div className="px-5 pb-4 border-t border-ink-100 pt-3">
                {shelves.length === 0 ? (
                  <div className="text-ink-400 text-sm py-2">Raf tanımlı değil.</div>
                ) : (
                  <div className="space-y-1">
                    {shelves.map((s) => (
                      <div key={s.id} className="flex items-center justify-between py-1.5">
                        <span className="font-medium text-ink-800 w-24">{s.shelfCode}</span>
                        <span className="flex-1 text-xs text-ink-400">{s.productCount} ürün · {num(s.totalQuantity)} birim</span>
                        {canManage && s.productCount === 0 && s.totalQuantity === 0 && (
                          <button onClick={() => delShelf(s)} className="text-crit hover:text-crit/70 text-sm">Sil</button>
                        )}
                      </div>
                    ))}
                  </div>
                )}
                {canManage && (
                  <div className="flex gap-2 mt-3">
                    <input className={inputCls + ' flex-1'} value={newShelf} onChange={(e) => setNewShelf(e.target.value)} placeholder="Yeni raf kodu (örn. B-2)" />
                    <button onClick={addShelf} className="rounded-lg bg-brand-600 hover:bg-brand-700 text-white text-sm px-4">Ekle</button>
                  </div>
                )}
              </div>
            )}
          </Card>
        ))}
      </div>

      {showCreate && (
        <div className="fixed inset-0 bg-ink-950/40 grid place-items-center z-50 p-4" onClick={() => setShowCreate(false)}>
          <div className="bg-white rounded-xl w-full max-w-md p-6" onClick={(e) => e.stopPropagation()}>
            <h3 className="text-lg font-bold text-ink-900 mb-4">Yeni Depo</h3>
            <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">Depo adı</label>
            <input className={inputCls + ' w-full mb-4'} value={wName} onChange={(e) => setWName(e.target.value)} />
            <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">Sıcaklık tipi</label>
            <div className="flex gap-2 mb-5">
              {TEMPS.map((t) => (
                <button key={t} onClick={() => setWTemp(t)}
                  className={'rounded-lg px-4 py-2 text-sm ' + (wTemp === t ? 'bg-brand-600 text-white' : 'border border-ink-200 hover:bg-ink-50')}>
                  {TEMP_LABELS[t]}
                </button>
              ))}
            </div>
            <div className="flex justify-end gap-2">
              <button onClick={() => setShowCreate(false)} className="rounded-lg border border-ink-200 hover:bg-ink-50 text-sm px-4 py-2">Vazgeç</button>
              <button onClick={createWarehouse} className="rounded-lg bg-brand-600 hover:bg-brand-700 text-white text-sm font-semibold px-4 py-2">Oluştur</button>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
