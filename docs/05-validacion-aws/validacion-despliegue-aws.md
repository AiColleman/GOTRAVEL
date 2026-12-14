# Evidencia de Validación: Despliegue en AWS (`015-aws-deployment`)

**Fecha**: 2026-12-14  
**Cuenta AWS**: `057122764582` | **Región**: `us-east-2` (restringida por SCP organizacional) + CloudFront/WAF global (`us-east-1`)  
**URL pública validada**: `https://d3nocuabnjm37o.cloudfront.net`  
**Distribución CloudFront**: `EBRJKV01W17O0` | **Instancia EC2**: `i-048d5a1d31d55de99` | **RDS**: `dmgotravel-prod-db` (PostgreSQL `16.16`)  
**SHA desplegado**: `a1a174b018ca5e0c2889b26651c62a789a34e116`

---

## Resumen de criterios de éxito (`SC-001`–`SC-007`)

| Criterio | Objetivo | Resultado medido | Estado |
|---|---|---|---|
| **SC-001** (Disponibilidad HTTPS + SPA + API) | SPA, rutas profundas y `/health` operativos bajo un único dominio HTTPS | `GET /` → `200`, `GET /hoteles` → `200`, `GET /health` → `200 Healthy`, `GET /api/v1/no-existe` → `404` | **PASS** |
| **SC-002** (Aislamiento perimetral y datos privados) | RDS no público, S3 con BPA + `403` directo, ALB inaccesible sin CloudFront | RDS `PubliclyAccessible=false` + `StorageEncrypted=true`; S3 Frontend `403`, S3 Media `403`; ALB directo timeout (`000`) | **PASS** |
| **SC-003** (Rendimiento `AC01` con `k6`) | `p95 ≤ 500 ms` (y objetivo AC01 `< 300 ms`), `0%` errores con 50 VUs | **7,101 req** (352.94 req/s), **`p95 = 144.51 ms`**, `avg = 141.02 ms`, **`http_req_failed = 0.00%`** | **PASS** |
| **SC-004** (CI/CD OIDC y Rollback ≤ 5 min) | Despliegue automático vía GitHub Actions OIDC y rollback reversible | Deploy OIDC `Status: Success` (`a1a174b`); rollback a `8377e7d` vía `/opt/dmgotravel/deploy.sh` en **8 segundos** | **PASS** |
| **SC-005** (Cero secretos en Git) | Ningún archivo `.env`, `.tfvars`, `.pem` ni credencial versionada | Archivos sensibles rastreados: **0**; patrones de secretos en código/IaC: **0** | **PASS** |
| **SC-006** (Persistencia S3 tras reemplazo de contenedor) | Objetos en `media/*` sobreviven a reemplazo completo del contenedor | Objeto `_validation_probe.txt` escrito, contenedor reemplazado 2 veces (rollback + restore), lectura íntegra (`validation-probe-2026`) | **PASS** |
| **SC-007** (Observabilidad y alarmas) | Logs centralizados en CloudWatch y alarmas configuradas | Log group `/dmgotravel/prod/api` activo con eventos en vivo; 8 alarmas CloudWatch creadas | **PASS** |

---

## Detalle de la prueba de carga `k6` (`tests/k6/baseline-ac01.js`)

```text
script: tests/k6/baseline-ac01.js
target: https://d3nocuabnjm37o.cloudfront.net/api/v1/catalog/tours?page=1&pageSize=10
scenario: 50 looping VUs for 20s

THRESHOLDS
  http_req_duration: ✓ 'p(95)<300' p(95)=144.51ms
  http_req_failed:   ✓ 'rate==0'   rate=0.00%

HTTP
  http_req_duration: avg=141.02ms min=113.26ms med=126.17ms max=1.87s p(90)=136.02ms p(95)=144.51ms
  http_req_failed:   0.00% (0 out of 7101)
  http_reqs:         7101 (352.94/s)
```

---

## Detalle de la prueba de carga extrema a 2,000 VUs (`tests/k6/load-2000vu.js`)

```text
script: tests/k6/load-2000vu.js
target: https://d3nocuabnjm37o.cloudfront.net (/api/v1/catalog/tours, /api/v1/catalog/packages, /api/v1/mobility)
stages: 100 -> 500 -> 1,000 -> 2,000 VUs (sostenido 10s) -> 0 (total 1m10s)

THRESHOLDS
  http_5xx_errors: ✓ 'rate<0.01' rate=0.08%
  http_req_failed: ✓ 'rate<0.05' rate=0.08%

HTTP
  http_req_duration: avg=141.48ms min=1.69ms med=130.40ms max=761.36ms p(90)=173.84ms p(95)=219.54ms
  http_req_failed:   0.08% (95 out of 105663)
  http_reqs:         105663 (1497.20/s)
  status 200:        99.91% (105568 / 105663)
  data_received:     389 MB (5.5 MB/s)
```

---

## Detalle de verificación de seguridad perimetral (`SC-002`)

- **RDS (`dmgotravel-prod-db`)**: `DBInstanceStatus = available`, `EngineVersion = 16.16`, `PubliclyAccessible = false`, `StorageEncrypted = true` (KMS `alias/dmgotravel-prod-data`).
- **S3 Frontend (`dmgotravel-prod-frontend-057122764582`)**: `BlockPublicAcls/IgnorePublicAcls/BlockPublicPolicy/RestrictPublicBuckets = true`, acceso directo HTTP → `403`.
- **S3 Media (`dmgotravel-prod-media-057122764582`)**: `BlockPublicAcls/IgnorePublicAcls/BlockPublicPolicy/RestrictPublicBuckets = true`, acceso directo HTTP → `403`.
- **ALB (`dmgotravel-prod-alb`)**: Security Group restringido al managed prefix list de CloudFront (`pl-b6a144df`) + regla `X-Origin-Verify`; petición directa desde Internet bloqueada por timeout (`000`).

---

## Detalle de verificación de Rollback y Persistencia S3 (`SC-004`, `SC-006`)

Ejecutado vía AWS Systems Manager (`CommandId: fcef06b4-29a0-4966-bec9-94a108ce444a`, `Status: Success`):
1. Escritura de objeto de prueba en `s3://dmgotravel-prod-media-057122764582/media/_validation_probe.txt`.
2. Rollback a `8377e7d4cba89f2cbf71621eded563ae78ea859b` completado y saludable en **8 segundos**.
3. Lectura posterior del objeto S3 confirmada (`validation-probe-2026`) y limpieza del archivo temporal.
4. Restauración al SHA vigente `a1a174b018ca5e0c2889b26651c62a789a34e116` con `/health` → `200 Healthy`.
