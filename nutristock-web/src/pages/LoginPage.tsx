import { useState, type FormEvent } from 'react'
import { useAuth } from '../lib/auth'

// ─────────────────────────────────────────────────────────────────
// Giriş sayfası — markanın ilk görüldüğü yer.
// Sol: koyu yeşil marka paneli (değer önerisi). Sağ: form.
// ─────────────────────────────────────────────────────────────────

export default function LoginPage() {
  const { login } = useAuth()
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  async function submit(e: FormEvent) {
    e.preventDefault()
    setError('')
    if (!username.trim() || !password) {
      setError('Kullanıcı adı ve parola gerekli.')
      return
    }
    setBusy(true)
    const r = await login(username.trim(), password)
    setBusy(false)
    if (!r.ok) setError(r.message ?? 'Giriş başarısız.')
  }

  return (
    <div className="min-h-full flex">
      {/* Marka paneli */}
      <div className="hidden lg:flex w-[44%] bg-brand-900 text-white flex-col justify-between p-12">
        <div className="flex items-center gap-3">
          <div className="w-10 h-10 rounded-xl bg-brand-500 grid place-items-center font-extrabold text-lg">
            NS
          </div>
          <span className="text-xl font-bold tracking-tight">NutriStock</span>
        </div>

        <div>
          <h1 className="text-4xl font-bold leading-tight text-balance">
            Deponuz cebinizde,<br />kontrolü masanızda.
          </h1>
          <p className="mt-4 text-brand-200 max-w-md leading-relaxed">
            Saha personeli mobil uygulamayla sayar, taşır, okutur —
            siz buradan stokları, belgeleri ve ekibi tek bakışta yönetirsiniz.
          </p>
        </div>

        <div className="text-brand-300 text-sm">
          FIFO/FEFO parti takibi · Çoklu depo · Denetim izi · Rol bazlı yetki
        </div>
      </div>

      {/* Form */}
      <div className="flex-1 grid place-items-center p-6">
        <form onSubmit={submit} className="w-full max-w-sm">
          <div className="lg:hidden flex items-center gap-3 mb-8">
            <div className="w-10 h-10 rounded-xl bg-brand-600 grid place-items-center font-extrabold text-white">
              NS
            </div>
            <span className="text-xl font-bold text-ink-900">NutriStock</span>
          </div>

          <h2 className="text-2xl font-bold text-ink-900">Yönetim Paneli</h2>
          <p className="text-ink-500 mt-1 mb-8 text-sm">Hesabınızla oturum açın.</p>

          <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">
            Kullanıcı adı
          </label>
          <input
            value={username}
            onChange={(e) => setUsername(e.target.value)}
            autoCapitalize="none"
            autoComplete="username"
            className="w-full rounded-lg border border-ink-200 bg-white px-3.5 py-2.5 text-[15px]
                       outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100 mb-4"
          />

          <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">
            Parola
          </label>
          <input
            type="password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            autoComplete="current-password"
            className="w-full rounded-lg border border-ink-200 bg-white px-3.5 py-2.5 text-[15px]
                       outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100"
          />

          {error && (
            <div className="mt-4 rounded-lg bg-crit-soft text-crit text-sm px-3.5 py-2.5">
              {error}
            </div>
          )}

          <button
            type="submit"
            disabled={busy}
            className="mt-6 w-full rounded-lg bg-brand-600 hover:bg-brand-700 disabled:opacity-60
                       text-white font-semibold py-2.5 transition-colors"
          >
            {busy ? 'Giriş yapılıyor…' : 'Giriş Yap'}
          </button>

          <p className="mt-6 text-xs text-ink-400 text-center">
            Parolanızı mı unuttunuz? Yöneticiniz geçici parola atayabilir.
          </p>
        </form>
      </div>
    </div>
  )
}
