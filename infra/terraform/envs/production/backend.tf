# Inicializar pasando el bucket y región creados por infra/terraform/bootstrap:
#   terraform init -backend-config="bucket=dmgotravel-tfstate-<ACCOUNT_ID>" -backend-config="region=us-east-2"
terraform {
  backend "s3" {
    key          = "production/terraform.tfstate"
    encrypt      = true
    use_lockfile = true
  }
}
