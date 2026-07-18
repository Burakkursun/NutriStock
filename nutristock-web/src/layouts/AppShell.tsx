import { useState } from 'react'
import { NavLink, Outlet } from 'react-router-dom'
import { useAuth } from '../lib/auth'
import { api, apiErrorMessage } from '../lib/api'

// ─────────────────────────────────────────────────────────────────
// Uygulama kabuğu: koyu marka sidebar'ı + içerik alanı.
// Menü rol bazlı: Viewer yalnız görüntüleme sayfalarını, Admin her
// şeyi görür. (Asıl zorlama backend policy'lerinde — bu sadece UX.)
// ─────────────────────────────────────────────────────────────────

const ROLE_LABELS: Record<string, string> = {
  Admin: 'Admin',
  Manager: 'Yönetici',
  Staff: 'Personel',
  Viewer: 'Görüntüleyici',
}

interface NavItem {
  to: string
  label: string
  icon: string          // basit emoji ikon — Faz 2B'de ikon setiyle değişecek
  adminOnly?: boolean
}

const NAV: NavItem[] = [
  { to: '/', label: 'Genel Bakış', icon: '▦' },
  { to: '/envanter', label: 'Envanter', icon: '⬡' },
  { to: '/stok-girisi', label: 'Stok Girişi', icon: '＋' },
  { to: '/transfer', label: 'Depo Transfer', icon: '⇆' },
  { to: '/belgeler', label: 'Belgeler', icon: '▤' },
  { to: '/siparisler', label: 'Satın Alma', icon: '⇩' },
  { to: '/sayim', label: 'Sayım', icon: '✓' },
  { to: '/cari', label: 'Cari Hesaplar', icon: '₺' },
  { to: '/finans', label: 'Finans', icon: '◪' },
  { to: '/raporlar', label: 'Raporlar', icon: '◔' },
  { to: '/analiz', label: 'Analiz', icon: '◫' },
  { to: '/skt-raporu', label: 'Parti / SKT', icon: '⏱' },
  { to: '/depolar', label: 'Depolar', icon: '▣' },
  { to: '/kategoriler', label: 'Kategoriler', icon: '❏' },
  { to: '/kullanicilar', label: 'Kullanıcılar', icon: '◉', adminOnly: true },
  { to: '/denetim', label: 'Denetim İzi', icon: '⌖', adminOnly: true },
  { to: '/sistem', label: 'Sistem', icon: '⚙', adminOnly: true },
  { to: '/entegrasyon', label: 'Entegrasyon', icon: '⇄', adminOnly: true },
  { to: '/sirket', label: 'Şirket Profili', icon: '⌂', adminOnly: true },
]

export default function AppShell() {
  const { user, logout, isAdmin } = useAuth()
  const [pwOpen, setPwOpen] = useState(false)

  const items = NAV.filter((n) => !n.adminOnly || isAdmin)

  return (
    <div className="min-h-full flex">
      {/* ── Sidebar ── */}
      <aside className="w-60 shrink-0 bg-brand-950 text-white flex flex-col">
        <div className="flex items-center gap-2.5 px-5 h-16">
          <div className="w-8 h-8 rounded-lg bg-brand-500 grid place-items-center font-extrabold text-sm">
            NS
          </div>
          <span className="font-bold tracking-tight">NutriStock</span>
        </div>

        <nav className="flex-1 px-3 py-2 space-y-1">
          {items.map((n) => (
            <NavLink
              key={n.to}
              to={n.to}
              end={n.to === '/'}
              className={({ isActive }) =>
                'flex items-center gap-3 rounded-lg px-3 py-2.5 text-sm font-medium transition-colors ' +
                (isActive
                  ? 'bg-brand-700 text-white'
                  : 'text-brand-200 hover:bg-brand-900 hover:text-white')
              }
            >
              <span aria-hidden className="text-base leading-none w-5 text-center">{n.icon}</span>
              {n.label}
            </NavLink>
          ))}
        </nav>

        <div className="px-4 py-4 border-t border-brand-900">
          <div className="text-sm font-semibold truncate">{user?.fullName || user?.username}</div>
          <div className="text-xs text-brand-300 mt-0.5">
            {ROLE_LABELS[user?.role ?? ''] ?? user?.role} · @{user?.username}
          </div>
          <button
            onClick={() => setPwOpen(true)}
            className="mt-3 w-full rounded-lg border border-brand-800 hover:bg-brand-900
                       text-brand-200 hover:text-white text-sm py-1.5 transition-colors"
          >
            Parola Değiştir
          </button>
          <button
            onClick={logout}
            className="mt-2 w-full rounded-lg border border-brand-800 hover:bg-brand-900
                       text-brand-200 hover:text-white text-sm py-1.5 transition-colors"
          >
            Çıkış Yap
          </button>
        </div>
      </aside>

      {pwOpen && <ChangePasswordModal onClose={() => setPwOpen(false)} />}

      {/* ── İçerik ── */}
      <main className="flex-1 min-w-0 overflow-auto">
        <Outlet />
      </main>
    </div>
  )
}

// ─── Faz 4F: kendi parolanı değiştir (POST /Auth/change-password) ───
function ChangePasswordModal({ onClose }: { onClose: () => void }) {
  const [current, setCurrent] = useState('')
  const [next, setNext] = useState('')
  const [next2, setNext2] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [ok, setOk] = useState(false)

  async function save() {
    setError('')
    if (!current || !next) { setError('Mevcut ve yeni parola gerekli.'); return }
    if (next.length < 8 || !/[a-zA-Z]/.test(next) || !/[0-9]/.test(next)) {
      setError('Yeni parola en az 8 karakter, en az bir harf ve bir rakam içermeli.'); return
    }
    if (next !== next2) { setError('Yeni parolalar eşleşmiyor.'); return }
    setBusy(true)
    try {
      const r = await api.post('/Auth/change-password', { currentPassword: current, newPassword: next })
      if (r.data?.success !== false) { setOk(true); setTimeout(onClose, 1400) }
      else setError(r.data?.message ?? 'Parola değiştirilemedi.')
    } catch (e) { setError(apiErrorMessage(e)) }
    finally { setBusy(false) }
  }

  const inputCls = 'rounded-lg border border-ink-200 bg-white px-3 py-2 text-sm text-ink-900 outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100 w-full'
  const labelCls = 'block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5'

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4" onClick={onClose}>
      <div className="bg-white rounded-xl shadow-xl w-full max-w-sm p-6" onClick={(e) => e.stopPropagation()}>
        <div className="flex items-start justify-between mb-4">
          <h2 className="text-lg font-bold text-ink-900">Parola Değiştir</h2>
          <button onClick={onClose} className="text-ink-400 hover:text-ink-700 text-xl leading-none">×</button>
        </div>
        {ok ? (
          <div className="rounded-lg border border-brand-200 bg-brand-50 px-4 py-3 text-sm text-brand-700">Parolanız güncellendi ✓</div>
        ) : (
          <div className="space-y-3">
            {error && <div className="rounded-lg bg-crit-soft text-crit text-sm px-3 py-2">{error}</div>}
            <div><label className={labelCls}>Mevcut Parola</label><input type="password" className={inputCls} value={current} onChange={(e) => setCurrent(e.target.value)} /></div>
            <div><label className={labelCls}>Yeni Parola</label><input type="password" className={inputCls} value={next} onChange={(e) => setNext(e.target.value)} /></div>
            <div><label className={labelCls}>Yeni Parola (Tekrar)</label><input type="password" className={inputCls} value={next2} onChange={(e) => setNext2(e.target.value)} /></div>
            <div className="flex justify-end gap-2 pt-2">
              <button onClick={onClose} className="rounded-lg border border-ink-200 hover:bg-ink-50 text-sm px-4 py-2">İptal</button>
              <button onClick={save} disabled={busy} className="rounded-lg bg-brand-600 hover:bg-brand-700 disabled:opacity-60 text-white text-sm font-semibold px-5 py-2">{busy ? 'Kaydediliyor…' : 'Kaydet'}</button>
            </div>
          </div>
        )}
      </div>
    </div>
  )
}
