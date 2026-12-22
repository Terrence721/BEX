# BEX infrastructure (Phase 1 base)

Terraform base for the single-region GCP shape: private VPC, a private GKE
cluster, and the Strategy Engine's Cloud SQL (SQL Server 2022) instance.

## What this base creates

| File | Resources |
| --- | --- |
| `network.tf` | VPC network + regional subnet (private, `private_ip_google_access`) |
| `gke.tf` | Private GKE cluster (RAPID channel, cluster autoscaling, no public endpoints) |
| `sql.tf` | Cloud SQL SQL Server 2022 instance (regional HA, private IP only) + `BEX` database + `bex_app` user |
| `outputs.tf` | Cluster name/endpoint, network name, Cloud SQL host/IP/user, connection-string template |

NAT / Cloud Armor / egress policy and the remote-state backend are deferred to
the CI/CD item (Phase 1, `todo.md` item #13).

## Local use

```bash
cd infra
cp example.tfvars terraform.tfvars   # then fill in project_id + sql_user_password
gcloud auth application-default login # or set GOOGLE_CREDENTIALS
terraform init
terraform plan
```

<!-- cSpell:ignore tfvars -->

`terraform.tfvars` is git-ignored; only `example.tfvars` is committed. The
provider is pinned in `.terraform.lock.hcl`.

> The GKE cluster has `deletion_protection` on by default
> (`var.gke_deletion_protection`); set it `false` in tfvars to allow
> `terraform destroy` to remove it.
