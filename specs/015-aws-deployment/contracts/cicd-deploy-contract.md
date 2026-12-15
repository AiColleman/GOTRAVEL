# Contract: Entrega continua (GitHub Actions → ECR → SSM → EC2)

**Feature**: `015-aws-deployment` | **Consumidores**: `.github/workflows/deploy-aws.yml`, `deploy/ec2/deploy.sh`, Terraform `modules/cicd` y `modules/compute`

## 1. Disparadores del workflow `deploy-aws.yml`

| Evento | Condición | Acción |
|---|---|---|
| `workflow_run` de `DMGOTRAVEL CI` | `branches: [main]`, `conclusion == 'success'` | Build + deploy del SHA `github.event.workflow_run.head_sha` |
| `workflow_dispatch` | input `image_tag` (SHA existente en ECR), input `deploy_frontend` (bool, def. `false`) | *Rollback* / redeploy sin reconstruir imagen |

`concurrency: { group: deploy-production, cancel-in-progress: false }` — nunca dos despliegues simultáneos.
`environment: production` (permite reglas de protección y aprobación manual).
`permissions: { id-token: write, contents: read }`.

## 2. Variables de GitHub (no secretas, `Settings → Environments → production → Variables`)

| Variable | Ejemplo |
|---|---|
| `AWS_REGION` | `us-east-2` |
| `AWS_DEPLOY_ROLE_ARN` | `arn:aws:iam::<account>:role/dmgotravel-prod-gha-deploy` |
| `ECR_REPOSITORY` | `dmgotravel-api` |
| `FRONTEND_BUCKET` | `dmgotravel-prod-frontend-<account>` |
| `CLOUDFRONT_DISTRIBUTION_ID` | `E123ABC...` |
| `EC2_TARGET_TAG` | `dmgotravel-api` (valor del tag `Role`) |
| `PUBLIC_BASE_URL` | `https://dmgotravel.com` |

**No existen secretos de AWS en GitHub.** Si el frontend necesitara la clave pública de Culqi en build (`VITE_*`), se guarda como variable (es pública por naturaleza).

## 3. Pasos

```text
job deploy (ubuntu-latest, environment: production)
 1. checkout @ SHA
 2. configure-aws-credentials (role-to-assume = AWS_DEPLOY_ROLE_ARN, OIDC)
 3. amazon-ecr-login
 4. [si no es rollback] docker build -t $REGISTRY/$ECR_REPOSITORY:$SHA . && docker push
 5. [si no es rollback o deploy_frontend] cd frontend-peru-premium && npm ci && npm run build (VITE_API_BASE_URL vacío)
        aws s3 sync dist/assets s3://$FRONTEND_BUCKET/assets --cache-control "public,max-age=31536000,immutable"
        aws s3 sync dist s3://$FRONTEND_BUCKET --exclude "assets/*" --exclude index.html --cache-control "public,max-age=86400" --delete
        aws s3 cp dist/index.html s3://$FRONTEND_BUCKET/index.html --cache-control "no-cache,no-store,must-revalidate"
        aws cloudfront create-invalidation --distribution-id $CLOUDFRONT_DISTRIBUTION_ID --paths "/index.html" "/"
 6. aws ssm send-command --document-name AWS-RunShellScript
        --targets Key=tag:Role,Values=$EC2_TARGET_TAG
        --parameters commands=["/opt/dmgotravel/deploy.sh $SHA"]
        --cloud-watch-output-config CloudWatchOutputEnabled=true
    -> esperar (aws ssm wait command-executed / sondeo get-command-invocation, timeout 10 min)
    -> fallar el job si Status != Success
 7. smoke test: curl -fsS $PUBLIC_BASE_URL/health  y  curl -fsS $PUBLIC_BASE_URL/ | grep '<div id="root"'
 8. resumen en $GITHUB_STEP_SUMMARY (SHA, imagen, resultado)
```

> El orden (frontend antes que backend) es seguro porque los contratos `/api/v1` son retrocompatibles; si una versión rompe compatibilidad, desplegar primero el backend.

## 4. `deploy/ec2/deploy.sh <sha>` — contrato del script

| Entrada | `$1` = tag de imagen (SHA de 40 caracteres, validado con regex `^[0-9a-f]{7,40}$`) |
|---|---|
| Lee | `/opt/dmgotravel/config` (REGION, ACCOUNT_ID, ECR_REPOSITORY, SECRET_ID, LOG_GROUP, valores STATIC), `/opt/dmgotravel/current` (SHA desplegado) |
| Hace | 1) `aws ecr get-login-password \| docker login`; 2) `docker pull`; 3) genera `/run/dmgotravel/api.env` (`umask 077`) = STATIC + `aws secretsmanager get-secret-value \| jq -r 'to_entries[] \| "\(.key)=\(.value)"'`; 4) `docker rm -f dmgotravel-api`; 5) `docker run -d --name dmgotravel-api --restart unless-stopped -p 8080:8080 --env-file /run/dmgotravel/api.env --log-driver awslogs --log-opt awslogs-region=$REGION --log-opt awslogs-group=$LOG_GROUP --log-opt awslogs-stream=api-$SHA <image>`; 6) `shred -u` del env-file; 7) sondea `http://localhost:8080/health` cada 5 s hasta 120 s |
| Éxito | Escribe `$1` en `/opt/dmgotravel/current`; `docker image prune` conservando las 3 últimas; `exit 0` |
| Fallo | Vuelca las últimas 100 líneas de `docker logs`; relanza el SHA previo con el mismo procedimiento; `exit 1` |
| Idempotencia | Re-ejecutar con el SHA actual deja el sistema en el mismo estado |

## 5. IAM

### 5.1 OIDC provider

`token.actions.githubusercontent.com`, audiencia `sts.amazonaws.com`.

### 5.2 Rol `dmgotravel-prod-gha-deploy` — trust policy

```json
{
  "Effect": "Allow",
  "Principal": { "Federated": "arn:aws:iam::<account>:oidc-provider/token.actions.githubusercontent.com" },
  "Action": "sts:AssumeRoleWithWebIdentity",
  "Condition": {
    "StringEquals": {
      "token.actions.githubusercontent.com:aud": "sts.amazonaws.com",
      "token.actions.githubusercontent.com:sub": "repo:<org>/<repo>:environment:production"
    }
  }
}
```

### 5.3 Rol `dmgotravel-prod-gha-deploy` — permisos

| Sid | Acciones | Recurso |
|---|---|---|
| EcrAuth | `ecr:GetAuthorizationToken` | `*` |
| EcrPush | `ecr:BatchCheckLayerAvailability`, `ecr:InitiateLayerUpload`, `ecr:UploadLayerPart`, `ecr:CompleteLayerUpload`, `ecr:PutImage`, `ecr:BatchGetImage`, `ecr:DescribeImages` | repo `dmgotravel-api` |
| FrontendSync | `s3:ListBucket` | bucket frontend |
| FrontendObjects | `s3:PutObject`, `s3:DeleteObject`, `s3:GetObject` | `bucket frontend/*` |
| Invalidate | `cloudfront:CreateInvalidation`, `cloudfront:GetInvalidation` | ARN de la distribución |
| SsmSend | `ssm:SendCommand` | documento `arn:aws:ssm:us-east-2::document/AWS-RunShellScript` + instancias con `ssm:resourceTag/Role = dmgotravel-api` |
| SsmRead | `ssm:GetCommandInvocation`, `ssm:ListCommandInvocations` | `*` |

### 5.4 Rol de instancia `dmgotravel-prod-ec2-api`

| Sid / política | Acciones | Recurso |
|---|---|---|
| `AmazonSSMManagedInstanceCore` (gestionada) | agente SSM | — |
| EcrPull | `ecr:GetAuthorizationToken` (`*`), `ecr:BatchGetImage`, `ecr:GetDownloadUrlForLayer`, `ecr:BatchCheckLayerAvailability` | repo `dmgotravel-api` |
| Secret | `secretsmanager:GetSecretValue` | ARN de `dmgotravel/prod/api` |
| Kms | `kms:Decrypt` | clave del secreto (condición `kms:ViaService = secretsmanager.us-east-2.amazonaws.com`) |
| MediaList | `s3:ListBucket` (condición `s3:prefix = media/*`) | bucket multimedia |
| MediaObjects | `s3:GetObject`, `s3:PutObject`, `s3:DeleteObject` | `bucket multimedia/media/*` |
| Logs | `logs:CreateLogStream`, `logs:PutLogEvents`, `logs:DescribeLogStreams` | grupo `/dmgotravel/prod/api` y `/aws/ssm/*` |

## 6. Rollback

1. GitHub → Actions → *Deploy AWS* → *Run workflow* → `image_tag = <sha anterior>` (lista: `aws ecr describe-images --repository-name dmgotravel-api`).
2. Si hubo migraciones EF Core incompatibles: restaurar el *snapshot* RDS tomado antes del despliegue (ver `quickstart.md` §7) — las migraciones no se revierten automáticamente.
