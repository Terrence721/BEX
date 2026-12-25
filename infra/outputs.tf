# Consumed by item #13's pipeline and by local dev tooling.

output "gke_cluster_name" {
  description = "GKE cluster name (kubectl context target)."
  value       = google_container_cluster.bex.name
}

output "gke_cluster_endpoint" {
  description = "Private endpoint of the GKE control plane (VPC-only)."
  value       = google_container_cluster.bex.endpoint
}

output "vpc_network_name" {
  description = "VPC network name."
  value       = google_compute_network.bex.name
}

output "sql_instance_name" {
  description = "Cloud SQL instance name."
  value       = google_sql_database_instance.bex.name
}

output "sql_database_name" {
  description = "Database name on the Cloud SQL instance."
  value       = google_sql_database.bex.name
}

output "sql_private_ip" {
  description = "Private IP of the Cloud SQL instance (VPC-only, no public IP)."
  value       = google_sql_database_instance.bex.private_ip_address
}

output "sql_user" {
  description = "Cloud SQL app/migration user."
  value       = google_sql_user.bex_app.name
}

output "dr_gke_cluster_name" {
  description = "DR GKE cluster name (kubectl context target)."
  value       = google_container_cluster.bex_dr.name
}

output "dr_gke_cluster_endpoint" {
  description = "Private endpoint of the DR GKE control plane (VPC-only)."
  value       = google_container_cluster.bex_dr.endpoint
}

output "dr_sql_instance_name" {
  description = "DR Cloud SQL read-replica instance name."
  value       = google_sql_database_instance.bex_replica.name
}

output "dr_sql_private_ip" {
  description = "Private IP of the DR Cloud SQL read replica (VPC-only)."
  value       = google_sql_database_instance.bex_replica.private_ip_address
}

output "dr_region" {
  description = "Disaster-recovery region."
  value       = var.dr_region
}

# cSpell:ignore pubsub

output "trade_events_topic" {
  description = "Pub/Sub topic the OMS publishes trade events into (Phase 6.3)."
  value       = google_pubsub_topic.bex_trade_events.name
}

# cSpell:ignore bigquery

output "analytics_dataset" {
  description = "BigQuery dataset receiving streamed trade events (Phase 6.3)."
  value       = google_bigquery_dataset.bex_analytics.dataset_id
}

# cSpell:ignore pubsub

output "tca_events_topic" {
  description = "Pub/Sub topic the Analytics service publishes TCA events into (Phase 6.4)."
  value       = google_pubsub_topic.bex_tca_events.name
}
