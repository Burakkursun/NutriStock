import { useEffect, useState } from 'react'
import { api, apiErrorMessage } from '../lib/api'
import { PageHeader, Card, ErrorBanner } from '../components/ui'
import { useAuth } from '../lib/auth'

// ─────────────────────────────────────────────────────────────────
// Kategoriler — web'den yönetim (mobil CategoryManagement web hali).
//   GET  /api/Categories
//   POST /api/Categories/rename  {from, to}  (hedef varsa birleştirme)
//   POST /api/Categories/clear   {name}
// ─────────────────────────────────────────────────────────────────

interface Category { name: string; productCount: number }

export default function CategoriesPage() {
  const { canManage } = useAuth()
  const [cats, setCats] = useState<Category[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [renameFor, setRenameFor] = useState<Category | null>(null)
  const [renameTo, setRenameTo] = useState('')

  async function load() {
    setLoading(true)
    try {
      const r = await api.get('/Categories')
      if (r.data?.success) setCats(r.data.categories ?? [])
      setError('')
    } catch (e) { setError(apiErrorMessage(e)) }
    finally { setLoading(false) }
  }
  useEffect(() => { load() }, [])

  function flash(m: string) { setNotice(m); window.setTimeout(() => setNotice(''), 3000) }

  async function doRename() {
    if (!renameFor || !renameTo.trim()) return
    try {
      const r = await api.post('/Categories/rename', { from: renameFor.name, to: renameTo.trim() })
      if (r.data?.success) { flash(r.data.message); setRenameFor(null); setRenameTo(''); load() }
      else setError(r.data?.message ?? 'Yeniden adlandırılamadı.')
    } catch (e) { setError(apiErrorMessage(e)) }
  }
  async function doClear(c: Category) {
    if (!confirm("'" + c.name + "' kategorisi " + c.productCount + ' üründen kaldırılacak (ürünler silinmez). Emin misin?')) return
    try {
      const r = await api.post('/Categories/clear', { name: c.name })
      if (r.data?.success) { flash(r.data.message); load() }
      else setError(r.data?.message ?? 'Kaldırılamadı.')
    } catch (e) { setError(apiErrorMessage(e)) }
  }

  const inputCls = 'rounded-lg border border-ink-200 bg-white px-3 py-2 text-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100'

  return (
    <div className="p-8 max-w-3xl">
      <PageHeader title="Kategoriler" subtitle={cats.length + ' kategori'} />
      <ErrorBanner message={error} />
      {notice && <div className="rounded-lg bg-ok-soft text-ok text-sm px-4 py-3 mb-4">{notice}</div>}

      <Card className="overflow-hidden">
        {loading ? (
          <div className="p-8 text-center text-ink-400">Yükleniyor…</div>
        ) : cats.length === 0 ? (
          <div className="p-8 text-center text-ink-400 text-sm">
            Henüz kategori yok. Stok girişinde Kategori alanı doldurulunca burada birikir.
          </div>
        ) : (
          <table className="w-full text-sm">
            <tbody>
              {cats.map((c) => (
                <tr key={c.name} className="border-t border-ink-100 first:border-0">
                  <td className="px-5 py-3 font-medium text-ink-900">{c.name}</td>
                  <td className="px-5 py-3 text-ink-400 text-right w-28 tabular">{c.productCount} ürün</td>
                  {canManage && (
                    <td className="px-5 py-3 text-right w-40">
                      <div className="flex gap-2 justify-end">
                        <button onClick={() => { setRenameFor(c); setRenameTo(c.name) }} className="rounded-lg border border-ink-200 hover:bg-ink-50 text-xs px-2.5 py-1.5">Yeniden Adlandır</button>
                        <button onClick={() => doClear(c)} className="rounded-lg border border-ink-200 hover:bg-ink-50 text-xs px-2.5 py-1.5 text-crit">Kaldır</button>
                      </div>
                    </td>
                  )}
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </Card>

      {renameFor && (
        <div className="fixed inset-0 bg-ink-950/40 grid place-items-center z-50 p-4" onClick={() => setRenameFor(null)}>
          <div className="bg-white rounded-xl w-full max-w-md p-6" onClick={(e) => e.stopPropagation()}>
            <h3 className="text-lg font-bold text-ink-900 mb-2">Yeniden Adlandır</h3>
            <p className="text-sm text-ink-500 mb-4">
              <b>{renameFor.name}</b> → yeni ad. Mevcut bir kategori adı yazarsan ikisi <b>birleştirilir</b>.
            </p>
            <input className={inputCls + ' w-full mb-5'} value={renameTo} onChange={(e) => setRenameTo(e.target.value)} />
            <div className="flex justify-end gap-2">
              <button onClick={() => setRenameFor(null)} className="rounded-lg border border-ink-200 hover:bg-ink-50 text-sm px-4 py-2">Vazgeç</button>
              <button onClick={doRename} className="rounded-lg bg-brand-600 hover:bg-brand-700 text-white text-sm font-semibold px-4 py-2">Uygula</button>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
