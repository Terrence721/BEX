# Cloud SQL (SQL Server 2022) — the engine's database. One instance per
# bounded context per the design doc; today that's just Strategy Engine.
# No public IP: the GKE cluster reaches it over VPC-only IPs.
# cspell:ignore subnetworks

resource "google_sql_database_instance" "bex" {
  name                = var.sql_instance_name
  region              = var.region
  deletion_protection = true
  database_version    = var.sql_server_version

  settings {
    tier              = var.sql_tier
    availability_type = "REGIONAL"

    # Private IP only — no public endpoint.
    ip_configuration {
      ipv4_enabled    = false
      private_network = google_compute_network.bex.id
    }

    backup_configuration {
      enabled                        = true
      point_in_time_recovery_enabled = true
      binary_log_enabled             = true
      location                       = var.region
    }

    maintenance_window {
      day  = 7 # Sunday
      hour = 4
    }
  }
}

# The engine schema created by item #10's migrations.
resource "google_sql_database" "bex" {
  name     = var.sql_database_name
  instance = google_sql_database_instance.bex.name
}

# App / migration user. Password set once from a local (git-ignored) tfvars;
# item #13 moves it to Secret Manager. host "%" = reachable from any VPC host.

resource "google_sql_user" "bex_app" {
  name     = var.sql_user
  instance = google_sql_database_instance.bex.name
  host     = "%"
  password = var.sql_user_password
}
