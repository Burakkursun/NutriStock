# NutriStock — Felaket Kurtarma / Geri Yükleme Rehberi

Yedekler: `tools\backups\nutristock-YYYYMMDD-HHMMSS.dump` (pg_dump custom format, sıkıştırılmış).
Zamanlama: her gece 02:00 (Görev Zamanlayıcı: "NutriStock Daily Backup"). Saklama: 30 gün.

## Tam geri yükleme (sunucu çökmesi / veri kaybı)

PowerShell'i **yönetici** olarak aç:

```powershell
# 1) PostgreSQL bin dizinini bul (sürüm numaranı kontrol et)
cd "C:\Program Files\PostgreSQL\17\bin"

# 2) Bozuk veritabanını düşür ve boş olarak yeniden yarat
.\psql -U postgres -c "DROP DATABASE IF EXISTS \"NutriStock_Industrial\";"
.\psql -U postgres -c "CREATE DATABASE \"NutriStock_Industrial\";"

# 3) En son yedeği geri yükle
.\pg_restore -U postgres -d NutriStock_Industrial --no-owner `
  "C:\Users\BURAK\.gemini\antigravity\scratch\NutriStock\tools\backups\nutristock-EN_SON.dump"

# 4) Backend'i başlat — Migrate() şema farkı olmadığını doğrular
cd C:\Users\BURAK\.gemini\antigravity\scratch\NutriStock\NutriStock.WebAPI
dotnet run
```

## Tek tablo geri yükleme (yanlış toplu silme vb.)

```powershell
# Örnek: yalnız Products + StockBatches tablolarını geri getir
.\pg_restore -U postgres -d NutriStock_Industrial --no-owner `
  -t "Products" -t "StockBatches" <yedek.dump>
```

## Yedeğin sağlamlığını test etme (tatbikat — Faz 5'te zorunlu olacak)

```powershell
.\psql -U postgres -c "CREATE DATABASE nutristock_restore_test;"
.\pg_restore -U postgres -d nutristock_restore_test --no-owner <yedek.dump>
.\psql -U postgres -d nutristock_restore_test -c "SELECT COUNT(*) FROM \"Products\";"
.\psql -U postgres -c "DROP DATABASE nutristock_restore_test;"
```

## Notlar

- Yedek dosyaları makine dışına da kopyalanmalı (off-site): USB, Google Drive,
  ya da prod'da S3/objeler. Aynı diskteki yedek, disk arızasında yedek değildir.
- Elle yedek almak için: `powershell -File tools\backup-nutristock.ps1`
- Zamanlanmış görevi kaldırmak için: `schtasks /Delete /TN "NutriStock Daily Backup" /F`
