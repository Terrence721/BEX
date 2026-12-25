# GKE cluster (standard, not Autopilot) — a single multi-zone default pool in
# var.region. Private cluster: the control plane has no public endpoint, and
# node egress goes through the VPC (NAT / Cloud Armor are item #13), so no
# service gets a public IP by default.

resource "google_container_cluster" "bex" {
  name                = var.gke_cluster_name
  location            = var.region
  deletion_protection = var.gke_deletion_protection

  # Control plane reachable only from the VPC.
  private_cluster_config {
    enable_private_endpoint = true
    enable_private_nodes    = true
  }

  # VPC-native networking (IP aliasing).
  ip_allocation_policy {}

  # Cluster autoscaling on, spreading nodes across the region's zones.
  cluster_autoscaling {
    enabled             = true
    autoscaling_profile = "BALANCED"
  }

  node_locations     = var.zones
  initial_node_count = 3

  # Rapid channel for patch-level GKE upgrades.
  release_channel {
    channel = "RAPID"
  }
  min_master_version = "1.31"

  # VPC-native on the private network.
  network = google_compute_network.bex.id
}
