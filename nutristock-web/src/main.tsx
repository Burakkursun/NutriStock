import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter, Routes, Route, Navigate } from 'react-router-dom'
import './index.css'
import { AuthProvider, useAuth } from './lib/auth'
import LoginPage from './pages/LoginPage'
import AppShell from './layouts/AppShell'
import DashboardPage from './pages/DashboardPage'
import InventoryPage from './pages/InventoryPage'
import StokGirisiPage from './pages/StokGirisiPage'
import TransferPage from './pages/TransferPage'
import DocumentsPage from './pages/DocumentsPage'
import NewDocumentPage from './pages/NewDocumentPage'
import DocumentPrintPage from './pages/DocumentPrintPage'
import PurchaseOrdersPage from './pages/PurchaseOrdersPage'
import NewPurchaseOrderPage from './pages/NewPurchaseOrderPage'
import PurchaseOrderDetailPage from './pages/PurchaseOrderDetailPage'
import StocktakePage from './pages/StocktakePage'
import StocktakeDetailPage from './pages/StocktakeDetailPage'
import AnalyticsPage from './pages/AnalyticsPage'
import PartiesPage from './pages/PartiesPage'
import ReportsPage from './pages/ReportsPage'
import WarehousesPage from './pages/WarehousesPage'
import CategoriesPage from './pages/CategoriesPage'
import UsersPage from './pages/UsersPage'
import AuditPage from './pages/AuditPage'
import SystemPage from './pages/SystemPage'
import EntegrasyonPage from './pages/EntegrasyonPage'
import SirketProfiliPage from './pages/SirketProfiliPage'
import SktRaporuPage from './pages/SktRaporuPage'
import FinansPage from './pages/FinansPage'

// ─────────────────────────────────────────────────────────────────
// NutriStock Web Paneli (Faz 2) — giriş noktası.
// Gate mantığı mobil App.js ile aynı: booting → splash, !user → login,
// user → kabuk + sayfalar. Kullanıcılar/Denetim sayfaları Sprint 2B'de.
// ─────────────────────────────────────────────────────────────────

function Splash() {
  return (
    <div className="min-h-full grid place-items-center">
      <div className="flex flex-col items-center gap-3">
        <div className="w-12 h-12 rounded-xl bg-brand-600 grid place-items-center font-extrabold text-white text-lg">
          NS
        </div>
        <div className="text-ink-400 text-sm">Yükleniyor…</div>
      </div>
    </div>
  )
}

function Gate() {
  const { booting, user, isAdmin } = useAuth()

  if (booting) return <Splash />
  if (!user) return <LoginPage />

  return (
    <Routes>
      <Route element={<AppShell />}>
        <Route index element={<DashboardPage />} />
        <Route path="envanter" element={<InventoryPage />} />
        <Route path="stok-girisi" element={<StokGirisiPage />} />
        <Route path="transfer" element={<TransferPage />} />
        <Route path="belgeler" element={<DocumentsPage />} />
        <Route path="belgeler/yeni" element={<NewDocumentPage />} />
        <Route path="belgeler/:id/yazdir" element={<DocumentPrintPage />} />
        <Route path="siparisler" element={<PurchaseOrdersPage />} />
        <Route path="siparisler/yeni" element={<NewPurchaseOrderPage />} />
        <Route path="siparisler/:id" element={<PurchaseOrderDetailPage />} />
        <Route path="sayim" element={<StocktakePage />} />
        <Route path="sayim/:id" element={<StocktakeDetailPage />} />
        <Route path="cari" element={<PartiesPage />} />
        <Route path="finans" element={<FinansPage />} />
        <Route path="raporlar" element={<ReportsPage />} />
        <Route path="analiz" element={<AnalyticsPage />} />
        <Route path="skt-raporu" element={<SktRaporuPage />} />
        <Route path="depolar" element={<WarehousesPage />} />
        <Route path="kategoriler" element={<CategoriesPage />} />
        {isAdmin && <Route path="kullanicilar" element={<UsersPage meId={user.id} />} />}
        {isAdmin && <Route path="denetim" element={<AuditPage />} />}
        {isAdmin && <Route path="sistem" element={<SystemPage />} />}
        {isAdmin && <Route path="entegrasyon" element={<EntegrasyonPage />} />}
        {isAdmin && <Route path="sirket" element={<SirketProfiliPage />} />}
        <Route path="*" element={<Navigate to="/" replace />} />
      </Route>
    </Routes>
  )
}

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <BrowserRouter>
      <AuthProvider>
        <Gate />
      </AuthProvider>
    </BrowserRouter>
  </StrictMode>,
)
