<div align="center">

# 📦 NutriStock

### Endüstriyel Depo & Stok Yönetim Platformu

Büyük işletmeler için tasarlanmış, **sahada mobil — masabaşında web** çalışan; parti/lot izlenebilirliği, çoklu depo, e‑İrsaliye ve dış sistem entegrasyonu sunan uçtan uca depo yönetim sistemi.

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![React](https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=black)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1?logo=postgresql&logoColor=white)
![Tailwind](https://img.shields.io/badge/Tailwind-4-06B6D4?logo=tailwindcss&logoColor=white)
![License](https://img.shields.io/badge/Lisans-MIT-green)

</div>

> **📱 Mobil uygulama** ayrı repoda: **[NutriStockMobile](https://github.com/Burakkursun/NutriStockMobile)**
> Web paneliyle **tam özellik paritesi** vardır — her özellik iki istemcide de bulunur.

---

## 🎯 NutriStock Nedir?

NutriStock, envanteri **gerçek zamanlı** yöneten, FIFO/FEFO parti maliyetlemesi ve son‑kullanma takibi yapan, satın almadan sayıma, belgeden cari hesaba kadar tüm depo iş akışını tek platformda toplayan bir yönetim sistemidir. **.NET 8 Clean Architecture** üzerine kurulu güçlü bir API, **React** tabanlı yönetim paneli ve **React Native** saha uygulamasıyla üç katmanlı çalışır.

---

## ✨ Öne Çıkan Özellikler

| Alan | Yetenekler |
|------|-----------|
| **Envanter** | Tam CRUD (ekle/düzenle/sil/hızlı ±), arama & filtre, düşük stok uyarıları, Excel dışa aktarım |
| **Barkod** | **GS1‑128** tek okutmada GTIN + parti(lot) + SKT + miktar ayrıştırma; EAN‑13 desteği |
| **Parti / Lot** | FIFO/FEFO maliyetleme, lot bazlı izlenebilirlik, **Parti/SKT (FEFO) raporu** — geri çağırma & son‑kullanma yönetimi |
| **Çoklu Depo** | Depo/raf yönetimi, **depo arası transfer** (parti kimliği korunarak), depo bazlı görünüm |
| **Satın Alma & Sayım** | Sipariş → mal kabul akışı, sayım oturumları (fark analizi) |
| **Belgeler** | İrsaliye/iade/düzeltme, **e‑İrsaliye (UBL‑TR 1.2)** XML üretimi + yazdırma |
| **Cari & Finans** | Tedarikçi/müşteri cari hesapları, ekstre, **tahsilat/tediye**, alacak‑borç‑nakit akışı **finans paneli** |
| **Raporlar** | ABC analizi, stok devir hızı, envanter değerleme, 3 sekmeli Excel |
| **Yönetim** | 4 rollü **RBAC**, kullanıcı yönetimi, **denetim izi** (kim/ne/ne zaman), otomatik günlük yedekleme |
| **Entegrasyon** | **Open API** (X‑Api‑Key) + **Webhook** (HMAC‑SHA256 imzalı olay bildirimi) |

---

## 🏗️ Mimari

**Clean Architecture + CQRS (MediatR)** — bağımlılıklar tek yönde, iş kuralları çerçeveden bağımsız.

```mermaid
flowchart LR
    subgraph Clients [İstemciler]
      W[Web Paneli<br/>React 19 + Vite]
      M[Mobil<br/>React Native]
      X[Dış Sistem<br/>X-Api-Key]
    end
    W --> API
    M --> API
    X --> API[WebAPI<br/>Controllers · Rate-limit · Auth]
    API --> APP[Application<br/>CQRS · MediatR · Validation]
    APP --> DOM[Domain<br/>Entities · Enums]
    APP --> INF[Infrastructure<br/>EF Core · Webhook · Backup]
    INF --> DB[(PostgreSQL)]
    API -. HMAC olay .-> X
```

| Katman | Sorumluluk |
|--------|-----------|
| **Domain** | Varlıklar, enum'lar — saf iş modeli |
| **Application** | CQRS komut/sorgu, doğrulama, arayüzler, denetim pipeline'ı |
| **Infrastructure** | EF Core (PostgreSQL), webhook dağıtıcı, yedekleme |
| **WebAPI** | Controller'lar, JWT + API‑key auth, rate‑limit, Swagger |

---

## 🛠️ Teknoloji Yığını

**Backend:** .NET 8 · ASP.NET Core · EF Core · MediatR · FluentValidation · AutoMapper · ClosedXML · BCrypt · JWT
**Web:** React 19 · TypeScript · Vite · Tailwind CSS v4 · React Router · Axios
**Veritabanı:** PostgreSQL

---

## 🚀 Kurulum

### Gereksinimler
- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- [PostgreSQL 14+](https://www.postgresql.org/download/)
- [Node.js 18+](https://nodejs.org/) (web paneli için)

### 1) Backend

```bash
cd NutriStock.WebAPI

# Sırları yerelde tanımla (gitignore'da — asla commit'lenmez):
cp appsettings.Local.json.example appsettings.Local.json
#  → DefaultConnection'a PostgreSQL parolanı, Jwt:Key'e 32+ karakter rastgele anahtar yaz
#     (anahtar üret: openssl rand -base64 48)

dotnet run
# API     → http://localhost:5175
# Swagger → http://localhost:5175/swagger
# Migration'lar açılışta otomatik uygulanır; ilk açılışta admin/admin123 tohumlanır.
```

### 2) Web Paneli

```bash
cd nutristock-web
npm install
npm run dev
# Panel → http://localhost:5173  (/api istekleri otomatik 5175'e proxy'lenir)
```

### İlk Giriş
```
Kullanıcı: admin
Parola:    admin123   ← ilk girişte değiştirmen istenir
```

---

## 📂 Proje Yapısı

```
NutriStock/
├── NutriStock.Domain/           # Varlıklar, enum'lar
├── NutriStock.Application/       # CQRS (komut/sorgu), DTO, arayüzler
├── NutriStock.Infrastructure/    # EF Core, migration'lar, servisler
├── NutriStock.WebAPI/            # Controller'lar, auth, Program.cs
├── nutristock-web/               # React yönetim paneli
└── tools/                        # Yedekleme script'leri
```

---

## 🔌 Open API & Webhook

Dış sistemler (ERP, pazaryeri) `X-Api-Key` başlığıyla salt‑okunur/yazma erişir:

```bash
# Yönetim panelinden anahtar üret (Entegrasyon sayfası), sonra:
curl -H "X-Api-Key: nsk_xxx.yyy" "http://localhost:5175/api/public/inventory?search=elma"
```

Stok olaylarında (`stock.added`, `stock.adjusted`, `product.updated/deleted`) abone URL'lere **HMAC‑SHA256 imzalı** POST gönderilir — alıcı `X-NutriStock-Signature` başlığıyla sahteciliği eler.

---

## 🔐 Roller & Güvenlik

| Rol | Yetki |
|-----|-------|
| **Admin** | Tam yönetim + entegrasyon + kullanıcı/denetim |
| **Manager** | Operasyon + finans + yönetim |
| **Staff** | Günlük depo operasyonları |
| **Viewer** | Salt görüntüleme |

**Güvenlik:** JWT (60 dk) + rotasyonlu refresh (30 gün) · hesap kilitleme (5 hata → 15 dk) · parola politikası (min 8, harf+rakam) · default‑deny yetki · rate‑limit · BCrypt · API anahtarı SHA‑256 · webhook HMAC · tüm mutasyonlar denetim izinde.

---

## 🗺️ Yol Haritası

- [x] **Faz 0–4G:** Güvenlik, RBAC, çoklu depo + transfer, GS1‑128 lot, e‑İrsaliye, raporlar, Open API + Webhook, finans/muhasebe
- [ ] **e‑Fatura** (UBL Invoice) — yapı hazır; canlı gönderim için GİB özel entegratör hesabı gerekir
- [ ] **Pazaryeri konektörleri** (Trendyol/Shopify) — Open API zemini hazır
- [ ] **Talep tahmini** (ML) — devir & ABC verisi mevcut

---

<div align="center">

**Geliştirici:** Burak Kurşun · **Lisans:** MIT

<sub>Sahada okut, taşı, say — masabaşında yönet.</sub>

</div>
