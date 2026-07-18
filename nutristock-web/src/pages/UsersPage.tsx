import { useEffect, useState } from 'react'
import { api, apiErrorMessage } from '../lib/api'
import { fmtRelative } from '../lib/format'
import { PageHeader, Badge, Card, EmptyRow, ErrorBanner } from '../components/ui'

// ─────────────────────────────────────────────────────────────────
// Kullanıcılar — Admin'in hesap yönetimi (mobil UserManagementScreen web hali).
//   GET  /api/Users
//   POST /api/Auth/register
//   PUT  /api/Users/{id}
//   POST /api/Users/{id}/reset-password
// Öz-kilitleme korumaları backend'de; UI kendi hesabına düzenleme sunmaz.
// ─────────────────────────────────────────────────────────────────

interface UserRow {
  id: string
  username: string
  fullName: string
  role: 'Admin' | 'Manager' | 'Staff' | 'Viewer'
  isActive: boolean
  mustChangePassword: boolean
  createdAt: string
  lastLoginAtUtc: string | null
}

const ROLES = ['Admin', 'Manager', 'Staff', 'Viewer'] as const
const ROLE_LABELS: Record<string, string> = {
  Admin: 'Admin', Manager: 'Yönetici', Staff: 'Personel', Viewer: 'Görüntüleyici',
}
const ROLE_TONE: Record<string, 'brand' | 'ink' | 'ok' | 'warn'> = {
  Admin: 'brand', Manager: 'ok', Staff: 'ink', Viewer: 'warn',
}

export default function UsersPage({ meId }: { meId: string }) {
  const [users, setUsers] = useState<UserRow[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')

  const [showCreate, setShowCreate] = useState(false)
  const [resetFor, setResetFor] = useState<UserRow | null>(null)

  async function load() {
    setLoading(true)
    try {
      const res = await api.get('/Users')
      if (res.data?.success) setUsers(res.data.users ?? [])
      setError('')
    } catch (e) {
      setError(apiErrorMessage(e))
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => { load() }, [])

  function flash(msg: string) {
    setNotice(msg)
    window.setTimeout(() => setNotice(''), 3000)
  }

  async function patch(u: UserRow, body: Record<string, unknown>, okMsg: string) {
    try {
      const res = await api.put('/Users/' + u.id, body)
      if (res.data?.success) { flash(okMsg); load() }
      else setError(res.data?.message ?? 'Güncellenemedi.')
    } catch (e) {
      setError(apiErrorMessage(e))
    }
  }

  return (
    <div className="p-8 max-w-6xl">
      <PageHeader
        title="Kullanıcılar"
        subtitle={users.length + ' hesap'}
        actions={
          <button
            onClick={() => setShowCreate(true)}
            className="rounded-lg bg-brand-600 hover:bg-brand-700 text-white text-sm font-semibold px-4 py-2"
          >
            + Yeni Kullanıcı
          </button>
        }
      />

      <ErrorBanner message={error} />
      {notice && <div className="rounded-lg bg-ok-soft text-ok text-sm px-4 py-3 mb-4">{notice}</div>}

      <Card className="overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="text-left text-xs uppercase tracking-wide text-ink-400 bg-ink-50">
                <th className="px-4 py-3 font-semibold">Kullanıcı</th>
                <th className="px-4 py-3 font-semibold">Rol</th>
                <th className="px-4 py-3 font-semibold">Durum</th>
                <th className="px-4 py-3 font-semibold">Son Giriş</th>
                <th className="px-4 py-3 font-semibold text-right">İşlemler</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                <EmptyRow colSpan={5} text="Yükleniyor…" />
              ) : users.length === 0 ? (
                <EmptyRow colSpan={5} />
              ) : (
                users.map((u) => {
                  const isSelf = u.id === meId
                  return (
                    <tr key={u.id} className={'border-t border-ink-100 ' + (!u.isActive ? 'opacity-55' : '')}>
                      <td className="px-4 py-3">
                        <div className="font-medium text-ink-900">
                          {u.fullName || u.username}
                          {isSelf && <span className="text-xs text-brand-600 font-semibold"> (sen)</span>}
                        </div>
                        <div className="text-xs text-ink-400">@{u.username}</div>
                      </td>
                      <td className="px-4 py-3">
                        {isSelf ? (
                          <Badge tone={ROLE_TONE[u.role]}>{ROLE_LABELS[u.role]}</Badge>
                        ) : (
                          <select
                            value={u.role}
                            onChange={(e) => patch(u, { role: e.target.value }, 'Rol güncellendi.')}
                            className="rounded-lg border border-ink-200 bg-white px-2 py-1 text-xs outline-none focus:border-brand-500"
                          >
                            {ROLES.map((r) => <option key={r} value={r}>{ROLE_LABELS[r]}</option>)}
                          </select>
                        )}
                      </td>
                      <td className="px-4 py-3">
                        {u.isActive ? <Badge tone="ok">Aktif</Badge> : <Badge tone="crit">Pasif</Badge>}
                        {u.mustChangePassword && <span className="ml-2"><Badge tone="warn">Parola bekliyor</Badge></span>}
                      </td>
                      <td className="px-4 py-3 text-ink-500">{fmtRelative(u.lastLoginAtUtc)}</td>
                      <td className="px-4 py-3">
                        <div className="flex gap-2 justify-end">
                          {!isSelf && (
                            <>
                              <button
                                onClick={() => patch(u, { isActive: !u.isActive },
                                  u.isActive ? 'Hesap pasifleştirildi.' : 'Hesap aktifleştirildi.')}
                                className="rounded-lg border border-ink-200 hover:bg-ink-50 text-xs px-2.5 py-1.5"
                              >
                                {u.isActive ? 'Pasifleştir' : 'Aktifleştir'}
                              </button>
                              <button
                                onClick={() => setResetFor(u)}
                                className="rounded-lg border border-ink-200 hover:bg-ink-50 text-xs px-2.5 py-1.5"
                              >
                                Parola Resetle
                              </button>
                            </>
                          )}
                        </div>
                      </td>
                    </tr>
                  )
                })
              )}
            </tbody>
          </table>
        </div>
      </Card>

      {showCreate && (
        <CreateUserModal
          onClose={() => setShowCreate(false)}
          onDone={(msg) => { setShowCreate(false); flash(msg); load() }}
          onError={setError}
        />
      )}
      {resetFor && (
        <ResetPasswordModal
          user={resetFor}
          onClose={() => setResetFor(null)}
          onDone={(msg) => { setResetFor(null); flash(msg); load() }}
          onError={setError}
        />
      )}
    </div>
  )
}

// ── Modal: yeni kullanıcı ──
function CreateUserModal({
  onClose, onDone, onError,
}: { onClose: () => void; onDone: (m: string) => void; onError: (m: string) => void }) {
  const [username, setUsername] = useState('')
  const [fullName, setFullName] = useState('')
  const [role, setRole] = useState('Staff')
  const [password, setPassword] = useState('')
  const [busy, setBusy] = useState(false)

  async function submit() {
    if (username.trim().length < 3) return onError('Kullanıcı adı en az 3 karakter.')
    if (password.length < 8) return onError('Geçici parola en az 8 karakter.')
    setBusy(true)
    try {
      const res = await api.post('/Auth/register', {
        username: username.trim(), fullName: fullName.trim() || username.trim(), role, password,
      })
      if (res.data?.success) onDone('Kullanıcı oluşturuldu: @' + username.trim())
      else onError(res.data?.message ?? 'Oluşturulamadı.')
    } catch (e) {
      onError(apiErrorMessage(e))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title="Yeni Kullanıcı" onClose={onClose}>
      <Field label="Kullanıcı adı"><input className={inputCls} value={username} onChange={(e) => setUsername(e.target.value)} autoCapitalize="none" /></Field>
      <Field label="Ad Soyad"><input className={inputCls} value={fullName} onChange={(e) => setFullName(e.target.value)} /></Field>
      <Field label="Rol">
        <select className={inputCls} value={role} onChange={(e) => setRole(e.target.value)}>
          {ROLES.map((r) => <option key={r} value={r}>{ROLE_LABELS[r]}</option>)}
        </select>
      </Field>
      <Field label="Geçici parola">
        <input className={inputCls} value={password} onChange={(e) => setPassword(e.target.value)} autoCapitalize="none" />
        <p className="text-xs text-ink-400 mt-1">En az 8 karakter. Kullanıcı ilk girişte kendi parolasını belirleyecek.</p>
      </Field>
      <ModalActions busy={busy} onClose={onClose} onSubmit={submit} submitLabel="Oluştur" />
    </Modal>
  )
}

// ── Modal: parola reset ──
function ResetPasswordModal({
  user, onClose, onDone, onError,
}: { user: UserRow; onClose: () => void; onDone: (m: string) => void; onError: (m: string) => void }) {
  const [pw, setPw] = useState('')
  const [busy, setBusy] = useState(false)

  async function submit() {
    if (pw.length < 8) return onError('Geçici parola en az 8 karakter.')
    setBusy(true)
    try {
      const res = await api.post('/Users/' + user.id + '/reset-password', { newPassword: pw })
      if (res.data?.success) onDone('Geçici parola atandı — ilk girişte değişim zorunlu.')
      else onError(res.data?.message ?? 'Resetlenemedi.')
    } catch (e) {
      onError(apiErrorMessage(e))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal title="Parola Resetle" onClose={onClose}>
      <p className="text-sm text-ink-600 mb-3">
        <b>@{user.username}</b> için geçici parola belirle. Tüm oturumları kapanır ve ilk girişte parolasını değiştirmek zorunda kalır.
      </p>
      <Field label="Geçici parola"><input className={inputCls} value={pw} onChange={(e) => setPw(e.target.value)} autoCapitalize="none" /></Field>
      <ModalActions busy={busy} onClose={onClose} onSubmit={submit} submitLabel="Resetle" />
    </Modal>
  )
}

// ── küçük paylaşılan modal parçaları ──
const inputCls =
  'w-full rounded-lg border border-ink-200 bg-white px-3 py-2 text-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100'

function Modal({ title, onClose, children }: { title: string; onClose: () => void; children: React.ReactNode }) {
  return (
    <div className="fixed inset-0 bg-ink-950/40 grid place-items-center z-50 p-4" onClick={onClose}>
      <div className="bg-white rounded-xl w-full max-w-md p-6" onClick={(e) => e.stopPropagation()}>
        <h3 className="text-lg font-bold text-ink-900 mb-4">{title}</h3>
        {children}
      </div>
    </div>
  )
}
function Field({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="mb-3">
      <label className="block text-xs font-semibold uppercase tracking-wide text-ink-500 mb-1.5">{label}</label>
      {children}
    </div>
  )
}
function ModalActions({ busy, onClose, onSubmit, submitLabel }: { busy: boolean; onClose: () => void; onSubmit: () => void; submitLabel: string }) {
  return (
    <div className="flex justify-end gap-2 mt-5">
      <button onClick={onClose} disabled={busy} className="rounded-lg border border-ink-200 hover:bg-ink-50 text-sm px-4 py-2">Vazgeç</button>
      <button onClick={onSubmit} disabled={busy} className="rounded-lg bg-brand-600 hover:bg-brand-700 disabled:opacity-60 text-white text-sm font-semibold px-4 py-2">
        {busy ? '…' : submitLabel}
      </button>
    </div>
  )
}
