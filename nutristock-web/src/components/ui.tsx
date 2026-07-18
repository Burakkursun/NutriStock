import type { ReactNode } from 'react'

// ─────────────────────────────────────────────────────────────────
// Paylaşılan küçük UI parçaları — sayfa başlığı, rozet, kart, boş durum.
// ─────────────────────────────────────────────────────────────────

export function PageHeader({
  title,
  subtitle,
  actions,
}: {
  title: string
  subtitle?: string
  actions?: ReactNode
}) {
  return (
    <header className="mb-6 flex items-start justify-between flex-wrap gap-3">
      <div>
        <h1 className="text-2xl font-bold text-ink-900">{title}</h1>
        {subtitle && <p className="text-ink-500 text-sm mt-1">{subtitle}</p>}
      </div>
      {actions && <div className="flex gap-2">{actions}</div>}
    </header>
  )
}

type Tone = 'brand' | 'ink' | 'ok' | 'warn' | 'crit'

const TONE_CLS: Record<Tone, string> = {
  brand: 'bg-brand-100 text-brand-700',
  ink: 'bg-ink-100 text-ink-700',
  ok: 'bg-ok-soft text-ok',
  warn: 'bg-warn-soft text-warn',
  crit: 'bg-crit-soft text-crit',
}

export function Badge({ children, tone = 'ink' }: { children: ReactNode; tone?: Tone }) {
  return (
    <span className={'inline-block rounded-full px-2.5 py-0.5 text-xs font-semibold ' + TONE_CLS[tone]}>
      {children}
    </span>
  )
}

export function Card({ children, className = '' }: { children: ReactNode; className?: string }) {
  return (
    <div className={'bg-white rounded-xl border border-ink-100 ' + className}>{children}</div>
  )
}

export function EmptyRow({ colSpan, text = 'Kayıt bulunamadı.' }: { colSpan: number; text?: string }) {
  return (
    <tr>
      <td colSpan={colSpan} className="px-4 py-10 text-center text-ink-400 text-sm">
        {text}
      </td>
    </tr>
  )
}

export function ErrorBanner({ message }: { message: string }) {
  if (!message) return null
  return <div className="rounded-lg bg-crit-soft text-crit text-sm px-4 py-3 mb-4">{message}</div>
}

// Metin arama kutusu — tekrar eden stil için sarmalayıcı.
export function SearchInput({
  value,
  onChange,
  placeholder,
  className = '',
}: {
  value: string
  onChange: (v: string) => void
  placeholder?: string
  className?: string
}) {
  return (
    <input
      value={value}
      onChange={(e) => onChange(e.target.value)}
      placeholder={placeholder}
      className={
        'rounded-lg border border-ink-200 bg-white px-3.5 py-2 text-sm outline-none ' +
        'focus:border-brand-500 focus:ring-2 focus:ring-brand-100 ' +
        className
      }
    />
  )
}
