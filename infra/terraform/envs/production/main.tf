data "aws_caller_identity" "current" {}

locals {
  account_id     = data.aws_caller_identity.current.account_id
  name_prefix    = "dmgotravel-${var.environment}"
  log_group_name = "/dmgotravel/${var.environment}/api"

  public_base_url = var.enable_custom_domain ? "https://${var.domain_name}" : (
    var.public_base_url_override != "" ? var.public_base_url_override : "https://placeholder.cloudfront.net"
  )
}

# Secreto compartido entre CloudFront y ALB (X-Origin-Verify)
resource "random_password" "origin_verify" {
  length  = 40
  special = false
}

# -----------------------------------------------------------------------------
# Recursos DNS/ACM opcionales (solo cuando enable_custom_domain = true)
# -----------------------------------------------------------------------------
resource "aws_route53_zone" "main" {
  count = var.enable_custom_domain ? 1 : 0

  name = var.domain_name
}

resource "aws_acm_certificate" "cloudfront" {
  count    = var.enable_custom_domain ? 1 : 0
  provider = aws.us_east_1

  domain_name               = var.domain_name
  subject_alternative_names = ["www.${var.domain_name}"]
  validation_method         = "DNS"

  lifecycle {
    create_before_destroy = true
  }
}

resource "aws_route53_record" "cloudfront_cert_validation" {
  for_each = var.enable_custom_domain ? {
    for dvo in aws_acm_certificate.cloudfront[0].domain_validation_options : dvo.domain_name => {
      name   = dvo.resource_record_name
      record = dvo.resource_record_value
      type   = dvo.resource_record_type
    }
  } : {}

  allow_overwrite = true
  name            = each.value.name
  records         = [each.value.record]
  ttl             = 60
  type            = each.value.type
  zone_id         = aws_route53_zone.main[0].zone_id
}

resource "aws_acm_certificate_validation" "cloudfront" {
  count    = var.enable_custom_domain ? 1 : 0
  provider = aws.us_east_1

  certificate_arn         = aws_acm_certificate.cloudfront[0].arn
  validation_record_fqdns = [for record in aws_route53_record.cloudfront_cert_validation : record.fqdn]
}

resource "aws_acm_certificate" "alb_origin" {
  count = var.enable_custom_domain ? 1 : 0

  domain_name       = "origin-api.${var.domain_name}"
  validation_method = "DNS"

  lifecycle {
    create_before_destroy = true
  }
}

resource "aws_route53_record" "alb_origin_cert_validation" {
  for_each = var.enable_custom_domain ? {
    for dvo in aws_acm_certificate.alb_origin[0].domain_validation_options : dvo.domain_name => {
      name   = dvo.resource_record_name
      record = dvo.resource_record_value
      type   = dvo.resource_record_type
    }
  } : {}

  allow_overwrite = true
  name            = each.value.name
  records         = [each.value.record]
  ttl             = 60
  type            = each.value.type
  zone_id         = aws_route53_zone.main[0].zone_id
}

resource "aws_acm_certificate_validation" "alb_origin" {
  count = var.enable_custom_domain ? 1 : 0

  certificate_arn         = aws_acm_certificate.alb_origin[0].arn
  validation_record_fqdns = [for record in aws_route53_record.alb_origin_cert_validation : record.fqdn]
}

# -----------------------------------------------------------------------------
# Módulos principales
# -----------------------------------------------------------------------------
module "network" {
  source = "../../modules/network"

  name_prefix          = local.name_prefix
  vpc_cidr             = var.vpc_cidr
  enable_custom_domain = var.enable_custom_domain
}

module "data" {
  source = "../../modules/data"

  name_prefix             = local.name_prefix
  data_subnet_ids         = module.network.data_subnet_ids
  rds_security_group_id   = module.network.rds_security_group_id
  db_instance_class       = var.db_instance_class
  db_engine_version       = var.db_engine_version
  backup_retention_period = var.db_backup_retention_period
  deletion_protection     = var.db_deletion_protection
  skip_final_snapshot     = var.db_skip_final_snapshot
}

module "secrets" {
  source = "../../modules/secrets"

  secret_name = "dmgotravel/${var.environment}/api"
  kms_key_arn = module.data.kms_key_arn
}

module "storage" {
  source = "../../modules/storage"

  name_prefix         = local.name_prefix
  account_id          = local.account_id
  ecr_repository_name = "dmgotravel-api"
}

module "compute" {
  source = "../../modules/compute"

  name_prefix                = local.name_prefix
  aws_region                 = var.aws_region
  account_id                 = local.account_id
  vpc_id                     = module.network.vpc_id
  public_subnet_ids          = module.network.public_subnet_ids
  app_subnet_ids             = module.network.app_subnet_ids
  alb_security_group_id      = module.network.alb_security_group_id
  ec2_security_group_id      = module.network.ec2_security_group_id
  instance_type              = var.instance_type
  kms_key_arn                = module.data.kms_key_arn
  app_secret_arn             = module.secrets.secret_arn
  app_secret_name            = module.secrets.secret_name
  ecr_repository_name        = module.storage.ecr_repository_name
  ecr_repository_arn         = module.storage.ecr_repository_arn
  media_bucket_id            = module.storage.media_bucket_id
  media_bucket_arn           = module.storage.media_bucket_arn
  log_group_name             = local.log_group_name
  origin_verify_secret       = random_password.origin_verify.result
  enable_custom_domain       = var.enable_custom_domain
  origin_api_certificate_arn = var.enable_custom_domain ? aws_acm_certificate_validation.alb_origin[0].certificate_arn : ""
  public_base_url            = local.public_base_url
  resend_from_email          = var.resend_from_email
  alb_deletion_protection    = var.alb_deletion_protection
  user_data_path             = "${path.module}/../../../../deploy/ec2/user-data.sh"
  deploy_script_path         = "${path.module}/../../../../deploy/ec2/deploy.sh"
}

module "edge" {
  source = "../../modules/edge"

  providers = {
    aws           = aws
    aws.us_east_1 = aws.us_east_1
  }

  name_prefix                          = local.name_prefix
  enable_custom_domain                 = var.enable_custom_domain
  domain_name                          = var.domain_name
  frontend_bucket_id                   = module.storage.frontend_bucket_id
  frontend_bucket_arn                  = module.storage.frontend_bucket_arn
  frontend_bucket_regional_domain_name = module.storage.frontend_bucket_regional_domain_name
  alb_dns_name                         = module.compute.alb_dns_name
  alb_zone_id                          = module.compute.alb_zone_id
  origin_verify_secret                 = random_password.origin_verify.result
  spa_rewrite_js_path                  = "${path.module}/../../cloudfront-functions/spa-rewrite.js"
  www_redirect_js_path                 = "${path.module}/../../cloudfront-functions/www-redirect.js"
  waf_count_mode                       = var.waf_count_mode
  route53_zone_id                      = var.enable_custom_domain ? aws_route53_zone.main[0].zone_id : ""
  cloudfront_certificate_arn           = var.enable_custom_domain ? aws_acm_certificate_validation.cloudfront[0].certificate_arn : ""
}

module "cicd" {
  source = "../../modules/cicd"

  name_prefix                 = local.name_prefix
  aws_region                  = var.aws_region
  account_id                  = local.account_id
  github_repository           = var.github_repository
  github_environment          = "production"
  create_github_oidc_provider = var.create_github_oidc_provider
  ecr_repository_arn          = module.storage.ecr_repository_arn
  frontend_bucket_arn         = module.storage.frontend_bucket_arn
  cloudfront_distribution_arn = module.edge.cloudfront_distribution_arn
}

module "observability" {
  source = "../../modules/observability"

  name_prefix             = local.name_prefix
  log_group_name          = local.log_group_name
  alarm_email             = var.alarm_email
  alb_arn_suffix          = module.compute.alb_arn_suffix
  target_group_arn_suffix = module.compute.target_group_arn_suffix
  ec2_instance_id         = module.compute.ec2_instance_id
  rds_instance_id         = module.data.rds_instance_id
}
