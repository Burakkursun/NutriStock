# 🚀 NutriStock — Dağıtım (Deployment)

Tüm yığın (PostgreSQL + Backend API + Web Paneli) **Docker Compose** ile tek komutta ayağa kalkar.

## Gereksinimler
- [Docker](https://docs.docker.com/get-docker/) + Docker Compose v2

## Hızlı Başlangıç

```bash
# 1) Sırları ortam değişkeni olarak ver (repoya girmez):
export DB_PASSWORD="güçlü-bir-parola"
export JWT_KEY="$(openssl rand -base64 48)"   # en az 32 karakter

# 2) Ayağa kaldır:
docker compose up -d --build
```

| Servis | Adres |
|--------|-------|
| **Web Paneli** | http://localhost:8080 |
| **API** | http://localhost:5175 (Swagger: `/swagger`) |
| **PostgreSQL** | localhost:5432 |

İlk açılışta migration'lar otomatik uygulanır ve `admin / admin123` tohumlanır (ilk girişte değiştir).

## Yönetim

```bash
docker compose logs -f api        # backend logları
docker compose down               # durdur (veri kalır — pgdata volume)
docker compose down -v            # durdur + veriyi sil
docker compose up -d --build api  # sadece API'yi yeniden build et
```

## Üretim Notları
- **Sırlar:** `DB_PASSWORD` ve `JWT_KEY`'i CI/CD secret'ı veya `.env` (gitignore'da) olarak ver — asla commit'leme.
- **HTTPS:** Önüne bir reverse proxy (Caddy/Traefik/nginx) koyup Let's Encrypt ile TLS sonlandır. `web` servisini domaine, `/api`'yi API'ye yönlendir.
- **Yedek:** `pgdata` volume'ünü düzenli yedekle (`pg_dump`), ya da `tools/backup-nutristock.ps1` mantığını cron'a bağla.
- **Ölçekleme:** API durumsuz (stateless) — arkasına birden çok replika + yük dengeleyici konabilir.

## CI/CD
`.github/workflows/ci.yml` her push'ta backend + web derler ve Docker imajlarını build eder. Yayına otomatik dağıtım için bu workflow'a bir `deploy` job'ı (SSH / registry push) eklenebilir.

## Mimari
```mermaid
flowchart LR
    U[Kullanıcı] -->|8080| WEB[web · nginx + React]
    WEB -->|/api proxy| API[api · .NET 8]
    API --> DB[(db · PostgreSQL)]
    M[Mobil · Expo] -->|5175| API
```
