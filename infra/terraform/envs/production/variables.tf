variable "aws_region" {
  type    = string
  default = "sa-east-1"
}

variable "environment" {
  type    = string
  default = "prod"
}

variable "vpc_cidr" {
  type    = string
  default = "10.20.0.0/16"
}

variable "enable_custom_domain" {
  description = "false = despliegue inicial solo con dominio CloudFront (*.cloudfront.net); true = Route 53 + ACM + dominio propio"
  type        = bool
  default     = false
}

variable "domain_name" {
  description = "Dominio raíz (solo requerido si enable_custom_domain = true)"
  type        = string
  default     = ""
}

variable "public_base_url_override" {
  description = "URL pública base para CORS/OAuth/Resend en EC2 cuando enable_custom_domain = false (ej. https://dxxxx.cloudfront.net tras primer apply)"
  type        = string
  default     = ""
}

variable "resend_from_email" {
  type    = string
  default = "DM GO TRAVEL <notificaciones@dmgotravel.com>"
}

variable "instance_type" {
  type    = string
  default = "t3.small"
}

variable "db_instance_class" {
  type    = string
  default = "db.t4g.micro"
}

variable "db_engine_version" {
  type    = string
  default = "16.16"
}

variable "db_backup_retention_period" {
  type    = number
  default = 7
}

variable "db_deletion_protection" {
  type    = bool
  default = true
}

variable "db_skip_final_snapshot" {
  type    = bool
  default = false
}

variable "alb_deletion_protection" {
  type    = bool
  default = false
}

variable "waf_count_mode" {
  description = "true = reglas WAF en modo Count (primera semana); false = modo Block"
  type        = bool
  default     = true
}

variable "alarm_email" {
  description = "Correo electrónico para recibir alertas CloudWatch SNS"
  type        = string
  default     = ""
}

variable "github_repository" {
  description = "Repositorio GitHub en formato org/repo para OIDC de GitHub Actions (ej. usuario/DMGOTRAVEL-AWS)"
  type        = string
  default     = ""
}

variable "create_github_oidc_provider" {
  description = "true si la cuenta AWS aún no tiene el proveedor OIDC de GitHub"
  type        = bool
  default     = true
}
