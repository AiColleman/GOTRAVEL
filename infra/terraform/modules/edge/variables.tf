variable "name_prefix" {
  type = string
}

variable "enable_custom_domain" {
  type    = bool
  default = false
}

variable "domain_name" {
  description = "Dominio raíz (ej. dmgotravel.com). Requerido solo si enable_custom_domain = true"
  type        = string
  default     = ""
}

variable "frontend_bucket_id" {
  type = string
}

variable "frontend_bucket_arn" {
  type = string
}

variable "frontend_bucket_regional_domain_name" {
  type = string
}

variable "alb_dns_name" {
  type = string
}

variable "alb_zone_id" {
  type = string
}

variable "origin_verify_secret" {
  type      = string
  sensitive = true
}

variable "spa_rewrite_js_path" {
  type = string
}

variable "www_redirect_js_path" {
  type = string
}

variable "waf_count_mode" {
  description = "Si es true, todas las reglas WAF corren en modo Count (recomendado la primera semana); false activa Block"
  type        = bool
  default     = true
}

variable "route53_zone_id" {
  description = "ID de la zona Route 53 (solo cuando enable_custom_domain = true)"
  type        = string
  default     = ""
}

variable "cloudfront_certificate_arn" {
  description = "ARN del certificado ACM en us-east-1 (solo cuando enable_custom_domain = true)"
  type        = string
  default     = ""
}
