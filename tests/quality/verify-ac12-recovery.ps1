<#
.SYNOPSIS
  Simulacro de Recuperabilidad AC12 (Backup pg_dump + Restauración aislada pg_restore + Verificación de integridad).
  NO modifica ni sobrescribe la base de datos dmgotravel_dev.
#>
$ErrorActionPreference = "Stop"

$container = "dmgotravel-postgres"
$pgUser = "dmgotravel_user"
$sourceDb = "dmgotravel_dev"
$targetDb = "dmgotravel_restore_test"
$dumpPath = "/tmp/ac12_backup.dump"

function Get-TableCounts {
    param([string]$Database)
    $sql = @"
SELECT schemaname || '.' || relname AS tbl,
       (xpath('/row/cnt/text()', query_to_xml(format('SELECT count(*) AS cnt FROM %I.%I', schemaname, relname), false, true, '')))[1]::text::int AS row_count
FROM pg_stat_user_tables
ORDER BY 1;
"@
    $raw = docker exec $container psql -U $pgUser -d $Database -t -A -F "|" -c $sql
    if ($LASTEXITCODE -ne 0) { throw "Error consultando conteos en $Database" }
    $map = [ordered]@{}
    foreach ($line in $raw) {
        if (-not [string]::IsNullOrWhiteSpace($line) -and $line.Contains("|")) {
            $parts = $line.Split("|")
            $map[$parts[0].Trim()] = [int]$parts[1].Trim()
        }
    }
    return $map
}

$startedUtc = [DateTime]::UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
Write-Host "=== SIMULACRO DE RECUPERABILIDAD AC12 ($startedUtc) ==="
Write-Host "Contenedor: $container | Origen: $sourceDb | Destino aislado: $targetDb`n"

try {
    # 1) Capturar conteo de tablas origen
    $sourceCounts = Get-TableCounts -Database $sourceDb
    $sourceMigrations = (docker exec $container psql -U $pgUser -d $sourceDb -t -A -c 'SELECT count(*) FROM "__EFMigrationsHistory";').Trim()
    Write-Host "[1/5] Origen verificado: $($sourceCounts.Count) tablas de usuario | $sourceMigrations migraciones EF Core."

    # 2) Ejecutar respaldo lógico comprimido (pg_dump -Fc)
    $swBackup = [System.Diagnostics.Stopwatch]::StartNew()
    docker exec $container pg_dump -U $pgUser -Fc -d $sourceDb -f $dumpPath
    if ($LASTEXITCODE -ne 0) { throw "pg_dump falló con código $LASTEXITCODE" }
    $swBackup.Stop()

    $dumpBytes = (docker exec $container sh -c "stat -c %s $dumpPath").Trim()
    $dumpSha256 = ((docker exec $container sh -c "sha256sum $dumpPath") -split "\s+")[0]
    Write-Host "[2/5] Backup completado en $($swBackup.ElapsedMilliseconds) ms | Tamaño: $dumpBytes bytes | SHA256: $($dumpSha256.Substring(0, 16))..."

    # 3) Crear base aislada y restaurar midiendo RTO
    $swRto = [System.Diagnostics.Stopwatch]::StartNew()
    docker exec $container psql -U $pgUser -d postgres -c "DROP DATABASE IF EXISTS $targetDb WITH (FORCE);" | Out-Null
    docker exec $container psql -U $pgUser -d postgres -c "CREATE DATABASE $targetDb OWNER $pgUser;" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "No se pudo crear la base aislada $targetDb" }

    docker exec $container pg_restore -U $pgUser -d $targetDb --no-owner --exit-on-error $dumpPath
    if ($LASTEXITCODE -ne 0) { throw "pg_restore falló con código $LASTEXITCODE" }

    $ping = (docker exec $container psql -U $pgUser -d $targetDb -t -A -c "SELECT 1;").Trim()
    if ($ping -ne "1") { throw "La base restaurada no respondió al health check SQL" }
    $swRto.Stop()

    Write-Host "[3/5] Restauración aislada completada | RTO observado: $($swRto.ElapsedMilliseconds) ms ($([math]::Round($swRto.Elapsed.TotalSeconds, 2)) s)"

    # 4) Comparar integridad tabla por tabla + migraciones
    $targetCounts = Get-TableCounts -Database $targetDb
    $targetMigrations = (docker exec $container psql -U $pgUser -d $targetDb -t -A -c 'SELECT count(*) FROM "__EFMigrationsHistory";').Trim()

    $diffs = @()
    $totalRowsSource = 0
    $totalRowsTarget = 0
    foreach ($tbl in $sourceCounts.Keys) {
        $src = $sourceCounts[$tbl]
        $dst = if ($targetCounts.Contains($tbl)) { $targetCounts[$tbl] } else { -1 }
        $totalRowsSource += $src
        if ($dst -ge 0) { $totalRowsTarget += $dst }
        if ($src -ne $dst) {
            $diffs += "$tbl (origen=$src, restaurada=$dst)"
        }
    }

    $migrationsMatch = ($sourceMigrations -eq $targetMigrations)
    if (-not $migrationsMatch) {
        $diffs += "__EFMigrationsHistory (origen=$sourceMigrations, restaurada=$targetMigrations)"
    }

    Write-Host "[4/5] Integridad verificada: $($targetCounts.Count)/$($sourceCounts.Count) tablas | $totalRowsTarget/$totalRowsSource filas | Migraciones: $targetMigrations/$sourceMigrations | Diferencias: $($diffs.Count)"

    # Mostrar resumen de tablas clave de negocio
    Write-Host "`nTablas verificadas (origen vs restaurada):"
    $summary = foreach ($tbl in $sourceCounts.Keys) {
        [PSCustomObject]@{
            Tabla = $tbl
            Origen = $sourceCounts[$tbl]
            Restaurada = $targetCounts[$tbl]
            Integra = ($sourceCounts[$tbl] -eq $targetCounts[$tbl])
        }
    }
    $summary | Format-Table -AutoSize

    if ($diffs.Count -gt 0) {
        Write-Error "Inconsistencias detectadas tras restaurar: $($diffs -join '; ')"
        exit 1
    }

    Write-Host "RESULTADO AC12: APROBADO (100% integridad, 0 diferencias, RTO=$($swRto.ElapsedMilliseconds) ms, RPO=0 en punto de respaldo)."
}
finally {
    # 5) Limpieza garantizada de la BD temporal y del archivo dump
    Write-Host "[5/5] Limpiando base temporal $targetDb y archivo $dumpPath..."
    docker exec $container psql -U $pgUser -d postgres -c "DROP DATABASE IF EXISTS $targetDb WITH (FORCE);" 2>$null | Out-Null
    docker exec $container rm -f $dumpPath 2>$null | Out-Null
}
