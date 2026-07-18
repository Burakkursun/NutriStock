# NutriStock - gunluk yedek gorevini Windows Gorev Zamanlayici'ya kaydeder.
# Bir kez calistirilir; her gece 02:00'de backup-nutristock.ps1 kosar.
# Kaldirmak icin: schtasks /Delete /TN "NutriStock Daily Backup" /F
# (Not: PS 5.1 BOM'suz UTF-8'i ANSI okur - bu dosya bilerek saf ASCII.)

$script = Join-Path $PSScriptRoot "backup-nutristock.ps1"
schtasks /Create /F /TN "NutriStock Daily Backup" /SC DAILY /ST 02:00 `
  /TR "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$script`""
Write-Host "Kuruldu: her gece 02:00 - NutriStock Daily Backup"
