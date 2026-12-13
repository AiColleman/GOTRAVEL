variable "secret_name" {
  description = "Nombre del secreto en AWS Secrets Manager"
  type        = string
  default     = "dmgotravel/prod/api"
}

variable "kms_key_arn" {
  description = "ARN de la clave KMS para cifrar el secreto"
  type        = string
}
