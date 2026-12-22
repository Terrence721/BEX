terraform {
  required_version = ">= 1.5"

  required_providers {
    google = {
      source  = "hashicorp/google"
      version = "~> 6.0"
    }
  }

  # Single GCP project, one backend at a time. Remote state (GCS) is a Phase 1
  # item #13 concern — the CI/CD pipeline will wire in a backend and a project/
  # env split. This base is written for the local-dev single-region shape and
  # is safe to `terraform init` + `terraform plan` against.
}
