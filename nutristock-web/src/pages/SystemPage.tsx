import { useEffect, useState } from 'react'
import { api, apiErrorMessage } from '../lib/api'
import { fmtDateTime, num } from '../lib/format'
import { PageHeader, Badge, Card, ErrorBanner } from '../components/ui'

// ─────────────────────────────────────────────────────────────────
// Sistem Yönetim Paneli — Admin'in kuşbakışı görünümü (SRS #8).
//   GET /api/System/overview — yedek durumu + veritabanı sayaçları.
// Yedek almayı tetiklemez (zamanlanmış görev + restore prosedürü ayrı).
// ─────────────────────────────────────────────────────────────────

interface Overview {
  backups: {
    configured: boolean
    count: number
    totalSizeBytes: number
    latestAtUtc: string | null
    latestName: string | null
    stale: boolean
  }
  database: {
    products: number; users: number; warehouses: number
    documents: number; parties: number; auditLogs: number; activeUsers: number
  }
  serverTimeUtc: string
}

function humanSize(bytes: number): string {
  if (bytes < 1024) return bytes + ' B'
  if (bytes < 1024 * 1024) return (bytes / 1024).toFixed(0) + ' KB'
  return (bytes / 1024 / 1024).toFixed(1) + ' MB'
}

export default function SystemPage() {
  const [data, setData] = useState<Overview | null>(null)
  const [error, setError] = useState('')
  const [digestBusy, setDigestBusy] = useState(false)
  const [digestMsg, setDigestMsg] = useState('')

  useEffect(() => {
    api.get('/System/overview')
      .then((r) => setData(r.data))
      .catch((e) => setError(apiErrorMessage(e)))
  }, [])

  async function runDigest() {
    setDigestBusy(true); setDigestMsg('')
    try {
      const r = await api.post('/System/run-digest')
      const d = r.data
      setDigestMsg(
        (d?.message ?? 'Tarama tamamlandı.') +
        ' (' + (d?.devicesNotified ?? 0) + ' cihaza gönderildi)'
      )
    } catch (e) { setDigestMsg(apiErrorMessage(e)) }
    finally { setDigestBusy(false) }
  }

  return (
    <div className="p-8 max-w-5xl">
      <PageHeader title="Sistem Yönetimi" subtitle="Yedekleme, bildirimler ve veritabanı" />
      <ErrorBanner message={error} />

      {!data ? (
        <div className="text-ink-400 py-12 text-center">Yükleniyor…</div>
      ) : (
        <>
          {/* ── Zamanlanmış bildirimler (Faz 3C) ── */}
          <Card className="p-6 mb-6">
            <div className="flex items-start justify-between mb-3">
              <div>
                <h2 className="font-semibold text-ink-900">Günlük Bildirim Özeti</h2>
                <p className="text-sm text-ink-500 mt-1">
                  Sistem her gün kritik stok ve yaklaşan SKT taraması yapıp kayıtlı cihazlara push gönderir.
                </p>
              </div>
              <Badge tone="ok">Aktif</Badge>
            </div>
            <div className="flex items-center gap-3 flex-wrap">
              <button
                onClick={runDigest}
                disabled={digestBusy}
                className="rounded-lg bg-brand-600 hover:bg-brand-700 disabled:opacity-60 text-white text-sm font-semibold px-4 py-2"
              >
                {digestBusy ? 'Taranıyor…' : 'Şimdi Çalıştır (Test)'}
              </button>
              {digestMsg && <span className="text-sm text-ink-600">{digestMsg}</span>}
            </div>
          </Card>

          {/* ── Yedekleme durumu ── */}
          <Card className="p-6 mb-6">
            <div className="flex items-start justify-between mb-4">
              <h2 className="font-semibold text-ink-900">Otomatik Yedekleme</h2>
              {!data.backups.configured ? (
                <Badge tone="crit">Kurulmamış</Badge>
              ) : data.backups.stale ? (
                <Badge tone="warn">Güncel değil</Badge>
              ) : (
                <Badge tone="ok">Aktif</Badge>
              )}
            </div>

            {!data.backups.configured ? (
              <p className="text-sm text-ink-500">
                Yedek klasörü bulunamadı. <code className="bg-ink-100 px-1.5 py-0.5 rounded">tools/install-backup-task.ps1</code> ile
                gecelik yedeklemeyi kurun.
              </p>
            ) : (
              <div className="grid grid-cols-2 md:grid-cols-4 gap-4">
                <Metric label="Son Yedek" value={fmtDateTime(data.backups.latestAtUtc)} />
                <Metric label="Yedek Sayısı" value={num(data.backups.count)} />
                <Metric label="Toplam Boyut" value={humanSize(data.backups.totalSizeBytes)} />
                <Metric label="Son Dosya" value={data.backups.latestName ?? '—'} small />
              </div>
            )}
            {data.backups.stale && data.backups.configured && (
              <p className="text-sm text-warn mt-4">
                ⚠ Son yedek 48 saatten eski. Zamanlanmış görevin çalıştığını kontrol edin
                (Görev Zamanlayıcı → "NutriStock Daily Backup").
              </p>
            )}
          </Card>

          {/* ── Veritabanı sayaçları ── */}
          <Card className="p-6">
            <h2 className="font-semibold text-ink-900 mb-4">Veritabanı</h2>
            <div className="grid grid-cols-2 md:grid-cols-4 gap-4">
              <Metric label="Ürün" value={num(data.database.products)} />
              <Metric label="Kullanıcı" value={num(data.database.users) + ' (' + num(data.database.activeUsers) + ' aktif)'} />
              <Metric label="Depo" value={num(data.database.warehouses)} />
              <Metric label="Belge" value={num(data.database.documents)} />
              <Metric label="Cari" value={num(data.database.parties)} />
              <Metric label="Denetim Kaydı" value={num(data.database.auditLogs)} />
            </div>
          </Card>
        </>
      )}
    </div>
  )
}

function Metric({ label, value, small }: { label: string; value: string; small?: boolean }) {
  return (
    <div>
      <div className="text-xs font-semibold uppercase tracking-wide text-ink-400">{label}</div>
      <div className={'font-bold text-ink-900 mt-1 tabular ' + (small ? 'text-xs break-all font-medium' : 'text-lg')}>{value}</div>
    </div>
  )
}
