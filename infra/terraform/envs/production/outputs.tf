output "rds_endpoint" {
  value = module.data.rds_endpoint
}

output "rds_master_user_secret_arn" {
  value = module.data.rds_master_user_secret_arn
}

output "media_bucket" {
  value = module.storage.media_bucket_id
}

output "frontend_bucket" {
  value = module.storage.frontend_bucket_id
}

output "ecr_repository_url" {
  value = module.storage.ecr_repository_url
}

output "cloudfront_distribution_id" {
  value = module.edge.cloudfront_distribution_id
}

output "cloudfront_domain" {
  value = module.edge.cloudfront_domain_name
}

output "public_url" {
  value = var.enable_custom_domain ? "https://${var.domain_name}" : "https://${module.edge.cloudfront_domain_name}"
}

output "ec2_instance_id" {
  value = module.compute.ec2_instance_id
}

output "app_secret_arn" {
  value = module.secrets.secret_arn
}

output "app_secret_name" {
  value = module.secrets.secret_name
}

output "gha_deploy_role_arn" {
  value = module.cicd.gha_deploy_role_arn
}

output "route53_name_servers" {
  value = try(aws_route53_zone.main[0].name_servers, [])
}
