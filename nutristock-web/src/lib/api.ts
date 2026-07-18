import axios, { AxiosError, type AxiosInstance, type InternalAxiosRequestConfig } from 'axios'

// ─────────────────────────────────────────────────────────────────
// NutriStock Web — API istemcisi (Faz 2).
//
// Mobil client.js ile aynı sözleşme: kısa ömürlü access token + rotasyonlu
// refresh token. 401 gelince tek-uçuş refresh yapılır ve istek tekrarlanır;
// refresh de düşerse onAuthFailure ile oturum kapatılır (AuthContext kaydeder).
// Dev'de istekler Vite proxy'siyle /api → localhost:5175'e gider.
// ─────────────────────────────────────────────────────────────────

const BASE = '/api'

export const STORAGE_KEYS = {
  TOKEN: 'nutristock.token',
  REFRESH: 'nutristock.refresh',
  USER: 'nutristock.user',
} as const

export interface UserSummary {
  id: string
  username: string
  fullName: string
  role: 'Admin' | 'Manager' | 'Staff' | 'Viewer'
  mustChangePassword: boolean
}

export interface AuthPayload {
  token: string
  refreshToken: string
  user: UserSummary
}

export const api: AxiosInstance = axios.create({
  baseURL: BASE,
  timeout: 30000,
  headers: { 'Content-Type': 'application/json' },
})

let onAuthFailure: (() => void) | null = null
export function setOnAuthFailure(cb: (() => void) | null) {
  onAuthFailure = cb
}

export function applyAuthTokens(token: string, refreshToken?: string) {
  api.defaults.headers.common['Authorization'] = 'Bearer ' + token
  localStorage.setItem(STORAGE_KEYS.TOKEN, token)
  if (refreshToken) localStorage.setItem(STORAGE_KEYS.REFRESH, refreshToken)
}

export function clearAuthTokens() {
  delete api.defaults.headers.common['Authorization']
  localStorage.removeItem(STORAGE_KEYS.TOKEN)
  localStorage.removeItem(STORAGE_KEYS.REFRESH)
  localStorage.removeItem(STORAGE_KEYS.USER)
}

export function getStoredRefreshToken(): string | null {
  return localStorage.getItem(STORAGE_KEYS.REFRESH)
}

// Tek uçuş: eşzamanlı 401'lerde refresh bir kez çağrılır (rotasyon!).
let refreshInFlight: Promise<AuthPayload | null> | null = null

function refreshTokenPair(): Promise<AuthPayload | null> {
  const refresh = getStoredRefreshToken()
  if (!refresh) return Promise.resolve(null)
  if (refreshInFlight) return refreshInFlight

  refreshInFlight = axios
    .post(BASE + '/Auth/refresh', { refreshToken: refresh }, { timeout: 30000 })
    .then((res) => {
      const d = res.data
      if (d?.success && d.token) {
        applyAuthTokens(d.token, d.refreshToken)
        return d as AuthPayload
      }
      return null
    })
    .catch(() => null)
    .finally(() => { refreshInFlight = null })

  return refreshInFlight
}

interface RetriableConfig extends InternalAxiosRequestConfig {
  _authRetried?: boolean
}

api.interceptors.response.use(
  (r) => r,
  async (error: AxiosError) => {
    const cfg = error.config as RetriableConfig | undefined
    const status = error.response?.status
    const url = (cfg?.url ?? '')

    if (status !== 401 || !cfg || cfg._authRetried || url.includes('/Auth/')) {
      return Promise.reject(error)
    }

    const data = await refreshTokenPair()
    if (!data) {
      onAuthFailure?.()
      return Promise.reject(error)
    }

    cfg._authRetried = true
    cfg.headers.set('Authorization', 'Bearer ' + data.token)
    return api.request(cfg)
  },
)

// Sunucu cevabındaki { message } alanını insan-okur hataya çevir.
export function apiErrorMessage(e: unknown, fallback = 'Sunucu hatası.'): string {
  if (axios.isAxiosError(e)) {
    const msg = (e.response?.data as { message?: string } | undefined)?.message
    if (msg) return msg
    if (e.code === 'ERR_NETWORK') return 'Sunucuya ulaşılamıyor. Backend çalışıyor mu?'
  }
  return fallback
}
