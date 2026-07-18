import { useEffect, useState } from 'react'
import { api, apiErrorMessage } from '../lib/api'
import { PageHeader, Card, ErrorBanner } from '../components/ui'

// ─────────────────────────────────────────────────────────────────
// Şirket Profili (Faz 4F) — GET/PUT /api/Company/profile.
// İrsaliye başlığı, para birimi ve sektör ayarı buradan yönetilir.
// ─────────────────────────────────────────────────────────────────

const INDUSTRIES = [
  { v: 'General', l: 'Genel' }, { v: 'Food', l: 'Gıda' },
  { v: 'Mechanical', l: 'Mekanik/Endüstri' }, { v: 'Pharmacy', l: 'Eczane/İlaç' },
]
const CURRENCIES = ['TRY', 'USD', 'EUR']

export default function SirketProfiliPage() {
  const [name, setName] = useState('')
  const [industry, setIndustry] = useState('General')
  const [taxNo, setTaxNo] = useState('')
  const [phone, setPhone] = useState('')
  const [email, setEmail] = useState('')
  const [address, setAddress] = useState('')
  const [currency, setCurrency] = useState('TRY')
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [ok, setOk] = useState('')

  useEffect(() => {
    api.get('/Company/profile')
      .then((r) => {
        const p = r.data?.profile
        if (p) {
          setName(p.name ?? ''); setIndustry(p.industry ?? 'General'); setTaxNo(p.taxNo ?? '')
          setPhone(p.phone ?? ''); setEmail(p.email ?? ''); setAddress(p.address ?? ''); setCurrency(p.currency ?? 'TRY')
        }
      })
      .catch(() => { /* 404 → profil yok, boş form */ })
      .finally(() => setLoading(false))
  }, [])

  async function save() {
    setError(''); setOk('')
    if (!name.trim()) { setError('Firma adı zorunlu.'); return }
    setBusy(true)
    try {
      const r = await api.put('/Company/profile', {
        name: name.trim(), industry, taxNo: taxNo.trim() || null, phone: phone.trim() || null,
        email: email.trim() || null, address: address.trim() || null, currency,
      })
      if (r.data?.success) setOk('Şirket profili kaydedildi.')
      else setError(r.data?.message ?? 'Kaydedilemedi.')
    } catch (e) { setError(apiErrorMessage(e)) }
    finally { setBusy(false) }
  }

  const inputCls = 'rounded-lg border border-ink-200 bg-white px-3 py-2 text-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100 w-full'
  const labelCls = 'block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5'

  return (
    <div className="p-8 max-w-2xl">
      <PageHeader title="Şirket Profili" subtitle="İrsaliye başlığı, sektör ve para birimi" />
      <ErrorBanner message={error} />
      {ok && <div className="mb-4 rounded-lg border border-brand-200 bg-brand-50 px-4 py-3 text-sm text-brand-700">{ok}</div>}

      <Card className="p-5">
        {loading ? <p className="text-ink-400 text-sm">Yükleniyor…</p> : (
          <div className="space-y-4">
            <div>
              <label className={labelCls}>Firma Adı *</label>
              <input className={inputCls} value={name} onChange={(e) => setName(e.target.value)} />
            </div>
            <div className="grid grid-cols-2 gap-4">
              <div>
                <label className={labelCls}>Sektör</label>
                <select className={inputCls} value={industry} onChange={(e) => setIndustry(e.target.value)}>
                  {INDUSTRIES.map((i) => <option key={i.v} value={i.v}>{i.l}</option>)}
                </select>
              </div>
              <div>
                <label className={labelCls}>Para Birimi</label>
                <select className={inputCls} value={currency} onChange={(e) => setCurrency(e.target.value)}>
                  {CURRENCIES.map((c) => <option key={c} value={c}>{c}</option>)}
                </select>
              </div>
            </div>
            <div className="grid grid-cols-2 gap-4">
              <div><label className={labelCls}>Vergi No</label><input className={inputCls} value={taxNo} onChange={(e) => setTaxNo(e.target.value)} /></div>
              <div><label className={labelCls}>Telefon</label><input className={inputCls} value={phone} onChange={(e) => setPhone(e.target.value)} /></div>
            </div>
            <div><label className={labelCls}>E-posta</label><input className={inputCls} value={email} onChange={(e) => setEmail(e.target.value)} /></div>
            <div><label className={labelCls}>Adres</label><textarea className={inputCls + ' h-20 resize-none'} value={address} onChange={(e) => setAddress(e.target.value)} /></div>
            <div className="flex justify-end">
              <button onClick={save} disabled={busy} className="rounded-lg bg-brand-600 hover:bg-brand-700 disabled:opacity-60 text-white text-sm font-semibold px-6 py-2.5">{busy ? 'Kaydediliyor…' : 'Kaydet'}</button>
            </div>
          </div>
        )}
      </Card>
    </div>
  )
}
