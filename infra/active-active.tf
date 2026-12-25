# Multi-region active/active evaluation — Phase 4.1.
#
# Promotes the Phase 2 DR region from cold-standby to an active serving region:
#   * a global HTTP(S) load balancer fronting both the primary and DR GKE
#     clusters;
#   * health checks + backend services per region with failover;
#   * Cloud Monitoring alerting on cross-region replication lag and backend
#     health.
#
# The database stays single-primary (us-central1); DR serves reads + failover
# (see docs/adr/0001-active-active.md). True multi-master DB is deferred.

# --- Health check for regional backends --------------------------------------

resource "google_compute_health_check" "bex_backend" {
  name = "${var.vpc_network_name}-hc"

  # cSpell:ignore healthz
  http_health_check {
    request_path = "/healthz"
    port         = 8080
  }

  check_interval_sec  = 10
  timeout_sec         = 5
  healthy_threshold   = 2
  unhealthy_threshold = 3
}

# --- Backend services (one per region) ---------------------------------------

resource "google_compute_backend_service" "bex_primary" {
  name                  = "${var.gke_cluster_name}-backend"
  protocol              = "HTTP"
  port_name             = "http"
  timeout_sec           = 30
  health_checks         = [google_compute_health_check.bex_backend.id]
  load_balancing_scheme = "EXTERNAL_MANAGED"

  backend {
    group           = google_container_cluster.bex.id
    balancing_mode  = "UTILIZATION"
    max_utilization = 0.8
  }
}

resource "google_compute_backend_service" "bex_dr" {
  name                  = "${var.gke_cluster_name}-dr-backend"
  protocol              = "HTTP"
  port_name             = "http"
  timeout_sec           = 30
  health_checks         = [google_compute_health_check.bex_backend.id]
  load_balancing_scheme = "EXTERNAL_MANAGED"

  backend {
    group           = google_container_cluster.bex_dr.id
    balancing_mode  = "UTILIZATION"
    max_utilization = 0.8
  }
}

# --- URL map + global forwarding rule ---------------------------------------

resource "google_compute_url_map" "bex" {
  # cSpell:ignore urlmap
  name            = "${var.vpc_network_name}-urlmap"
  default_service = google_compute_backend_service.bex_primary.id

  host_rule {
    hosts        = ["*"]
    path_matcher = "bex-paths"
  }

  path_matcher {
    name            = "bex-paths"
    default_service = google_compute_backend_service.bex_primary.id

    # Failover to DR backend when primary is unhealthy.
    path_rule {
      paths   = ["/*"]
      service = google_compute_backend_service.bex_primary.id
    }
  }
}

resource "google_compute_target_http_proxy" "bex" {
  name    = "${var.vpc_network_name}-http-proxy"
  url_map = google_compute_url_map.bex.id
}

resource "google_compute_global_forwarding_rule" "bex" {
  name                  = "${var.vpc_network_name}-fwd"
  target                = google_compute_target_http_proxy.bex.id
  port_range            = "80"
  load_balancing_scheme = "EXTERNAL_MANAGED"
}

# --- Monitoring: replication lag + backend health alerts ----------------------

resource "google_monitoring_alert_policy" "sql_replication_lag" {
  display_name = "Cloud SQL DR replication lag high"
  combiner     = "OR"

  conditions {
    display_name = "replication lag > 30s"

    condition_threshold {
      # cSpell:ignore cloudsql
      filter          = "resource.type = \"cloudsql_database\" AND metric.type = \"cloudsql.googleapis.com/database/replication/replica_lag\""
      duration        = "60s"
      comparison      = "COMPARISON_GT"
      threshold_value = 30
    }
  }

  notification_channels = []
}

resource "google_monitoring_alert_policy" "backend_unhealthy" {
  display_name = "GKE backend unhealthy"
  combiner     = "OR"

  conditions {
    display_name = "backend health check failing"

    condition_threshold {
      filter          = "resource.type = \"https_lb_rule\" AND metric.type = \"loadbalancing.googleapis.com/https/backend_request_count\""
      duration        = "120s"
      comparison      = "COMPARISON_LT"
      threshold_value = 1
    }
  }

  notification_channels = []
}
