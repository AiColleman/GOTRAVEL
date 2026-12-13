#!/usr/bin/env bash
set -euo pipefail

SHA="${1:-}"
if [[ ! "$SHA" =~ ^[0-9a-f]{7,40}$ ]]; then
  echo "ERROR: Uso: $0 <git-sha> (7 a 40 caracteres hexadecimales)" >&2
  exit 2
fi

source /opt/dmgotravel/config

REGISTRY="${ACCOUNT_ID}.dkr.ecr.${REGION}.amazonaws.com"
IMAGE="${REGISTRY}/${ECR_REPOSITORY}:${SHA}"
CONTAINER_NAME="dmgotravel-api"
ENV_FILE="/run/dmgotravel/api.env"
CURRENT_FILE="/opt/dmgotravel/current"
PREV_SHA=""
if [[ -f "$CURRENT_FILE" ]]; then
  PREV_SHA="$(cat "$CURRENT_FILE")"
fi

cleanup_env() {
  if [[ -f "$ENV_FILE" ]]; then
    shred -u "$ENV_FILE" 2>/dev/null || rm -f "$ENV_FILE"
  fi
}
trap cleanup_env EXIT

build_env_file() {
  mkdir -p /run/dmgotravel
  chmod 700 /run/dmgotravel
  (
    umask 077
    cat /opt/dmgotravel/api.static.env > "$ENV_FILE"
    echo "" >> "$ENV_FILE"
    aws secretsmanager get-secret-value \
      --region "$REGION" \
      --secret-id "$SECRET_ID" \
      --query SecretString \
      --output text \
      | jq -r 'to_entries[] | "\(.key)=\(.value)"' >> "$ENV_FILE"
  )
}

start_container() {
  local target_sha="$1"
  local target_image="${REGISTRY}/${ECR_REPOSITORY}:${target_sha}"

  build_env_file

  docker rm -f "$CONTAINER_NAME" >/dev/null 2>&1 || true

  docker run -d \
    --name "$CONTAINER_NAME" \
    --restart unless-stopped \
    -p 8080:8080 \
    --env-file "$ENV_FILE" \
    --log-driver awslogs \
    --log-opt "awslogs-region=$REGION" \
    --log-opt "awslogs-group=$LOG_GROUP" \
    --log-opt "awslogs-stream=api-$target_sha" \
    --log-opt "awslogs-create-group=true" \
    "$target_image"

  cleanup_env
}

wait_healthy() {
  local deadline=$((SECONDS + 120))
  while (( SECONDS < deadline )); do
    if curl -fsS http://localhost:8080/health >/dev/null 2>&1; then
      return 0
    fi
    sleep 5
  done
  return 1
}

echo "[deploy] Autenticando contra ECR en $REGION..."
aws ecr get-login-password --region "$REGION" \
  | docker login --username AWS --password-stdin "$REGISTRY"

echo "[deploy] Descargando imagen $IMAGE..."
docker pull "$IMAGE"

echo "[deploy] Iniciando contenedor $CONTAINER_NAME con SHA $SHA..."
start_container "$SHA"

echo "[deploy] Verificando /health (máx 120s)..."
if wait_healthy; then
  echo "$SHA" > "$CURRENT_FILE"
  echo "[deploy] Saludable. Limpiando imágenes antiguas (conservando las 3 últimas)..."
  mapfile -t old_images < <(
    docker images "${REGISTRY}/${ECR_REPOSITORY}" --format '{{.ID}} {{.CreatedAt}}' \
      | sort -rk2 \
      | awk '{print $1}' \
      | awk '!seen[$0]++' \
      | tail -n +4
  )
  if (( ${#old_images[@]} > 0 )); then
    docker rmi "${old_images[@]}" >/dev/null 2>&1 || true
  fi
  echo "[deploy] Despliegue completado con éxito: $SHA"
  exit 0
fi

echo "[deploy] ERROR: /health no respondió 200 en 120s. Últimas 100 líneas de log:" >&2
docker logs --tail 100 "$CONTAINER_NAME" >&2 || true

if [[ -n "$PREV_SHA" && "$PREV_SHA" != "$SHA" ]]; then
  echo "[deploy] Ejecutando rollback automático hacia $PREV_SHA..." >&2
  start_container "$PREV_SHA"
  if wait_healthy; then
    echo "[deploy] Rollback completado hacia $PREV_SHA." >&2
  else
    echo "[deploy] CRÍTICO: el rollback hacia $PREV_SHA también falló en /health." >&2
  fi
fi

exit 1
