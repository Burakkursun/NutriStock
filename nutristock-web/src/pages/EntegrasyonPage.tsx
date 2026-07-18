import { useEffect, useState } from 'react'
import { api, apiErrorMessage } from '../lib/api'
import { PageHeader, Card, ErrorBanner } from '../components/ui'

// ─────────────────────────────────────────────────────────────────
// Entegrasyon (Faz 4E) — Open API anahtarları + Webhook'lar (Admin).
// Dış sistemler (Trendyol/Shopify/ERP) buradan üretilen anahtarla
// /api/public uçlarını çağırır; webhook'lar stok olaylarını iter.
// ─────────────────────────────────────────────────────────────────

interface ApiKeyRow {
  id: string; name: string; prefix: string; scope: string
  isActive: boolean; createdAtUtc: string; lastUsedAtUtc: string | null
}
interface WebhookRow {
  id: string; name: string; url: string; events: string; secret: string
  isActive: boolean; lastDeliveryAtUtc: string | null; lastStatusCode: number | null; failureCount: number
}

const EVENT_LIST = ['stock.added', 'stock.adjusted', 'product.updated', 'product.deleted']

function fmt(iso: string | null) { return iso ? new Date(iso).toLocaleString('tr-TR') : '—' }

export default function EntegrasyonPage() {
  const [keys, setKeys] = useState<ApiKeyRow[]>([])
  const [hooks, setHooks] = useState<WebhookRow[]>([])
  const [error, setError] = useState('')
  const [reload, setReload] = useState(0)

  // yeni anahtar formu
  const [keyName, setKeyName] = useState('')
  const [keyScope, setKeyScope] = useState('read')
  const [newRawKey, setNewRawKey] = useState('')

  // yeni webhook formu
  const [whName, setWhName] = useState('')
  const [whUrl, setWhUrl] = useState('')
  const [whEvents, setWhEvents] = useState('*')

  useEffect(() => {
    api.get('/ApiKeys').then((r) => setKeys(r.data?.keys ?? [])).catch((e) => setError(apiErrorMessage(e)))
    api.get('/Webhooks').then((r) => setHooks(r.data?.webhooks ?? [])).catch(() => {})
  }, [reload])

  async function createKey() {
    if (!keyName.trim()) { setError('Anahtar adı gerekli.'); return }
    try {
      const r = await api.post('/ApiKeys', { name: keyName.trim(), scope: keyScope })
      if (r.data?.success) { setNewRawKey(r.data.rawKey); setKeyName(''); setReload((n) => n + 1) }
    } catch (e) { setError(apiErrorMessage(e)) }
  }
  async function revokeKey(id: string) {
    if (!window.confirm('Bu anahtar iptal edilsin mi? Kullanan sistemler erişimini kaybeder.')) return
    try { await api.delete(`/ApiKeys/${id}`); setReload((n) => n + 1) } catch (e) { setError(apiErrorMessage(e)) }
  }

  async function createHook() {
    if (!whName.trim() || !whUrl.trim()) { setError('Webhook adı ve URL gerekli.'); return }
    try {
      const r = await api.post('/Webhooks', { name: whName.trim(), url: whUrl.trim(), events: whEvents.trim() || '*' })
      if (r.data?.success) { setWhName(''); setWhUrl(''); setWhEvents('*'); setReload((n) => n + 1) }
    } catch (e) { setError(apiErrorMessage(e)) }
  }
  async function testHook(id: string) {
    try { await api.post(`/Webhooks/${id}/test`, {}); setTimeout(() => setReload((n) => n + 1), 2500) }
    catch (e) { setError(apiErrorMessage(e)) }
  }
  async function deleteHook(id: string) {
    if (!window.confirm('Bu webhook aboneliği silinsin mi?')) return
    try { await api.delete(`/Webhooks/${id}`); setReload((n) => n + 1) } catch (e) { setError(apiErrorMessage(e)) }
  }

  const inputCls = 'rounded-lg border border-ink-200 bg-white px-3 py-2 text-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100'
  const labelCls = 'block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5'
  const btn = 'rounded-lg bg-brand-600 hover:bg-brand-700 text-white text-sm font-semibold px-4 py-2'

  return (
    <div className="p-8 max-w-5xl">
      <PageHeader title="Entegrasyon" subtitle="Open API anahtarları ve Webhook'lar — dış sistem entegrasyonu" />
      <ErrorBanner message={error} />

      {/* ── API Anahtarları ── */}
      <Card className="p-5 mb-8">
        <h2 className="text-lg font-bold text-ink-900 mb-1">API Anahtarları</h2>
        <p className="text-sm text-ink-500 mb-4">
          Dış sistemler <code className="bg-ink-100 px-1 rounded">X-Api-Key</code> başlığıyla{' '}
          <code className="bg-ink-100 px-1 rounded">/api/public/*</code> uçlarını çağırır.
        </p>

        {newRawKey && (
          <div className="mb-4 rounded-lg border border-brand-300 bg-brand-50 p-3">
            <div className="text-xs font-semibold text-brand-700 mb-1">Yeni anahtar — yalnız şimdi görünür, kopyalayın:</div>
            <div className="flex items-center gap-2">
              <code className="flex-1 text-sm break-all bg-white rounded px-2 py-1.5 border border-brand-200">{newRawKey}</code>
              <button className="rounded-lg border border-brand-300 text-brand-700 text-xs px-3 py-1.5 hover:bg-brand-100"
                onClick={() => navigator.clipboard?.writeText(newRawKey)}>Kopyala</button>
              <button className="text-ink-400 hover:text-ink-700 px-2" onClick={() => setNewRawKey('')}>×</button>
            </div>
          </div>
        )}

        <div className="flex flex-wrap items-end gap-3 mb-5">
          <div>
            <label className={labelCls}>Ad</label>
            <input className={inputCls + ' w-56'} value={keyName} onChange={(e) => setKeyName(e.target.value)} placeholder="Trendyol Entegrasyonu" />
          </div>
          <div>
            <label className={labelCls}>Kapsam</label>
            <select className={inputCls} value={keyScope} onChange={(e) => setKeyScope(e.target.value)}>
              <option value="read">read (yalnız okuma)</option>
              <option value="write">write (okuma + stok girişi)</option>
            </select>
          </div>
          <button className={btn} onClick={createKey}>Anahtar Oluştur</button>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="text-left text-xs uppercase tracking-wide text-ink-400 bg-ink-50">
                <th className="px-3 py-2">Ad</th><th className="px-3 py-2">Önek</th><th className="px-3 py-2">Kapsam</th>
                <th className="px-3 py-2">Son Kullanım</th><th className="px-3 py-2 text-right">İşlem</th>
              </tr>
            </thead>
            <tbody>
              {keys.length === 0 ? (
                <tr><td colSpan={5} className="px-3 py-6 text-center text-ink-400">Henüz anahtar yok.</td></tr>
              ) : keys.map((k) => (
                <tr key={k.id} className="border-t border-ink-100">
                  <td className="px-3 py-2 font-medium text-ink-900">{k.name}</td>
                  <td className="px-3 py-2"><code className="text-ink-600">{k.prefix}…</code></td>
                  <td className="px-3 py-2">
                    <span className={'rounded-full px-2 py-0.5 text-xs ' + (k.scope === 'write' ? 'bg-warn-soft text-warn' : 'bg-ink-100 text-ink-600')}>{k.scope}</span>
                  </td>
                  <td className="px-3 py-2 text-ink-500">{fmt(k.lastUsedAtUtc)}</td>
                  <td className="px-3 py-2 text-right">
                    <button className="rounded-md border border-crit/30 text-crit hover:bg-crit-soft text-xs px-2.5 py-1" onClick={() => revokeKey(k.id)}>İptal Et</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Card>

      {/* ── Webhook'lar ── */}
      <Card className="p-5">
        <h2 className="text-lg font-bold text-ink-900 mb-1">Webhook'lar</h2>
        <p className="text-sm text-ink-500 mb-4">
          Stok olaylarında abone URL'lere <code className="bg-ink-100 px-1 rounded">HMAC-SHA256</code> imzalı POST gönderilir
          (<code className="bg-ink-100 px-1 rounded">X-NutriStock-Signature</code>).
        </p>

        <div className="flex flex-wrap items-end gap-3 mb-5">
          <div>
            <label className={labelCls}>Ad</label>
            <input className={inputCls + ' w-44'} value={whName} onChange={(e) => setWhName(e.target.value)} placeholder="ERP Bildirimi" />
          </div>
          <div>
            <label className={labelCls}>URL</label>
            <input className={inputCls + ' w-72'} value={whUrl} onChange={(e) => setWhUrl(e.target.value)} placeholder="https://sistem.example.com/hook" />
          </div>
          <div>
            <label className={labelCls}>Olaylar</label>
            <input className={inputCls + ' w-56'} value={whEvents} onChange={(e) => setWhEvents(e.target.value)} placeholder="* veya stock.added,stock.low" />
          </div>
          <button className={btn} onClick={createHook}>Webhook Ekle</button>
        </div>
        <div className="text-xs text-ink-400 mb-4">Olay adları: {EVENT_LIST.join(', ')} · <code>*</code> = tümü</div>

        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="text-left text-xs uppercase tracking-wide text-ink-400 bg-ink-50">
                <th className="px-3 py-2">Ad</th><th className="px-3 py-2">URL</th><th className="px-3 py-2">Olaylar</th>
                <th className="px-3 py-2">Son Teslim</th><th className="px-3 py-2 text-right">İşlem</th>
              </tr>
            </thead>
            <tbody>
              {hooks.length === 0 ? (
                <tr><td colSpan={5} className="px-3 py-6 text-center text-ink-400">Henüz webhook yok.</td></tr>
              ) : hooks.map((w) => (
                <tr key={w.id} className="border-t border-ink-100">
                  <td className="px-3 py-2 font-medium text-ink-900">{w.name}</td>
                  <td className="px-3 py-2 text-ink-600 max-w-[220px] truncate" title={w.url}>{w.url}</td>
                  <td className="px-3 py-2 text-ink-600">{w.events}</td>
                  <td className="px-3 py-2 text-ink-500">
                    {fmt(w.lastDeliveryAtUtc)}
                    {w.lastStatusCode != null && (
                      <span className={'ml-1 text-xs ' + (w.lastStatusCode >= 200 && w.lastStatusCode < 300 ? 'text-brand-600' : 'text-crit')}>
                        ({w.lastStatusCode || 'hata'})
                      </span>
                    )}
                  </td>
                  <td className="px-3 py-2 text-right whitespace-nowrap">
                    <button className="rounded-md border border-ink-200 text-ink-600 hover:bg-ink-50 text-xs px-2.5 py-1 mr-1" onClick={() => testHook(w.id)}>Test</button>
                    <button className="rounded-md border border-crit/30 text-crit hover:bg-crit-soft text-xs px-2.5 py-1" onClick={() => deleteHook(w.id)}>Sil</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Card>
    </div>
  )
}
