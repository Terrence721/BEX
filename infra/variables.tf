variable "project_id" {
  description = "GCP project to provision into."
  type        = string

  validation {
    condition     = can(regex("^[a-z0-9-]+$", var.project_id))
    error_message = "project_id must be non-empty and use only a-z, 0-9, or hyphens."
  }
}

variable "region" {
  description = "Primary GCP region for all resources (Phase 1 = single region)."
  type        = string
  default     = "us-central1"
}

# Zones the GKE cluster spreads across within var.region.
variable "zones" {
  description = "Availability zones for the GKE cluster node pool."
  type        = list(string)
  default     = ["us-central1-a", "us-central1-c"]
}

# Private-cluster networking. All workloads stay off the public internet — no
# node public IPs, no Cloud SQL public IP; VPC-only ingress per the design doc.
variable "vpc_network_name" {
  description = "Name of the VPC network (created by this module's network file)."
  type        = string
  default     = "bex-network"
}

variable "vpc_subnetwork_cidr" {
  description = "CIDR for the regional subnet hosting the GKE cluster."
  type        = string
  default     = "10.4.0.0/18"
}

# GKE
variable "gke_cluster_name" {
  description = "Name of the GKE cluster."
  type        = string
  default     = "bex-cluster"
}

# GKE blocks `terraform destroy` while this is true (the default). Set false in
# a tfvars file to actually destroy the cluster.
variable "gke_deletion_protection" {
  description = "When true, the GKE cluster cannot be destroyed without override."
  type        = bool
  default     = true
}

# Cloud SQL
variable "sql_instance_name" {
  description = "Cloud SQL instance name (lowercase, hyphens)."
  type        = string
  default     = "bex-sql"
}

# One instance per bounded context; Strategy Engine's schema/migrations live here.
variable "sql_database_name" {
  description = "Database name on the Cloud SQL instance (e.g. the BEX schema)."
  type        = string
  default     = "BEX"
}

variable "sql_tier" {
  description = "Cloud SQL machine tier for the Strategy Engine instance."
  type        = string
  default     = "db-custom-2-8192"
}

# The engine's SQL Server is versioned against SQL Server 2022 in CI/dev; pin it.
variable "sql_server_version" {
  description = "Cloud SQL SQL Server engine version."
  type        = string
  default     = "SQLSERVER_2022_STANDARD"
}

# A local user for dev/migration runs; production secrets come from Secret
# Manager (Phase 1 item #13) and are injected, not stored in this state.
variable "sql_user" {
  description = "Cloud SQL database user created for the app/migrations."
  type        = string
  default     = "bex_app"
}

# Sensitive: Cloud SQL password. Fill in locally (terraform.tfvars is
# git-ignored); it lands in state — rotate / move to Secret Manager in item #13.
variable "sql_user_password" {
  description = "Password for the app/migration Cloud SQL user."
  type        = string
  sensitive   = true
}

# DR region variables (Phase 2) — not applied in Phase 1 us-central1-only deployments.
# When Phase 2 is ready, uncomment the block below and override dr_region/dr_zones
# dr_vpc_subnetwork_cidr in a tfvars file.
#
# variable "dr_region" {
#   description = "Disaster-recovery GCP region for the replica cluster + Cloud SQL read replica."
#   type        = string
#   default     = "us-east1"
# }
#
# variable "dr_zones" {
#   description = "Availability zones for the DR GKE cluster node pool."
#   type        = list(string)
#   default     = ["us-east1-b", "us-east1-c"]
# }
#
# variable "dr_vpc_subnetwork_cidr" {
#   description = "CIDR for the DR regional subnet hosting the DR GKE cluster."
#   type        = string
#   default     = "10.5.0.0/18"
# }