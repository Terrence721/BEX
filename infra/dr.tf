# Disaster-recovery (DR) region — Phase 2 item "DR region".
#
# Adds a second GCP region on top of the Phase 1 single-region base:
#   * a regional subnet in the *same* VPC (VPCs span regions, so no VPC
#     peering is required — the DR workloads reach the primary over private IPs);
#   * a private GKE cluster in the DR region for failover workloads;
#   * a Cloud SQL read replica of the primary SQL Server instance, in the DR
#     region, for read traffic + promotion on failover.
#
# The primary resources (network, primary cluster, primary SQL instance) live
# in network.tf / gke.tf / sql.tf and are untouched by this file.

# --- DR region resources are intentionally omitted in Phase 1 —
# DR infra is a Phase 2 item ("us-central1 only, no DR region yet").
# When Phase 2 is ready, uncomment this section to provision:
#   * a DR regional subnet in the same VPC
#   * a private GKE cluster in the DR region for failover workloads
#   * a Cloud SQL read replica of the primary SQL Server instance, in the DR
#     region, for read traffic + promotion on failover.

# --- DR subnet (same VPC, different region) ----------------------------------
#
# resource "google_compute_subnetwork" "bex_dr" {
#   name          = "${var.vpc_network_name}-${var.dr_region}"
#   region        = var.dr_region
#   network       = google_compute_network.bex.id
#   ip_cidr_range = var.dr_vpc_subnetwork_cidr
#
#   private_ip_google_access = true
# }
#
# --- DR GKE cluster ----------------------------------------------------------
#
# resource "google_container_cluster" "bex_dr" {
#   name                = "${var.gke_cluster_name}-dr"
#   location            = var.dr_region
#   deletion_protection = var.gke_deletion_protection
#
#   private_cluster_config {
#     enable_private_endpoint = true
#     enable_private_nodes    = true
#   }
#
#   ip_allocation_policy {}
#
#   cluster_autoscaling {
#     enabled             = true
#     autoscaling_profile = "BALANCED"
#   }
#
#   node_locations     = var.dr_zones
#   initial_node_count = 2
#
#   release_channel {
#     channel = "RAPID"
#   }
#   min_master_version = "1.31"
#
#   network    = google_compute_network.bex.id
#   subnetwork = google_compute_subnetwork.bex_dr.id
# }
#
# --- Cloud SQL read replica in DR region --------------------------------------
#
# resource "google_sql_database_instance" "bex_replica" {
#   name                 = "${var.sql_instance_name}-dr-replica"
#   region               = var.dr_region
#   master_instance_name = google_sql_database_instance.bex.name
#   database_version     = var.sql_server_version
#   deletion_protection   = true
#
#   replica_configuration {
#     failover_target = true
#   }
#
#   settings {
#     tier              = var.sql_tier
#     availability_type = "ZONAL"
#
#     ip_configuration {
#       ipv4_enabled    = false
#       private_network = google_compute_network.bex.id
#     }
#
#     backup_configuration {
#       enabled = false
#     }
#
#     maintenance_window {
#       day  = 7
#       hour = 4
#     }
#   }
#
#   depends_on = [google_sql_database_instance.bex]
# }