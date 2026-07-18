# ----------------------------------------------------------------
# NutriStock - Otomatik PostgreSQL Yedegi (Faz 1 / SRS #4)
#
# Ne yapar:
#   1. pg_dump ile NutriStock_Industrial'i custom-format (.dump) alir
#      (custom format = sikistirilmis + pg_restore ile secmeli geri yukleme).
#   2. Yedekleri tools\backups\ altina zaman damgali yazar.
#   3. 30 gunden eski yedekleri temizler (saklama politikasi).
#   4. Sonucu backup-log.txt'ye ekler.
#
# Kurulum: install-backup-task.ps1 (her gece 02:00 zamanlanmis gorev).
# Geri yukleme: RESTORE-README.md
# (Not: PS 5.1 BOM'suz UTF-8'i ANSI okur - bu dosya bilerek saf ASCII.)
# ----------------------------------------------------------------

$ErrorActionPreference = "Stop"

# -- Ayarlar --
$DbName        = "NutriStock_Industrial"
$DbUser        = "postgres"
$RetentionDays = 30

# Parola appsettings.Local.json'dan okunur - bu script parola ICERMEZ.
# Dosyada // yorumlari oldugu icin ConvertFrom-Json degil regex kullaniyoruz.
$localSettings = Join-Path $PSScriptRoot "..\NutriStock.WebAPI\appsettings.Local.json"
if (Test-Path $localSettings) {
    $raw = Get-Content $localSettings -Raw
    if ($raw -match 'Password=([^;"]+)') { $env:PGPASSWORD = $Matches[1] }
}

# -- pg_dump'i bul (en yeni PostgreSQL surumu) --
$pgRoot = "C:\Program Files\PostgreSQL"
$pgDump = Get-ChildItem $pgRoot -Directory |
    Sort-Object { [int]$_.Name } -Descending |
    ForEach-Object { Join-Path $_.FullName "bin\pg_dump.exe" } |
    Where-Object { Test-Path $_ } |
    Select-Object -First 1
if (-not $pgDump) { throw "pg_dump.exe bulunamadi ($pgRoot altinda)." }

# -- Yedek dizini --
$backupDir = Join-Path $PSScriptRoot "backups"
if (-not (Test-Path $backupDir)) { New-Item -ItemType Directory -Path $backupDir | Out-Null }

$stamp   = Get-Date -Format "yyyyMMdd-HHmmss"
$outFile = Join-Path $backupDir "nutristock-$stamp.dump"
$logFile = Join-Path $backupDir "backup-log.txt"

# -- Yedek al --
& $pgDump -U $DbUser -h localhost -Fc -f $outFile $DbName
if ($LASTEXITCODE -ne 0) {
    Add-Content $logFile "$(Get-Date -Format o) HATA pg_dump exit=$LASTEXITCODE"
    throw "pg_dump basarisiz (exit $LASTEXITCODE)."
}

$sizeKb = [math]::Round((Get-Item $outFile).Length / 1KB)
Add-Content $logFile "$(Get-Date -Format o) OK $outFile ($sizeKb KB)"

# -- Saklama: eski yedekleri sil --
Get-ChildItem $backupDir -Filter "nutristock-*.dump" |
    Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-$RetentionDays) } |
    ForEach-Object {
        Add-Content $logFile "$(Get-Date -Format o) SILINDI (saklama) $($_.Name)"
        Remove-Item $_.FullName -Force
    }

Write-Host "Yedek tamam: $outFile ($sizeKb KB)"
