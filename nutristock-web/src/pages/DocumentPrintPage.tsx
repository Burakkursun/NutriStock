import { useEffect, useState } from 'react'
import { useParams } from 'react-router-dom'
import { api } from '../lib/api'
import { money, num, fmtDate } from '../lib/format'

// ─────────────────────────────────────────────────────────────────
// Belge Yazdırma Görünümü (Faz 4B) — temiz irsaliye/fatura düzeni.
// Kullanıcı tarayıcıdan Ctrl+P ile PDF'e basar. Ekranda "Yazdır" butonu,
// baskıda gizlenir (@media print).
// ─────────────────────────────────────────────────────────────────

interface Line { id: string; productName: string | null; barcode: string | null; quantity: number; unitPrice: number; lineTotal: number }
interface Company { name: string; taxNo: string | null; address: string | null; phone: string | null; email: string | null }
interface Doc {
  id: string; documentType: string; documentNo: string; partyName: string | null
  documentDate: string; totalQuantity: number; totalAmount: number; notes: string | null; lines: Line[]
}

const TYPE_LABELS: Record<string, string> = {
  PurchaseIn: 'İRSALİYE (GİRİŞ)', Sale: 'İRSALİYE / SATIŞ', Return: 'İADE İRSALİYESİ', Adjustment: 'SAYIM DÜZELTME',
}

export default function DocumentPrintPage() {
  const { id } = useParams<{ id: string }>()
  const [doc, setDoc] = useState<Doc | null>(null)
  const [company, setCompany] = useState<Company | null>(null)

  useEffect(() => {
    api.get('/Documents/' + id).then((r) => { if (r.data?.success) setDoc(r.data.document) }).catch(() => {})
    api.get('/Company/profile').then((r) => { if (r.data?.success) setCompany(r.data.profile) }).catch(() => {})
  }, [id])

  if (!doc) return <div className="p-8 text-ink-400">Yükleniyor…</div>

  return (
    <div className="print-root">
      <style>{`
        @media print {
          .no-print { display: none !important; }
          .print-root { padding: 0 !important; }
          body { background: white !important; }
        }
        .print-sheet { max-width: 800px; margin: 0 auto; background: white; }
      `}</style>

      <div className="p-6">
        <button onClick={() => window.print()} className="no-print rounded-lg bg-brand-600 hover:bg-brand-700 text-white text-sm font-semibold px-5 py-2.5 mb-4">
          🖨 Yazdır / PDF Kaydet
        </button>

        <div className="print-sheet border border-ink-200 rounded-lg p-8">
          {/* Başlık */}
          <div className="flex justify-between items-start border-b-2 border-ink-800 pb-4 mb-6">
            <div>
              <div className="text-xl font-bold text-ink-900">{company?.name ?? 'NutriStock'}</div>
              {company?.taxNo && <div className="text-sm text-ink-600">VKN/TCKN: {company.taxNo}</div>}
              {company?.address && <div className="text-sm text-ink-600 max-w-xs">{company.address}</div>}
              {company?.phone && <div className="text-sm text-ink-600">Tel: {company.phone}</div>}
            </div>
            <div className="text-right">
              <div className="text-lg font-bold text-ink-900">{TYPE_LABELS[doc.documentType] ?? doc.documentType}</div>
              <div className="text-sm text-ink-600 mt-1">Belge No: <b>{doc.documentNo || '—'}</b></div>
              <div className="text-sm text-ink-600">Tarih: {fmtDate(doc.documentDate)}</div>
            </div>
          </div>

          {/* Cari */}
          <div className="mb-6">
            <div className="text-xs uppercase tracking-wide text-ink-400 font-semibold mb-1">Cari / Muhatap</div>
            <div className="text-base font-medium text-ink-900">{doc.partyName ?? 'Belirtilmedi'}</div>
          </div>

          {/* Kalemler */}
          <table className="w-full text-sm border-collapse mb-6">
            <thead>
              <tr className="border-y border-ink-300 text-left">
                <th className="py-2 pr-2 font-semibold">#</th>
                <th className="py-2 pr-2 font-semibold">Ürün</th>
                <th className="py-2 pr-2 font-semibold text-right">Miktar</th>
                <th className="py-2 pr-2 font-semibold text-right">Birim Fiyat</th>
                <th className="py-2 font-semibold text-right">Tutar</th>
              </tr>
            </thead>
            <tbody>
              {doc.lines.map((l, i) => (
                <tr key={l.id} className="border-b border-ink-100">
                  <td className="py-2 pr-2 text-ink-400">{i + 1}</td>
                  <td className="py-2 pr-2">
                    <div className="text-ink-900">{l.productName ?? '—'}</div>
                    {l.barcode && <div className="text-xs text-ink-400">{l.barcode}</div>}
                  </td>
                  <td className="py-2 pr-2 text-right tabular">{num(l.quantity)}</td>
                  <td className="py-2 pr-2 text-right tabular">{money(l.unitPrice)}</td>
                  <td className="py-2 text-right tabular font-medium">{money(l.lineTotal)}</td>
                </tr>
              ))}
            </tbody>
            <tfoot>
              <tr className="border-t-2 border-ink-800">
                <td colSpan={4} className="py-3 text-right font-semibold">Genel Toplam</td>
                <td className="py-3 text-right font-bold text-lg tabular">{money(doc.totalAmount)}</td>
              </tr>
            </tfoot>
          </table>

          {doc.notes && (
            <div className="text-sm text-ink-600 mb-6"><b>Not:</b> {doc.notes}</div>
          )}

          {/* İmza alanları */}
          <div className="grid grid-cols-2 gap-8 mt-12 pt-6">
            <div className="text-center">
              <div className="border-t border-ink-400 pt-1 text-sm text-ink-500">Teslim Eden</div>
            </div>
            <div className="text-center">
              <div className="border-t border-ink-400 pt-1 text-sm text-ink-500">Teslim Alan</div>
            </div>
          </div>

          <div className="text-center text-xs text-ink-300 mt-8">
            Bu belge NutriStock ile oluşturulmuştur · UBL-TR e-İrsaliye XML olarak da dışa aktarılabilir.
          </div>
        </div>
      </div>
    </div>
  )
}
