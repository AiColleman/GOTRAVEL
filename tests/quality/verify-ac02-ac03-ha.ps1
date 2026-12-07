<#
.SYNOPSIS
  Verificación AC02 (Disponibilidad / Health Checks / Aislamiento) y AC03 (Escalabilidad Multi-Instancia Stateless).
  Levanta 2 instancias independientes de DMGoTravel.Api (puertos 5194 y 5195) sobre PostgreSQL,
  valida JWT compartido sin afinidad de sesión, simula caída/reinicio de instancia A y verifica continuidad en instancia B.
#>
$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$apiDir = Join-Path $repoRoot "src\DMGoTravel.Api"
$apiDll = Join-Path $apiDir "bin\Debug\net10.0\DMGoTravel.Api.dll"

if (-not (Test-Path $apiDll)) {
    throw "No se encontró $apiDll. Compila primero src/DMGoTravel.Api."
}

$urlA = "http://localhost:5194"
$urlB = "http://localhost:5195"
$procA = $null
$procB = $null
$checks = @()

function Add-Check {
    param([string]$Group, [string]$Name, [bool]$Pass, [string]$Detail)
    $script:checks += [PSCustomObject]@{ Group = $Group; Check = $Name; Pass = $Pass; Detail = $Detail }
}

function Start-ApiInstance {
    param([string]$Url)
    $p = Start-Process -FilePath "dotnet" `
        -ArgumentList "`"$apiDll`" --contentRoot `"$apiDir`" --environment Development --urls $Url" `
        -PassThru -WindowStyle Hidden
    for ($i = 0; $i -lt 30; $i++) {
        Start-Sleep -Milliseconds 500
        try {
            $r = Invoke-WebRequest -Uri "$Url/health" -UseBasicParsing -TimeoutSec 2 -ErrorAction Stop
            if ([int]$r.StatusCode -eq 200) { return $p }
        } catch {}
    }
    throw "La instancia en $Url no respondió /health a tiempo."
}

function Stop-ApiInstance {
    param($Proc)
    if ($null -ne $Proc -and -not $Proc.HasExited) {
        Stop-Process -Id $Proc.Id -Force -ErrorAction SilentlyContinue
        $Proc.WaitForExit(3000) | Out-Null
    }
}

$startedUtc = [DateTime]::UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
Write-Host "=== PRUEBA MULTI-INSTANCIA Y DISPONIBILIDAD AC02 + AC03 ($startedUtc) ===`n"

try {
    # 1) Levantar Instancia A (5194) e Instancia B (5195)
    Write-Host "[1/5] Iniciando Instancia A ($urlA) e Instancia B ($urlB)..."
    $procA = Start-ApiInstance -Url $urlA
    $procB = Start-ApiInstance -Url $urlB

    # 2) AC02: 10 comprobaciones /health (5 por instancia)
    $healthOk = 0
    for ($i = 0; $i -lt 5; $i++) {
        if ([int](Invoke-WebRequest "$urlA/health" -UseBasicParsing).StatusCode -eq 200) { $healthOk++ }
        if ([int](Invoke-WebRequest "$urlB/health" -UseBasicParsing).StatusCode -eq 200) { $healthOk++ }
    }
    Add-Check "AC02" "Health checks en 2 instancias (10/10)" ($healthOk -eq 10) "$healthOk/10 HTTP 200"

    # 3) AC03: Registrar y autenticar en Instancia A, consumir con el MISMO JWT en Instancia B
    Write-Host "[2/5] Autenticando en Instancia A y probando mismo JWT en Instancia B..."
    $ts = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
    $email = "ha-ac03-$ts@example.test"
    $password = "Clave-ficticia-123"

    $null = Invoke-RestMethod -Method POST -Uri "$urlA/api/v1/auth/register" -ContentType "application/json" `
        -Body (@{ email = $email; password = $password; fullName = "Cliente Multi-Instancia"; phone = $null } | ConvertTo-Json)
    $tok = Invoke-RestMethod -Method GET -Uri "$urlA/api/v1/auth/dev/verification-token?email=$([Uri]::EscapeDataString($email))"
    $null = Invoke-RestMethod -Method POST -Uri "$urlA/api/v1/auth/verify-email" -ContentType "application/json" `
        -Body (@{ token = $tok.token } | ConvertTo-Json)
    $loginA = Invoke-RestMethod -Method POST -Uri "$urlA/api/v1/auth/login" -ContentType "application/json" `
        -Body (@{ email = $email; password = $password } | ConvertTo-Json)

    $jwt = $loginA.accessToken
    $authHdr = @{ Authorization = "Bearer $jwt" }

    # Consultar perfil en Instancia B usando JWT emitido por Instancia A
    $profileB = Invoke-RestMethod -Method GET -Uri "$urlB/api/v1/profile" -Headers $authHdr
    Add-Check "AC03" "Mismo JWT emitido en A aceptado en B (/profile)" ($profileB.email -eq $email) "email=$($profileB.email)"

    # Obtener una salida disponible y crear reserva en Instancia A
    $tours = (Invoke-RestMethod -Method GET -Uri "$urlA/api/v1/catalog/tours?page=1&pageSize=10").items
    $departureId = $null
    foreach ($t in $tours) {
        $det = Invoke-RestMethod -Method GET -Uri "$urlA/api/v1/catalog/tours/$($t.id)"
        foreach ($d in $det.departures) {
            $spots = if ($null -ne $d.availableSpots) { $d.availableSpots } else { $d.capacity }
            if ($spots -gt 0) { $departureId = $d.id; break }
        }
        if ($departureId) { break }
    }
    if (-not $departureId) { throw "No hay salidas disponibles para la prueba." }

    $createHdr = @{ Authorization = "Bearer $jwt"; "Idempotency-Key" = "ac03-create-$ts" }
    $resA = Invoke-RestMethod -Method POST -Uri "$urlA/api/v1/reservations" -Headers $createHdr -ContentType "application/json" `
        -Body (@{ departureId = $departureId; travelers = 1 } | ConvertTo-Json)
    Add-Check "AC03" "Reserva creada en Instancia A" ($null -ne $resA.id) "id=$($resA.id)"

    # Leer esa misma reserva desde Instancia B
    $resB = Invoke-RestMethod -Method GET -Uri "$urlB/api/v1/reservations/$($resA.id)" -Headers $authHdr
    Add-Check "AC03" "Reserva creada en A visible inmediatamente en B" ($resB.id -eq $resA.id) "status=$($resB.status)"

    # 4) AC02 + AC03: Simular caída total de Instancia A y verificar continuidad en Instancia B
    Write-Host "[3/5] Simulando caída de Instancia A (PID $($procA.Id)) y validando continuidad en Instancia B..."
    Stop-ApiInstance -Proc $procA
    $procA = $null

    $aDown = $false
    try {
        Invoke-WebRequest "$urlA/health" -UseBasicParsing -TimeoutSec 2 -ErrorAction Stop | Out-Null
    } catch { $aDown = $true }
    Add-Check "AC02" "Instancia A efectivamente caída" $aDown "Puerto 5194 detenido"

    # Instancia B sigue respondiendo y cancela la reserva (liberando cupo) con el mismo JWT
    $healthB = Invoke-WebRequest "$urlB/health" -UseBasicParsing
    Add-Check "AC02" "Instancia B continúa disponible tras caída de A" ([int]$healthB.StatusCode -eq 200) "HTTP $([int]$healthB.StatusCode)"

    $cancelHdr = @{ Authorization = "Bearer $jwt"; "Idempotency-Key" = "ac03-cancel-$ts" }
    $cancelledB = Invoke-RestMethod -Method POST -Uri "$urlB/api/v1/reservations/$($resA.id)/cancel" -Headers $cancelHdr -ContentType "application/json" `
        -Body (@{ version = $resB.version } | ConvertTo-Json)
    Add-Check "AC03" "Cancelación en Instancia B tras caída de A (cupo liberado)" ($cancelledB.status -eq "cancelled") "status=$($cancelledB.status)"

    # 5) Reiniciar Instancia A, medir tiempo de recuperación y comprobar estado persistente
    Write-Host "[4/5] Reiniciando Instancia A y midiendo tiempo de recuperación..."
    $swRestart = [System.Diagnostics.Stopwatch]::StartNew()
    $procA = Start-ApiInstance -Url $urlA
    $swRestart.Stop()

    $resAfterRestart = Invoke-RestMethod -Method GET -Uri "$urlA/api/v1/reservations/$($resA.id)" -Headers $authHdr
    Add-Check "AC02" "Recuperación de Instancia A tras reinicio" ($swRestart.ElapsedMilliseconds -lt 15000) "Recuperada en $($swRestart.ElapsedMilliseconds) ms"
    Add-Check "AC03" "Instancia A reiniciada lee estado persistido sin memoria local" ($resAfterRestart.status -eq "cancelled") "status=$($resAfterRestart.status)"

    Write-Host "`n[5/5] Resumen de verificaciones AC02 + AC03:"
    $checks | Format-Table -AutoSize

    $passed = ($checks | Where-Object { $_.Pass }).Count
    $total = $checks.Count
    Write-Host "TOTAL AC02 + AC03: $passed / $total aprobados | Tiempo de recuperación instancia A: $($swRestart.ElapsedMilliseconds) ms"
    if ($passed -ne $total) { exit 1 }
}
finally {
    Write-Host "Deteniendo instancias de prueba (5194 y 5195)..."
    Stop-ApiInstance -Proc $procA
    Stop-ApiInstance -Proc $procB
}
