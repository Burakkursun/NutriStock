// Ortak biçimlendirme yardımcıları — tüm sayfalar buradan tüketir.

export function money(v: number, currency = 'TRY'): string {
  try {
    return new Intl.NumberFormat('tr-TR', {
      style: 'currency',
      currency,
      maximumFractionDigits: 2,
    }).format(v)
  } catch {
    return v.toLocaleString('tr-TR') + ' ' + currency
  }
}

export function num(v: number): string {
  return v.toLocaleString('tr-TR')
}

export function fmtDate(iso: string | null | undefined): string {
  if (!iso) return '—'
  try {
    return new Date(iso).toLocaleDateString('tr-TR')
  } catch {
    return '—'
  }
}

export function fmtDateTime(iso: string | null | undefined): string {
  if (!iso) return '—'
  try {
    const d = new Date(iso)
    return (
      d.toLocaleDateString('tr-TR') +
      ' ' +
      d.toLocaleTimeString('tr-TR', { hour: '2-digit', minute: '2-digit' })
    )
  } catch {
    return '—'
  }
}

// "Az önce / 5 dk önce / 3 saat önce / tarih" — göreli zaman.
export function fmtRelative(iso: string | null | undefined): string {
  if (!iso) return '—'
  try {
    const d = new Date(iso)
    const mins = Math.floor((Date.now() - d.getTime()) / 60000)
    if (mins < 1) return 'Az önce'
    if (mins < 60) return mins + ' dk önce'
    const hours = Math.floor(mins / 60)
    if (hours < 24) return hours + ' saat önce'
    const days = Math.floor(hours / 24)
    if (days < 30) return days + ' gün önce'
    return fmtDate(iso)
  } catch {
    return '—'
  }
}
