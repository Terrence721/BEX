# Copy to the Terraform variable file (git-ignored) and fill in real values.
# Never commit your own variable file with real passwords.

project_id = "my-gcp-project"
# region     = "us-central1"
# zones      = ["us-central1-a", "us-central1-c"]

# DR region (Phase 2) — omitted in Phase 1 us-central1-only deployment.
# dr_region              = "us-east1"
# dr_zones               = ["us-east1-b", "us-east1-c"]
# dr_vpc_subnetwork_cidr = "10.5.0.0/18"

sql_user_password = "CHANGE-ME"
