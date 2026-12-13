output "ec2_instance_id" {
  value = aws_instance.api.id
}

output "ec2_private_ip" {
  value = aws_instance.api.private_ip
}

output "ec2_role_arn" {
  value = aws_iam_role.ec2.arn
}

output "alb_arn" {
  value = aws_lb.api.arn
}

output "alb_arn_suffix" {
  value = aws_lb.api.arn_suffix
}

output "alb_dns_name" {
  value = aws_lb.api.dns_name
}

output "alb_zone_id" {
  value = aws_lb.api.zone_id
}

output "target_group_arn_suffix" {
  value = aws_lb_target_group.api.arn_suffix
}
