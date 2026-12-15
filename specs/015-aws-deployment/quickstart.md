# Quickstart / Runbook: Despliegue AWS (us-east-2)

**Feature**: `015-aws-deployment` | **Date**: 2026-12-10

Guía paso a paso para el primer despliegue, el corte de DNS y la operación diaria. Los comandos usan AWS CLI v2 y Terraform ≥ 1.9. Sustituir `<account>`, `<org>/<repo>` y el dominio por los valores reales.

---

## 0. Prerrequisitos

- [ ] Cuenta AWS con MFA en el usuario raíz; usuario/rol administrador con MFA (IAM Identity Center recomendado).
- [ ] AWS CLI v2, Terraform ≥ 1.9, Docker, Node 22, .NET 10 SDK, `jq`, `psql` 16.
- [ ] Acceso al registrador del dominio (para delegar NS a Route 53).
- [ ] Cuentas de Culqi, Resend y Google Cloud con acceso para cambiar webhooks / redirect URIs.

```powershell
aws configure sso          # o aws configure --profile dmgotravel-admin
aws sts get-caller-identity --profile dmgotravel-admin
```

## 1. Bootstrap (una sola vez)

1. **Presupuesto**: AWS Budgets → presupuesto mensual con alertas al 80% y 100%.
2. **Estado de Terraform**:
   ```powershell
   cd infra/terraform/bootstrap
   terraform init
   terraform apply -var "region=us-east-2"     # crea bucket dmgotravel-tfstate-<account> (versionado, cifrado, BPA)
   ```
3. **Zona DNS**: aplicar solo el recurso de la zona y delegar NS en el registrador:
   ```powershell
   cd ../envs/production
   terraform init
   terraform apply -target module.edge.aws_route53_zone.main
   terraform output route53_name_servers
   ```
   Esperar a que `nslookup -type=NS dmgotravel.com` devuelva los NS de Route 53. Si el dominio está en uso (Vercel/Render), **copiar antes** a la zona nueva todos los registros existentes (MX, TXT de Resend, etc.) y bajar los TTL a 300 s 24 h antes.

## 2. Validar código localmente

```powershell
dotnet build DMGoTravel.slnx
dotnet test tests/DMGoTravel.Domain.Tests
dotnet test tests/DMGoTravel.ArchitectureTests
docker build -t dmgotravel-api:local .
cd frontend-peru-premium; npm ci; npm run typecheck; npm test; npm run build
```

## 3. Aprovisionar la infraestructura

```powershell
cd infra/terraform/envs/production
terraform fmt -check -recursive ../..
terraform validate
terraform plan -var-file production.tfvars -out tfplan
terraform apply tfplan
terraform output
```

Salidas esperadas: `rds_endpoint`, `media_bucket`, `frontend_bucket`, `cloudfront_distribution_id`, `cloudfront_domain`, `ecr_repository_url`, `gha_deploy_role_arn`, `app_secret_arn`, `ec2_instance_id`.

> El certificado ACM de CloudFront (us-east-1) se valida por DNS en la zona Route 53; si la delegación NS no ha propagado, `apply` quedará esperando.

## 4. Base de datos: usuario de aplicación

Conectarse a RDS **desde la instancia EC2** por Session Manager (RDS no es accesible desde Internet):

```powershell
aws ssm start-session --target <ec2_instance_id>
```

```bash
# En la instancia (sudo dnf install -y postgresql16 si no está)
MASTER=$(aws secretsmanager get-secret-value --secret-id <rds-master-secret-arn> --query SecretString --output text)
export PGPASSWORD=$(echo "$MASTER" | jq -r .password)
psql "host=<rds_endpoint> user=$(echo "$MASTER" | jq -r .username) dbname=postgres sslmode=require" <<'SQL'
CREATE DATABASE dmgotravel;
CREATE ROLE dmgotravel_app LOGIN PASSWORD 'GENERAR_CON_openssl_rand';
GRANT ALL PRIVILEGES ON DATABASE dmgotravel TO dmgotravel_app;
\c dmgotravel
GRANT ALL ON SCHEMA public TO dmgotravel_app;
SQL
```

## 5. Cargar el secreto de la aplicación

Preparar `api-secret.json` **fuera del repositorio** según [runtime-config-contract.md](contracts/runtime-config-contract.md) §2 (incluir `AdminBootstrap__*` solo para el primer arranque). Generar la clave JWT:

```powershell
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out jwt.pem
# convertir a una sola línea con \n escapados para el JSON
```

```powershell
aws secretsmanager put-secret-value --secret-id dmgotravel/prod/api --secret-string file://api-secret.json
Remove-Item api-secret.json, jwt.pem
```

## 6. Configurar GitHub

1. *Settings → Environments → New environment* `production` (opcional: *required reviewers*, rama `main`).
2. Añadir las variables de [cicd-deploy-contract.md](contracts/cicd-deploy-contract.md) §2 con los *outputs* de Terraform.
3. Verificar que **no** existen secretos `AWS_ACCESS_KEY_ID` / `AWS_SECRET_ACCESS_KEY` en el repositorio ni en la organización.

## 7. Primer despliegue

1. *Merge* a `main` → `DMGOTRAVEL CI` verde → `Deploy AWS` se dispara.
2. Verificar:
   ```powershell
   curl.exe -fsS https://<cloudfront_domain>/health
   curl.exe -fsS https://<cloudfront_domain>/ | Select-String 'id="root"'
   ```
3. Revisar logs: CloudWatch → `/dmgotravel/prod/api` (stream `api-<sha>`), confirmar migraciones aplicadas y cuenta admin creada.
4. Quitar `AdminBootstrap__*` del secreto y redesplegar (`workflow_dispatch` con el mismo SHA).

**Antes de cada despliegue con migraciones nuevas**:

```powershell
aws rds create-db-snapshot --db-instance-identifier dmgotravel-prod-db --db-snapshot-identifier pre-<sha-corto>
```

## 8. Migración de datos desde Supabase (solo si existen datos productivos)

```bash
# En la instancia EC2 (salida por NAT)
pg_dump "postgresql://<supabase-user>:<pwd>@<supabase-host>:5432/postgres?sslmode=require" \
  --schema=public --no-owner --no-privileges -Fc -f /tmp/dmgo.dump
pg_restore --no-owner --role=dmgotravel_app -d "host=<rds_endpoint> dbname=dmgotravel user=dmgotravel_app sslmode=require" /tmp/dmgo.dump
shred -u /tmp/dmgo.dump
```

- Hacerlo en ventana de mantenimiento con la app antigua en solo lectura o detenida.
- Copiar multimedia existente (R2 o disco Render) a `s3://<media_bucket>/media/` manteniendo las mismas claves de objeto (`aws s3 sync` con endpoint S3 de R2 como origen).
- Ejecutar el primer despliegue AWS **después** de restaurar para que EF Core aplique solo migraciones pendientes.

## 9. Integraciones externas y corte de DNS

1. Google Cloud Console: añadir `https://dmgotravel.com/acceso` (redirect) y `https://dmgotravel.com` (origin).
2. Resend: verificar dominio (SPF/DKIM/DMARC en Route 53); webhook → `https://dmgotravel.com/api/v1/webhooks/resend`.
3. Culqi: webhook → `https://dmgotravel.com/api/v1/webhooks/culqi`.
4. Terraform crea los Alias `dmgotravel.com` / `www` → CloudFront. Comprobar:
   ```powershell
   nslookup dmgotravel.com
   curl.exe -I https://dmgotravel.com
   ```
5. Pruebas de aceptación (SC-008): registro, login (email y Google), reserva, pago sandbox Culqi, webhook, correo, vencimiento de reserva pendiente en ≤ 60 s, subida de imagen de hotel, panel admin.
6. Pasar las reglas WAF de `Count` a `Block` tras una semana de observación.
7. Retirar los recursos antiguos (Render, Vercel, Supabase, R2) tras 2 semanas sin incidencias y con backup final descargado.

## 10. Operación diaria

| Tarea | Cómo |
|---|---|
| Ver logs | CloudWatch Logs Insights sobre `/dmgotravel/prod/api` |
| Acceder a la instancia | `aws ssm start-session --target <id>` (nunca SSH) |
| Estado del contenedor | `docker ps`, `docker logs --tail 200 dmgotravel-api` |
| Rollback | Actions → *Deploy AWS* → `image_tag=<sha anterior>` |
| Rotar un secreto | `put-secret-value` + redeploy del SHA actual |
| Restaurar BD | RDS → *Restore to point in time* / snapshot → nueva instancia → actualizar `ConnectionStrings__DefaultConnection` → redeploy |
| Pruebas de carga | `k6 run -e BASE_URL=https://dmgotravel.com tests/k6/baseline-ac01.js` (avisar: el WAF puede limitar por IP) |
| Costes | Cost Explorer filtrado por tag `Project=dmgotravel` |

## 11. Verificación de seguridad (SC-002, SC-005)

```powershell
# Bucket frontend no accesible directamente
curl.exe -s -o NUL -w "%{http_code}" https://<frontend_bucket>.s3.us-east-2.amazonaws.com/index.html   # 403
# ALB no accesible sin CloudFront
curl.exe -sk -o NUL -w "%{http_code}" https://origin-api.dmgotravel.com/health                          # timeout o 403
# Escaneo de secretos
docker run --rm -v ${PWD}:/repo zricethezav/gitleaks:latest detect -s /repo
trivy image <ecr_repository_url>:<sha>
```
