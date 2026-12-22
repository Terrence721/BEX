# Private VPC — no public workloads, no public IPs. All ingress is VPC-only
# per the design doc; the edge (Cloud Armor / Apigee) is a later item.
# cspell:ignore subnetworks

resource "google_compute_network" "bex" {
  name                    = var.vpc_network_name
  auto_create_subnetworks = false
}

resource "google_compute_subnetwork" "bex" {
  name          = "${var.vpc_network_name}-${var.region}"
  region        = var.region
  network       = google_compute_network.bex.id
  ip_cidr_range = var.vpc_subnetwork_cidr

  # GKE's private cluster control plane reaches the node pool over VPC-only
  # IPs. No public workloads in Phase 1 (edge / Cloud Armor is item #13).
  private_ip_google_access = true
}
