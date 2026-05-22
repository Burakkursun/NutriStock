# NutriStock 🛒📱

NutriStock, ev ve depo envanterini akıllıca yönetmek, besin değerlerini (makro/kalori) takip etmek ve maliyet analizleri yapmak için geliştirilmiş profesyonel bir **Akıllı Stok Yönetim Sistemidir**. 

Arka uçta (Backend) **.NET 8 Clean Architecture ve CQRS** prensipleriyle, mobil tarafta ise **React Native (Expo)** kullanılarak modern ve ölçeklenebilir bir yapıda inşa edilmiştir.

## 🚀 Temel Özellikler
* **Güvenli Kimlik Doğrulama:** JWT tabanlı güvenli giriş ve Rol bazlı erişim kontrolü (Admin & Staff).
* **Akıllı Tavsiye Motoru:** SKT'si yaklaşan, tükenmek üzere olan veya hareketsiz duran ürünler için kural tabanlı algoritmik tavsiyeler.
* **Finansal Z-Raporları:** Satın alma maliyetleri ve FIFO bazlı tüketim hesaplamaları ile aylık kar/zarar ve maliyet raporlaması.
* **Space-Age Dashboard:** Anlık envanter değeri, toplam ürün sayısı ve kritik stok uyarılarının tek ekranda takibi.
* **Hızlı Aksiyonlar (Swipe):** Mutfak veya depodayken pratik kullanım için kaydırarak hızlı stok (+1 / -1) düşümü.
* **Ölçeklenebilir Envanter:** Server-side arama, filtreleme ve sayfalama (Pagination) sayesinde binlerce üründe bile sıfır donma.

---

## 🛠️ Kurulum ve Çalıştırma (Getting Started)

Projeyi kendi bilgisayarınızda ayağa kaldırmak için aşağıdaki adımları sırasıyla uygulayın.

### Ön Koşullar (Prerequisites)
Sistemi çalıştırmak için bilgisayarınızda aşağıdakilerin kurulu olması gerekmektedir:
* [.NET 8 SDK](https://dotnet.microsoft.com/download)
* [Node.js ve npm](https://nodejs.org/)
* [PostgreSQL](https://www.postgresql.org/download/) (v15 veya üzeri)
* [Expo Go](https://expo.dev/client) (Mobil cihazınızda testi görüntülemek için)

### Adım 1: Projeyi Klonlayın
```bash
git clone [https://github.com/](https://github.com/)<kullanici-adiniz>/NutriStock.git
cd NutriStock

Adım 2: Veritabanı ve Backend Kurulumu
Backend projesi otomatik Migration (Code-First) yapısına sahiptir. Başlatıldığında tabloları ve varsayılan yönetici hesabını kendi oluşturur.

Terminali açın ve backend klasörüne gidin:

Bash
cd NutriStock.WebAPI
(Opsiyonel) appsettings.json dosyasındaki ConnectionStrings bölümünden PostgreSQL şifrenizi kendi yerel veritabanınıza göre güncelleyin.

Projeyi derleyin ve çalıştırın:

Bash
dotnet build
dotnet run
Backend http://localhost:5175 portunda dinlemeye başlayacak ve eksik tablolar varsa otomatik olarak PostgreSQL üzerinde kuracaktır.

Adım 3: Mobil Uygulamayı (Frontend) Çalıştırma
Yeni bir terminal sekmesi açın ve mobil uygulamanın bulunduğu klasöre gidin:

Gerekli bağımlılıkları yükleyin:

Bash
cd NutriStockMobile
npm install
Uygulama ayarlarında IP yapılandırmasını yapın:

Bilgisayarınızın yerel IPv4 adresini (örn: 192.168.1.X) öğrenin.

app.json dosyası içindeki expo.extra.apiUrl kısmına bu IP adresini yazın.

Expo sunucusunu başlatın:

Bash
npx expo start
Ekranda çıkan QR kodu, telefonunuzdaki Expo Go uygulaması ile okutarak projeyi test etmeye başlayabilirsiniz.

🔑 Varsayılan Giriş Bilgileri
Sistem ilk kez ayağa kalktığında otomatik olarak bir Admin hesabı oluşturur:

Kullanıcı Adı: admin

Parola: admin123
(Lütfen ilk girişten sonra parolayı değiştirin.)
```bash
git clone [https://github.com/](https://github.com/)<kullanici-adiniz>/NutriStock.git
cd NutriStock
