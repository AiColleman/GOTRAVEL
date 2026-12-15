variable "name_prefix" {
  type = string
}

variable "aws_region" {
  type = string
}

variable "account_id" {
  type = string
}

variable "vpc_id" {
  type = string
}

variable "public_subnet_ids" {
  type = list(string)
}

variable "app_subnet_ids" {
  type = list(string)
}

variable "alb_security_group_id" {
  type = string
}

variable "ec2_security_group_id" {
  type = string
}

variable "instance_type" {
  type    = string
  default = "t3.small"
}

variable "kms_key_arn" {
  type = string
}

variable "app_secret_arn" {
  type = string
}

variable "app_secret_name" {
  type = string
}

variable "ecr_repository_name" {
  type = string
}

variable "ecr_repository_arn" {
  type = string
}

variable "media_bucket_id" {
  type = string
}

variable "media_bucket_arn" {
  type = string
}

variable "log_group_name" {
  type = string
}

variable "origin_verify_secret" {
  type      = string
  sensitive = true
}

variable "enable_custom_domain" {
  type    = bool
  default = false
}

variable "origin_api_certificate_arn" {
  description = "ARN del certificado ACM en la región operativa (us-east-2) para origin-api.<dominio> (requerido solo si enable_custom_domain = true)"
  type        = string
  default     = ""
}

variable "public_base_url" {
  description = "URL pública base (ej. https://dmgotravel.com o https://<dist>.cloudfront.net)"
  type        = string
}

variable "resend_from_email" {
  type    = string
  default = "DM GO TRAVEL <notificaciones@dmgotravel.com>"
}

variable "alb_deletion_protection" {
  type    = bool
  default = false
}

variable "user_data_path" {
  type = string
}

variable "deploy_script_path" {
  type = string
}
