variable "name_prefix" {
  description = "Prefijo estándar para los recursos (ej. dmgotravel-prod)"
  type        = string
}

variable "vpc_cidr" {
  description = "Bloque CIDR de la VPC"
  type        = string
  default     = "10.20.0.0/16"
}

variable "enable_custom_domain" {
  description = "Si es true, el ALB escucha en 443 con ACM; si es false (solo CloudFront), escucha en 80 desde el prefix list de CloudFront"
  type        = bool
  default     = false
}
