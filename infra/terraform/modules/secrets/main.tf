# Terraform solo crea el contenedor del secreto (sin valores).
# Los valores reales se cargan fuera de Git vía AWS CLI:
#   aws secretsmanager put-secret-value --secret-id dmgotravel/prod/api --secret-string file://api-secret.json
resource "aws_secretsmanager_secret" "api" {
  name                    = var.secret_name
  description             = "Secretos de ejecución del monolito DMGoTravel API"
  kms_key_id              = var.kms_key_arn
  recovery_window_in_days = 7
}
