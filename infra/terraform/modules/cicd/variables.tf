variable "name_prefix" {
  type = string
}

variable "aws_region" {
  type = string
}

variable "account_id" {
  type = string
}

variable "github_repository" {
  description = "Repositorio GitHub en formato org/repo (ej. mi-org/DMGOTRAVEL-AWS). Vacío omite creación del rol OIDC."
  type        = string
  default     = ""
}

variable "github_environment" {
  description = "Nombre del GitHub Environment autorizado en el claim sub"
  type        = string
  default     = "production"
}

variable "create_github_oidc_provider" {
  description = "Crear el proveedor OIDC de GitHub en IAM (poner false si ya existe en la cuenta)"
  type        = bool
  default     = true
}

variable "ecr_repository_arn" {
  type = string
}

variable "frontend_bucket_arn" {
  type = string
}

variable "cloudfront_distribution_arn" {
  type = string
}

variable "ec2_role_tag_value" {
  type    = string
  default = "dmgotravel-api"
}
