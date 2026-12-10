param(
    [string]$SqlServer = "",
    [int]$Port = 5021,
    [switch]$NoBrowser
)

$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$mvcDir = Join-Path $root "LuarcaDynamicPortfolio.Mvc"
$mvcProj = Join-Path $mvcDir "LuarcaDynamicPortfolio.Mvc.csproj"
$appSettingsPath = Join-Path $mvcDir "appsettings.json"
$exePath = Join-Path $mvcDir "bin\Debug\net8.0\LuarcaDynamicPortfolio.Mvc.exe"

Write-Host ""
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host "   LUARCA DYNAMIC PORTFOLIO - ONE-CLICK LAUNCHER" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host ""

# 1. Verify .NET SDK / CLI
$dotnetCmd = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnetCmd) {
    Write-Host "[ERROR] .NET SDK/Runtime ('dotnet') was not found on this machine." -ForegroundColor Red
    Write-Host "        Install .NET 8 SDK from: https://dotnet.microsoft.com/download/dotnet/8.0" -ForegroundColor Yellow
    exit 1
}
$dotnetVer = (& dotnet --version 2>$null)
Write-Host "[OK] .NET CLI detected: v$dotnetVer" -ForegroundColor Green

# 2. Helper functions
function Test-SqlConnection {
    param(
        [string]$ServerName,
        [int]$TimeoutSeconds = 6
    )
    if ([string]::IsNullOrWhiteSpace($ServerName)) { return $false }
    $conn = $null
    try {
        $connStr = "Data Source=$ServerName;Initial Catalog=master;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=$TimeoutSeconds;"
        $conn = New-Object System.Data.SqlClient.SqlConnection($connStr)
        $conn.Open()
        return $true
    }
    catch {
        return $false
    }
    finally {
        if ($conn) { $conn.Dispose() }
    }
}

function Try-StartSqlService {
    param([string]$ServiceName)
    $svc = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
    if ($svc -and $svc.Status -ne "Running") {
        Write-Host "[..] Starting SQL service '$ServiceName'..." -ForegroundColor Yellow
        try {
            Start-Service -Name $ServiceName -ErrorAction Stop
            Start-Sleep -Seconds 2
        }
        catch {
            Write-Host "[WARN] Could not start '$ServiceName' (may need Administrator rights)." -ForegroundColor DarkYellow
        }
    }
}

function Test-PortAvailable {
    param([int]$CheckPort)
    $listener = $null
    try {
        $listener = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, $CheckPort)
        $listener.Start()
        return $true
    }
    catch {
        return $false
    }
    finally {
        if ($listener) { $listener.Stop() }
    }
}

# 3. Auto-detect SQL Server instance
$candidates = New-Object System.Collections.Generic.List[string]
if (-not [string]::IsNullOrWhiteSpace($SqlServer)) {
    $candidates.Add($SqlServer.Trim())
}
else {
    if (Test-Path $appSettingsPath) {
        try {
            $json = Get-Content -Path $appSettingsPath -Raw | ConvertFrom-Json
            $cs = [string]$json.ConnectionStrings.PersonalWebsiteDB
            if ($cs -match "Data Source=([^;]+)") {
                $candidates.Add($Matches[1].Trim())
            }
        }
        catch {}
    }

    foreach ($fallback in @(".\SQLEXPRESS", ".", "(localdb)\MSSQLLocalDB")) {
        if (-not $candidates.Contains($fallback)) {
            $candidates.Add($fallback)
        }
    }
}

$selectedSql = $null
foreach ($candidate in $candidates) {
    $probeTimeout = 6
    $isManual = -not [string]::IsNullOrWhiteSpace($SqlServer)
    if ($candidate -eq ".\SQLEXPRESS") {
        $svc = Get-Service -Name "MSSQL`$SQLEXPRESS" -ErrorAction SilentlyContinue
        if (-not $svc -and -not $isManual) { continue }
        Try-StartSqlService -ServiceName "MSSQL`$SQLEXPRESS"
        $probeTimeout = 8
    }
    elseif ($candidate -eq ".") {
        $svc = Get-Service -Name "MSSQLSERVER" -ErrorAction SilentlyContinue
        if (-not $svc -and -not $isManual) { continue }
        Try-StartSqlService -ServiceName "MSSQLSERVER"
        $probeTimeout = 8
    }
    elseif ($candidate -like "(localdb)*") {
        $localDbCmd = Get-Command sqllocaldb -ErrorAction SilentlyContinue
        if (-not $localDbCmd -and -not $isManual) { continue }
        if ($localDbCmd) { & sqllocaldb start MSSQLLocalDB 2>$null | Out-Null }
        $probeTimeout = 8
    }

    Write-Host "[..] Checking SQL Server at '$candidate'..." -ForegroundColor Gray
    if (Test-SqlConnection -ServerName $candidate -TimeoutSeconds $probeTimeout) {
        $selectedSql = $candidate
        break
    }
}

if (-not $selectedSql) {
    Write-Host ""
    Write-Host "[ERROR] Could not connect to any local MS SQL Server instance." -ForegroundColor Red
    Write-Host "        Checked: $($candidates -join ', ')" -ForegroundColor Yellow
    Write-Host "        Fix: Ensure SQL Server Express, SQL Server, or Visual Studio LocalDB is installed/running," -ForegroundColor Yellow
    Write-Host "             or run: run.bat -SqlServer YOUR_SERVER_NAME" -ForegroundColor Yellow
    exit 1
}

Write-Host "[OK] Using SQL Server: $selectedSql (Database: PersonalWebsiteDB)" -ForegroundColor Green

# Inject detected connection string cleanly via environment variable (no config file rewrite needed)
$env:ConnectionStrings__PersonalWebsiteDB = "Data Source=$selectedSql;Initial Catalog=PersonalWebsiteDB;Integrated Security=True;TrustServerCertificate=True;"
$env:ASPNETCORE_ENVIRONMENT = "Development"

# 4. Stop any previous instance so DLLs aren't locked
Get-Process -Name "LuarcaDynamicPortfolio.Mvc" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300

# 5. Build project (falls back to existing compiled binary if offline)
Write-Host "[..] Building application..." -ForegroundColor Gray
& dotnet build $mvcProj --nologo -v q
if ($LASTEXITCODE -ne 0) {
    if (Test-Path $exePath) {
        Write-Host "[WARN] Build failed (possibly offline). Using existing compiled binary." -ForegroundColor Yellow
    }
    else {
        Write-Host "[ERROR] Build failed and no pre-built binary exists." -ForegroundColor Red
        exit 1
    }
}
else {
    Write-Host "[OK] Build succeeded." -ForegroundColor Green
}

if (-not (Test-Path $exePath)) {
    Write-Host "[ERROR] Expected executable not found: $exePath" -ForegroundColor Red
    exit 1
}

# 6. Pick an available HTTP port starting at $Port
$chosenPort = $Port
while (-not (Test-PortAvailable -CheckPort $chosenPort)) {
    $chosenPort++
    if ($chosenPort -gt ($Port + 30)) {
        Write-Host "[ERROR] No available port found between $Port and $($Port + 30)." -ForegroundColor Red
        exit 1
    }
}

$appUrl = "http://localhost:$chosenPort"
Write-Host "[..] Starting web server on $appUrl ..." -ForegroundColor Gray

$proc = Start-Process -FilePath $exePath `
    -WorkingDirectory $mvcDir `
    -ArgumentList "--urls=$appUrl" `
    -NoNewWindow `
    -PassThru

try {
    # Wait until HTTP server responds
    $ready = $false
    for ($i = 0; $i -lt 40; $i++) {
        if ($proc.HasExited) {
            Write-Host "[ERROR] Server process exited unexpectedly (Exit code: $($proc.ExitCode))." -ForegroundColor Red
            exit 1
        }
        try {
            $resp = Invoke-WebRequest -Uri "$appUrl/Account/Login" -TimeoutSec 2 -UseBasicParsing -ErrorAction Stop
            if ($resp.StatusCode -eq 200) {
                $ready = $true
                break
            }
        }
        catch {
            Start-Sleep -Milliseconds 400
        }
    }

    Write-Host ""
    Write-Host "============================================================" -ForegroundColor Green
    Write-Host "   WEBSITE IS RUNNING: $appUrl" -ForegroundColor Green
    Write-Host "============================================================" -ForegroundColor Green
    Write-Host "   Fresh DB Demo Accounts (created only if Users table is empty):"
    Write-Host "     Admin : username = admin   | password = Admin123!" -ForegroundColor Cyan
    Write-Host "     User  : username = user    | password = User123!" -ForegroundColor Cyan
    Write-Host ""
    Write-Host "   Keep this window open during your presentation." -ForegroundColor Yellow
    Write-Host "   Press Ctrl+C or close this window to stop the server." -ForegroundColor Yellow
    Write-Host "============================================================" -ForegroundColor Green
    Write-Host ""

    if (-not $NoBrowser -and $ready) {
        Start-Process $appUrl | Out-Null
    }

    while (-not $proc.HasExited) {
        Start-Sleep -Milliseconds 400
    }
}
finally {
    if ($proc -and -not $proc.HasExited) {
        Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    }
}
