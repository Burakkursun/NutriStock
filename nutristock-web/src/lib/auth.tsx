import { createContext, useContext, useEffect, useState, useCallback, type ReactNode } from 'react'
import {
  api, applyAuthTokens, clearAuthTokens, getStoredRefreshToken,
  setOnAuthFailure, STORAGE_KEYS, apiErrorMessage,
  type UserSummary,
} from './api'

// ─────────────────────────────────────────────────────────────────
// NutriStock Web — oturum durumu (Faz 2).
// Mobil AuthContext'in web karşılığı; aynı endpoint sözleşmesi.
// ─────────────────────────────────────────────────────────────────

interface AuthState {
  booting: boolean
  user: UserSummary | null
  login: (username: string, password: string) => Promise<{ ok: boolean; message?: string }>
  logout: () => Promise<void>
  // Rol kısayolları — Program.cs'teki policy matrisinin aynası.
  isAdmin: boolean
  canManage: boolean
  canOperate: boolean
}

const AuthContext = createContext<AuthState>({
  booting: true,
  user: null,
  login: async () => ({ ok: false }),
  logout: async () => {},
  isAdmin: false,
  canManage: false,
  canOperate: false,
})

export function AuthProvider({ children }: { children: ReactNode }) {
  const [booting, setBooting] = useState(true)
  const [user, setUser] = useState<UserSummary | null>(null)

  // Interceptor "oturum kurtarılamadı" derse temizle → Login'e düşer.
  useEffect(() => {
    setOnAuthFailure(() => {
      clearAuthTokens()
      setUser(null)
    })
    return () => setOnAuthFailure(null)
  }, [])

  // Cold start: token varsa /me ile doğrula (401'de interceptor refresh dener).
  useEffect(() => {
    ;(async () => {
      try {
        const token = localStorage.getItem(STORAGE_KEYS.TOKEN)
        if (token || getStoredRefreshToken()) {
          if (token) applyAuthTokens(token)
          const res = await api.get('/Auth/me')
          if (res.data?.success && res.data.user) {
            setUser(res.data.user)
            localStorage.setItem(STORAGE_KEYS.USER, JSON.stringify(res.data.user))
          } else {
            clearAuthTokens()
          }
        }
      } catch {
        clearAuthTokens()
      } finally {
        setBooting(false)
      }
    })()
  }, [])

  const login = useCallback(async (username: string, password: string) => {
    try {
      const res = await api.post('/Auth/login', { username, password })
      const d = res.data
      if (d?.success && d.token) {
        applyAuthTokens(d.token, d.refreshToken)
        localStorage.setItem(STORAGE_KEYS.USER, JSON.stringify(d.user))
        setUser(d.user)
        return { ok: true }
      }
      return { ok: false, message: d?.message ?? 'Giriş başarısız.' }
    } catch (e) {
      return { ok: false, message: apiErrorMessage(e, 'Kullanıcı adı veya parola hatalı.') }
    }
  }, [])

  const logout = useCallback(async () => {
    try {
      const refresh = getStoredRefreshToken()
      if (refresh) await api.post('/Auth/logout', { refreshToken: refresh })
    } catch { /* yerel temizlik yeterli */ }
    clearAuthTokens()
    setUser(null)
  }, [])

  const role = user?.role
  const isAdmin = role === 'Admin'
  const canManage = isAdmin || role === 'Manager'
  const canOperate = canManage || role === 'Staff'

  return (
    <AuthContext.Provider value={{ booting, user, login, logout, isAdmin, canManage, canOperate }}>
      {children}
    </AuthContext.Provider>
  )
}

// eslint-disable-next-line react-refresh/only-export-components
export function useAuth() {
  return useContext(AuthContext)
}
