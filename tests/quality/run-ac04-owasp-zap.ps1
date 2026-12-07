<#
.SYNOPSIS
  Escaneo dinámico de seguridad AC04 con OWASP ZAP (Docker) contra /openapi/v1.yaml de DMGoTravel.Api.
  Genera reportes HTML y JSON en TestResults/owasp-zap/ (ignorado por Git).
#>
$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$apiDir = Join-Path $repoRoot "src\DMGoTravel.Api"
$apiDll = Join-Path $apiDir "bin\Debug\net10.0\DMGoTravel.Api.dll"
$reportDir = Join-Path $repoRoot "TestResults\owasp-zap"

if (-not (Test-Path $apiDll)) {
    throw "No se encontró $apiDll. Compila primero src/DMGoTravel.Api."
}

New-Item -ItemType Directory -Path $reportDir -Force | Out-Null

$proc = $null
$startedUtc = [DateTime]::UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
Write-Host "=== ESCANEO DINÁMICO DE SEGURIDAD AC04 — OWASP ZAP ($startedUtc) ==="

try {
    # 1) Reutilizar o iniciar DMGoTravel.Api escuchando en 0.0.0.0:5194 para acceso desde Docker
    $ready = $false
    try {
        $r = Invoke-WebRequest -Uri "http://127.0.0.1:5194/health" -UseBasicParsing -TimeoutSec 2 -ErrorAction Stop
        if ([int]$r.StatusCode -eq 200) {
            $ready = $true
            Write-Host "[1/3] Reutilizando DMGoTravel.Api ya activa en http://127.0.0.1:5194..."
        }
    } catch {}

    if (-not $ready) {
        Write-Host "[1/3] Iniciando DMGoTravel.Api en http://0.0.0.0:5194..."
        $proc = Start-Process -FilePath "dotnet" `
            -ArgumentList "`"$apiDll`" --contentRoot `"$apiDir`" --environment Development --urls http://0.0.0.0:5194" `
            -PassThru -WindowStyle Hidden

        for ($i = 0; $i -lt 60; $i++) {
            Start-Sleep -Milliseconds 500
            try {
                $r = Invoke-WebRequest -Uri "http://127.0.0.1:5194/health" -UseBasicParsing -TimeoutSec 2 -ErrorAction Stop
                if ([int]$r.StatusCode -eq 200) { $ready = $true; break }
            } catch {}
        }
    }
    if (-not $ready) { throw "DMGoTravel.Api no respondió /health a tiempo." }

    # 2) Ejecutar OWASP ZAP API Scan contra /openapi/v1.yaml
    Write-Host "[2/3] Ejecutando OWASP ZAP (zap-api-scan.py) contra http://host.docker.internal:5194/openapi/v1.yaml..."
    $dockerMount = "${reportDir}:/zap/wrk:rw"
    docker run --rm `
        --add-host=host.docker.internal:host-gateway `
        -v $dockerMount `
        ghcr.io/zaproxy/zaproxy:stable `
        zap-api-scan.py `
        -t "http://host.docker.internal:5194/openapi/v1.yaml" `
        -f openapi `
        -r zap-report.html `
        -J zap-report.json `
        -I

    # 3) Analizar el reporte JSON generado
    $jsonPath = Join-Path $reportDir "zap-report.json"
    if (-not (Test-Path $jsonPath)) {
        throw "No se generó $jsonPath."
    }

    $report = Get-Content -Path $jsonPath -Raw | ConvertFrom-Json
    $alerts = @()
    foreach ($site in $report.site) {
        if ($site.alerts) { $alerts += $site.alerts }
    }

    $high = @($alerts | Where-Object { $_.riskcode -eq "3" })
    $medium = @($alerts | Where-Object { $_.riskcode -eq "2" })
    $low = @($alerts | Where-Object { $_.riskcode -eq "1" })
    $info = @($alerts | Where-Object { $_.riskcode -eq "0" })

    Write-Host "`n[3/3] === RESUMEN DE ALERTAS OWASP ZAP ==="
    Write-Host "  Alta (High):         $($high.Count)"
    Write-Host "  Media (Medium):      $($medium.Count)"
    Write-Host "  Baja (Low):          $($low.Count)"
    Write-Host "  Informativa (Info):  $($info.Count)"
    Write-Host "  Reporte HTML:        $reportDir\zap-report.html"
    Write-Host "  Reporte JSON:        $jsonPath`n"

    if ($alerts.Count -gt 0) {
        $alerts | Select-Object @{N='Riesgo';E={$_.riskdesc}}, @{N='Alerta';E={$_.name}}, @{N='Instancias';E={$_.count}}, @{N='CWE';E={$_.cweid}} | Format-Table -AutoSize
    }

    if ($high.Count -gt 0) {
        Write-Error "Se detectaron $($high.Count) vulnerabilidades de riesgo ALTO."
        exit 1
    }

    Write-Host "RESULTADO AC04 (OWASP ZAP): 0 vulnerabilidades Altas/Críticas."
}
finally {
    if ($null -ne $proc -and -not $proc.HasExited) {
        Write-Host "Deteniendo DMGoTravel.Api (PID $($proc.Id))..."
        Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    }
}
