# ─────────────────────────────────────────────────────────────────
# fix-pgadmin.ps1 — pgAdmin 4 "server could not be contacted" tamiri
#
# Bu script:
#   1. Çalışan pgAdmin/python süreçlerini kapatır
#   2. Bozuk olabilecek config klasörünü zaman damgalı yedekler
#   3. pgAdmin Python betiğini doğrudan çalıştırarak GERÇEK hatayı yakalar
#   4. Çıktıyı bir log dosyasına yazar (komutlar bittikten sonra inceleyebilirsin)
#
# YETKİLİ olarak çalıştır:
#   Sağ tık -> "Run with PowerShell" -> Yes (UAC)
# veya bir admin PowerShell'de:
#   Set-ExecutionPolicy -Scope Process Bypass -Force
#   .\fix-pgadmin.ps1
# ─────────────────────────────────────────────────────────────────

$ErrorActionPreference = 'Continue'
$pgRoot   = 'C:\Program Files\PostgreSQL\17\pgAdmin 4'
$pyExe    = Join-Path $pgRoot 'python\python.exe'
$webApp   = Join-Path $pgRoot 'web\pgAdmin4.py'
$cfgRoot  = Join-Path $env:APPDATA 'pgadmin4'
$logFile  = Join-Path $env:TEMP   ('pgadmin-fix-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.log')

function Log {
    param([string]$msg)
    $stamp = Get-Date -Format 'HH:mm:ss'
    "[$stamp] $msg" | Tee-Object -FilePath $logFile -Append
}

Log "=== pgAdmin tamir scripti başladı ==="
Log "Log dosyası: $logFile"
Log ""

# ───── 1. Hızlı varlık kontrolleri ─────
if (-not (Test-Path $pyExe)) {
    Log "HATA: pgAdmin Python bulunamadı: $pyExe"
    Log "PostgreSQL 17 yüklü değil ya da farklı bir yola kurulmuş. Çıkılıyor."
    Read-Host "Çıkmak için Enter'a bas"
    exit 1
}
if (-not (Test-Path $webApp)) {
    Log "HATA: pgAdmin4.py bulunamadı: $webApp"
    Read-Host "Çıkmak için Enter'a bas"
    exit 1
}
Log "[1/4] Dosya yolları OK"
Log ""

# ───── 2. Çalışan süreçleri öldür ─────
Log "[2/4] Çalışan pgAdmin/python süreçleri kapatılıyor..."
$killed = 0
Get-Process -Name 'pgAdmin4', 'pythonw', 'python' -ErrorAction SilentlyContinue | ForEach-Object {
    # Sadece pgAdmin'in Python'unu öldür, kullanıcının diğer Python'larına dokunma
    if ($_.Path -and $_.Path.StartsWith($pgRoot)) {
        Log "  Kapatılıyor: $($_.ProcessName) PID=$($_.Id) -> $($_.Path)"
        try { Stop-Process -Id $_.Id -Force -ErrorAction Stop; $killed++ } catch { Log "  ! $($_.Exception.Message)" }
    } elseif ($_.ProcessName -eq 'pgAdmin4') {
        Log "  Kapatılıyor (pgAdmin launcher): PID=$($_.Id)"
        try { Stop-Process -Id $_.Id -Force -ErrorAction Stop; $killed++ } catch { Log "  ! $($_.Exception.Message)" }
    }
}
Log "  Toplam $killed süreç sonlandırıldı."
Start-Sleep -Seconds 2
Log ""

# ───── 3. Config klasörünü yedekle ─────
Log "[3/4] Config klasörü yedekleniyor..."
if (Test-Path $cfgRoot) {
    $backupName = $cfgRoot + '_BACKUP_' + (Get-Date -Format 'yyyyMMdd_HHmmss')
    try {
        Rename-Item -Path $cfgRoot -NewName ([System.IO.Path]::GetFileName($backupName)) -ErrorAction Stop
        Log "  Yedeklendi: $backupName"
        Log "  (İçindeki kayıtlı sunucu bağlantıları korunuyor — gerekirse 'pgadmin4.db' dosyasını yeni klasöre kopyalayabilirsin.)"
    } catch {
        Log "  ! Yedekleme başarısız: $($_.Exception.Message)"
        Log "  Klasör belki açık bir process tarafından kilitleniyor. Bilgisayarı yeniden başlatmayı dene."
        Read-Host "Çıkmak için Enter'a bas"
        exit 1
    }
} else {
    Log "  Config klasörü zaten yok — yeni baştan oluşturulacak."
}
Log ""

# ───── 4. pgAdmin'i terminalden çalıştır ve gerçek hatayı yakala ─────
Log "[4/4] pgAdmin doğrudan terminalden başlatılıyor — gerçek hata burada görünecek."
Log "  Komut: `"$pyExe`" -s `"$webApp`""
Log "  (Eğer başarıyla çalışırsa bir port numarası 'Starting on http://127.0.0.1:XXXXX' satırını göreceksin.)"
Log "  (Çalıştırmayı 30 sn sonra durduracağım — sadece teşhis için.)"
Log ""

# Python çıktısını yakala
$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = $pyExe
$psi.Arguments = "-s `"$webApp`""
$psi.UseShellExecute = $false
$psi.RedirectStandardOutput = $true
$psi.RedirectStandardError  = $true
$psi.CreateNoWindow = $true
# pgAdmin'in standalone (desktop) modunda çalışmasını garantile
$psi.EnvironmentVariables['PGADMIN_SERVER_MODE'] = 'OFF'

$proc = New-Object System.Diagnostics.Process
$proc.StartInfo = $psi
$null = $proc.Start()

# Çıktıyı 30 sn topla
$stdout = New-Object System.Text.StringBuilder
$stderr = New-Object System.Text.StringBuilder
$proc.BeginOutputReadLine() | Out-Null
$proc.BeginErrorReadLine()  | Out-Null

Register-ObjectEvent -InputObject $proc -EventName 'OutputDataReceived' -Action {
    if ($EventArgs.Data) { $Event.MessageData.AppendLine($EventArgs.Data) | Out-Null }
} -MessageData $stdout | Out-Null
Register-ObjectEvent -InputObject $proc -EventName 'ErrorDataReceived' -Action {
    if ($EventArgs.Data) { $Event.MessageData.AppendLine($EventArgs.Data) | Out-Null }
} -MessageData $stderr | Out-Null

$timeout = 30
$elapsed = 0
while (-not $proc.HasExited -and $elapsed -lt $timeout) {
    Start-Sleep -Seconds 1
    $elapsed++
}

if (-not $proc.HasExited) {
    Log "  pgAdmin Python süreci 30 sn boyunca çalıştı — büyük ihtimalle başarılı başladı!"
    Log "  Süreci sonlandırıyorum (diagnose için açtık, kalıcı çalışsın diye değil)."
    try { $proc.Kill() } catch {}
} else {
    Log "  Süreç $elapsed saniye sonra çıktı. ExitCode = $($proc.ExitCode)"
}

Start-Sleep -Seconds 1
Get-EventSubscriber | Unregister-Event -Force -ErrorAction SilentlyContinue

Log ""
Log "─── STDOUT ───"
$stdout.ToString().Split([Environment]::NewLine) | ForEach-Object { if ($_) { Log "  $_" } }
Log ""
Log "─── STDERR ───"
$stderr.ToString().Split([Environment]::NewLine) | ForEach-Object { if ($_) { Log "  $_" } }

Log ""
Log "=== Bitti ==="
Log ""
Log "Sonraki adım:"
Log "  • Yukarıdaki STDERR'de bir Python traceback varsa onu bana gönder, kesin teşhis koyarım."
Log "  • Süreç 30 sn boyunca çalıştıysa: pgAdmin masaüstü kısayolunu çalıştır — config sıfırlandığı"
Log "    için master password'ünü yeniden soracak."
Log ""
Log "Log dosyası: $logFile"

Write-Host ""
Write-Host "Tamam! Çıktıyı incele ve şu dosyayı bana gönder:" -ForegroundColor Green
Write-Host "  $logFile" -ForegroundColor Yellow
Write-Host ""
Read-Host "Çıkmak için Enter'a bas"
