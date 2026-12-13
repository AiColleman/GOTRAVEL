#!/usr/bin/env bash
set -euo pipefail

dnf update -y
dnf install -y docker jq postgresql16

systemctl enable --now docker

mkdir -p /opt/dmgotravel /run/dmgotravel
chmod 700 /opt/dmgotravel /run/dmgotravel

cat > /opt/dmgotravel/config <<'EOF'
REGION="${aws_region}"
ACCOUNT_ID="${account_id}"
ECR_REPOSITORY="${ecr_repository}"
SECRET_ID="${secret_id}"
LOG_GROUP="${log_group}"
EOF
chmod 600 /opt/dmgotravel/config

cat > /opt/dmgotravel/api.static.env <<'EOF'
ASPNETCORE_ENVIRONMENT=Production
Database__AutoMigrateOnStartup=true
Jwt__Issuer=DMGoTravel.Api
Jwt__Audience=DMGoTravel.Client
Resend__FromEmail=${resend_from_email}
Resend__FrontendBaseUrl=${public_base_url}
GoogleOAuth__RedirectUri=${public_base_url}/acceso
GoogleOAuth__FrontendBaseUrl=${public_base_url}
Cors__AllowedOrigins__0=${public_base_url}
AuthCookies__SameSite=Lax
Media__Provider=S3
S3Media__BucketName=${media_bucket}
S3Media__Region=${aws_region}
S3Media__KeyPrefix=media/
Caching__Provider=Memory
Messaging__Provider=InProcess
AWS_REGION=${aws_region}
EOF
chmod 600 /opt/dmgotravel/api.static.env

echo "${deploy_script_b64}" | base64 -d > /opt/dmgotravel/deploy.sh
chmod 700 /opt/dmgotravel/deploy.sh
