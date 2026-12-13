variable "name_prefix" {
  type = string
}

variable "log_group_name" {
  type    = string
  default = "/dmgotravel/prod/api"
}

variable "log_retention_days" {
  type    = number
  default = 30
}

variable "alarm_email" {
  description = "Correo electrónico para recibir alarmas CloudWatch vía SNS (vacío para omitir suscripción)"
  type        = string
  default     = ""
}

variable "alb_arn_suffix" {
  type = string
}

variable "target_group_arn_suffix" {
  type = string
}

variable "ec2_instance_id" {
  type = string
}

variable "rds_instance_id" {
  type = string
}
