$ErrorActionPreference = "Stop"
$base = "http://localhost:5194"
$results = @()

function Invoke-Probe {
    param(
        [string]$Method = "GET",
        [string]$Path,
        [hashtable]$Headers = @{},
        [string]$Body = $null,
        [string]$ContentType = "application/json"
    )
    $uri = "$base$Path"
    try {
        $params = @{
            Uri = $uri
            Method = $Method
            Headers = $Headers
            UseBasicParsing = $true
            TimeoutSec = 10
        }
        if ($null -ne $Body) {
            $params.Body = $Body
            $params.ContentType = $ContentType
        }
        $resp = Invoke-WebRequest @params
        $contentText = if ($resp.Content -is [byte[]]) { [System.Text.Encoding]::UTF8.GetString($resp.Content) } else { [string]$resp.Content }
        return [PSCustomObject]@{
            Status = [int]$resp.StatusCode
            ContentType = ($resp.Headers["Content-Type"] -join ", ")
            Headers = $resp.Headers
            Body = $contentText
        }
    } catch {
        $r = $_.Exception.Response
        if ($null -eq $r) {
            return [PSCustomObject]@{ Status = 0; ContentType = ""; Headers = @{}; Body = $_.Exception.Message }
        }
        $status = [int]$r.StatusCode
        $ct = $r.Content.Headers.ContentType.ToString()
        $hdrs = @{}
        foreach ($h in $r.Headers) { $hdrs[$h.Key] = ($h.Value -join ", ") }
        $bodyText = if ($_.ErrorDetails -and $_.ErrorDetails.Message) { $_.ErrorDetails.Message } else { "" }
        return [PSCustomObject]@{
            Status = $status
            ContentType = $ct
            Headers = $hdrs
            Body = $bodyText
        }
    }
}

function Add-Check {
    param([string]$Group, [string]$Name, [bool]$Pass, [string]$Detail)
    $script:results += [PSCustomObject]@{ Group = $Group; Check = $Name; Pass = $Pass; Detail = $Detail }
}

# --- Preparar usuario cliente autenticado ---
$ts = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
$email = "sec-ac04-$ts@example.test"
$pass = "Clave-ficticia-123"
$reg = Invoke-Probe -Method POST -Path "/api/v1/auth/register" -Body (@{ email = $email; password = $pass; fullName = "Cliente Seguridad"; phone = $null } | ConvertTo-Json)
$tok = (Invoke-Probe -Method GET -Path "/api/v1/auth/dev/verification-token?email=$([Uri]::EscapeDataString($email))").Body | ConvertFrom-Json
$null = Invoke-Probe -Method POST -Path "/api/v1/auth/verify-email" -Body (@{ token = $tok.token } | ConvertTo-Json)
$login = (Invoke-Probe -Method POST -Path "/api/v1/auth/login" -Body (@{ email = $email; password = $pass } | ConvertTo-Json)).Body | ConvertFrom-Json
$clientToken = $login.accessToken

# ==================== AC04: SEGURIDAD ====================

# 1) Sin token en endpoints protegidos -> 401
foreach ($ep in @("/api/v1/profile", "/api/v1/reservations", "/api/v1/admin/clients", "/api/v1/admin/reservations", "/api/v1/admin/audit", "/api/v1/admin/hotels")) {
    $r = Invoke-Probe -Method GET -Path $ep
    Add-Check "AC04" "Sin token $ep -> 401" ($r.Status -eq 401) "HTTP $($r.Status)"
}

# 2) JWT manipulado -> 401
$tampered = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIwMDAwMDAwMC0wMDAwLTAwMDAtMDAwMC0wMDAwMDAwMDAwMDEiLCJyb2xlIjoiQWRtaW4ifQ.invalidsignature"
$rTampered = Invoke-Probe -Method GET -Path "/api/v1/profile" -Headers @{ Authorization = "Bearer $tampered" }
Add-Check "AC04" "JWT manipulado /api/v1/profile -> 401" ($rTampered.Status -eq 401) "HTTP $($rTampered.Status)"

# 3) Escalada de privilegios: cliente normal -> endpoints Admin -> 403
$clientHdr = @{ Authorization = "Bearer $clientToken" }
foreach ($ep in @("/api/v1/admin/clients", "/api/v1/admin/reservations", "/api/v1/admin/audit", "/api/v1/admin/hotels", "/api/v1/admin/mobility")) {
    $r = Invoke-Probe -Method GET -Path $ep -Headers $clientHdr
    Add-Check "AC04" "Escalada rol cliente $ep -> 403" ($r.Status -eq 403) "HTTP $($r.Status)"
}

# 4) Webhook Culqi sin firma HMAC -> 401
$rHook = Invoke-Probe -Method POST -Path "/api/v1/webhooks/culqi" -Body '{"id":"evt_test","type":"charge.creation.succeeded"}'
Add-Check "AC04" "Webhook Culqi sin firma -> 401" ($rHook.Status -eq 401) "HTTP $($rHook.Status)"

# 5) CORS con origen malicioso rechazado
$rCors = Invoke-Probe -Method OPTIONS -Path "/api/v1/catalog/tours" -Headers @{ Origin = "https://evil.attacker.test"; "Access-Control-Request-Method" = "GET" }
$acao = $rCors.Headers["Access-Control-Allow-Origin"]
$corsOk = ([string]::IsNullOrEmpty($acao) -or ($acao -ne "https://evil.attacker.test" -and $acao -ne "*"))
Add-Check "AC04" "CORS rechaza origen no autorizado" $corsOk "ACAO='$acao' HTTP $($rCors.Status)"

# 6) No fuga de stack traces / secretos en errores
$r404 = Invoke-Probe -Method GET -Path "/api/v1/reservations/11111111-1111-1111-1111-111111111111" -Headers $clientHdr
$noLeak = -not ($r404.Body -match "StackTrace|Npgsql|ConnectionString|Secret|Exception:")
Add-Check "AC04" "Sin fuga de stacktrace/secretos en 404" ($r404.Status -eq 404 -and $noLeak) "HTTP $($r404.Status) CT=$($r404.ContentType)"

# 7) Validación de entrada (login inválido -> 401, payload inválido -> 400)
$rBadLogin = Invoke-Probe -Method POST -Path "/api/v1/auth/login" -Body '{"email":"admin@dmgotravel.com","password":"wrong-password"}'
Add-Check "AC04" "Login credenciales inválidas -> 401" ($rBadLogin.Status -eq 401) "HTTP $($rBadLogin.Status)"

# ==================== AC08: INTEROPERABILIDAD ====================

# 1) OpenAPI 3.1 YAML servido correctamente
$rSpec = Invoke-Probe -Method GET -Path "/openapi/v1.yaml"
$specValid = ($rSpec.Status -eq 200 -and $rSpec.Body -match "openapi:\s*3\." -and $rSpec.Body -match "paths:")
$pathMatches = [regex]::Matches($rSpec.Body, "(?m)^  (/[^\s:]+):")
$docPathCount = $pathMatches.Count
Add-Check "AC08" "OpenAPI /openapi/v1.yaml accesible y válido" $specValid "HTTP $($rSpec.Status), $docPathCount rutas documentadas"

# 2) Swagger UI accesible
$rSwagger = Invoke-Probe -Method GET -Path "/swagger"
Add-Check "AC08" "Swagger UI /swagger accesible" ($rSwagger.Status -eq 200 -and $rSwagger.Body -match "SwaggerUIBundle") "HTTP $($rSwagger.Status)"

# 3) ProblemDetails RFC 7807 en errores (401, 403, 404, 400)
$r400 = Invoke-Probe -Method POST -Path "/api/v1/auth/register" -Body '{"email":"not-an-email","password":"123","fullName":""}'
$problemProbes = @(
    @{ Name = "400 Validation"; Resp = $r400 },
    @{ Name = "401 Unauthorized"; Resp = $rTampered },
    @{ Name = "403 Forbidden"; Resp = (Invoke-Probe -Method GET -Path "/api/v1/admin/clients" -Headers $clientHdr) },
    @{ Name = "404 NotFound"; Resp = $r404 }
)
foreach ($p in $problemProbes) {
    $isProblemCt = $p.Resp.ContentType -match "application/problem\+json"
    $hasFields = $false
    try {
        $j = $p.Resp.Body | ConvertFrom-Json
        $hasFields = ($null -ne $j.title) -and ($null -ne $j.status)
    } catch {}
    Add-Check "AC08" "ProblemDetails RFC 7807 en $($p.Name)" ($isProblemCt -and $hasFields) "HTTP $($p.Resp.Status) CT=$($p.Resp.ContentType)"
}

# 4) Cabecera de correlación / traceId en respuestas
$rTours = Invoke-Probe -Method GET -Path "/api/v1/catalog/tours?page=1&pageSize=5"
$corrId = $rTours.Headers["X-Correlation-Id"]
if (-not $corrId) { $corrId = $rTours.Headers["X-Correlation-ID"] }
$hasTraceId = ($rTampered.Body -match '"traceId"\s*:\s*"[^"]+"')
Add-Check "AC08" "Trazabilidad (X-Correlation-Id o traceId RFC7807)" ((-not [string]::IsNullOrWhiteSpace($corrId)) -or $hasTraceId) "Header='$corrId' traceId=$hasTraceId"

# 5) Contrato JSON de catálogo (tours, packages, hotels, mobility)
$toursJson = $rTours.Body | ConvertFrom-Json
$toursOk = ($rTours.Status -eq 200 -and $null -ne $toursJson.items -and $null -ne $toursJson.total)
Add-Check "AC08" "Contrato JSON paginado /api/v1/catalog/tours" $toursOk "HTTP $($rTours.Status), total=$($toursJson.total)"

$rHotels = Invoke-Probe -Method GET -Path "/api/v1/hotels"
Add-Check "AC08" "Contrato JSON /api/v1/hotels" ($rHotels.Status -eq 200 -and $rHotels.ContentType -match "application/json") "HTTP $($rHotels.Status)"

$rMob = Invoke-Probe -Method GET -Path "/api/v1/mobility"
Add-Check "AC08" "Contrato JSON /api/v1/mobility" ($rMob.Status -eq 200 -and $rMob.ContentType -match "application/json") "HTTP $($rMob.Status)"

# Imprimir resumen
$results | Format-Table -AutoSize
$passed = ($results | Where-Object { $_.Pass }).Count
$total = $results.Count
Write-Host "`nTOTAL CHECKS: $passed / $total aprobados"
if ($passed -ne $total) { exit 1 }
