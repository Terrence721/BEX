# Analytics event backbone — Phase 6.3.
#
# Trade events leave the OMS as Pub/Sub messages and land in BigQuery via a
# managed Pub/Sub streaming destination (no nightly batch job): TCA and
# strategy-performance numbers are queryable same-day, per the design doc's
# analytics backbone.
#
#   OMS (GKE pod service account) --publish--> bex-trade-events
#   bex-trade-events-streaming (managed subscription)
#   --streaming--> bex_trades (bex_analytics dataset)
#
# The GKE pod-service-account (item #13 pipeline) lands in the topic-scoped
# publisher grant below automatically: the workload-identity service account
# is granted roles/pubsub.publisher on the topic, and the destination
# config (google_bigquery_subscription) itself is created by BigQuery.

# cSpell:ignore pubsub bigquery ttl

# --- Pub/Sub topic + streaming subscription ----------------------------------

resource "google_pubsub_topic" "bex_trade_events" {
  name = "bex-trade-events"
}

resource "google_pubsub_subscription" "bex_trade_events_streaming" {
  name       = "bex-trade-events-streaming"
  topic      = google_pubsub_topic.bex_trade_events.name
  # The subscription is managed by the BigQuery destination below — fills
  # stream directly into BigQuery, never hand-acked through a consumer.
  enable_exact_once_delivery = true

  # Retain undelivered events briefly while BigQuery absorbs the stream.
  message_retention_duration = "86400s"
  expiration_policy          = "never"

  depends_on = [google_bigquery_subscription.bex_trade_events]
}

resource "google_bigquery_subscription" "bex_trade_events" {
  dataset_id         = google_bigquery_dataset.bex_analytics.id
  subscription_name  = google_pubsub_subscription.bex_trade_events_streaming.name
  topic              = google_pubsub_topic.bex_trade_events.name
  allowed_generation = 0

  # Stream the raw JSON payload — the OMS TradeEvent contract.
  input_format = "JSON"

  # TCA queries are same-day, not historical — prune raw events after 30 days.
  ttl = "2592000s"
}

# --- BigQuery dataset ---------------------------------------------------------

resource "google_bigquery_dataset" "bex_analytics" {
  dataset_id = "bex_analytics"

  friendly_name = "BEX analytics (TCA + strategy performance)"
  description   = "Streaming trade-event sink; Looker Studio TCA dashboards read from bex_trades."
  location      = "US"

  default_table_expiration_ms = 30 * 24 * 60 * 60 * 1000
  retention_period_days       = 365

  # Looker Studio (item #14) reads the raw events; viewers are managed by the
  # dashboard's own connection, so the dataset itself carries no fixed users.
}

# --- IAM ----------------------------------------------------------------------

# cSpell:ignore serviceaccount

# A dedicated service account for the OMS publish path. In production this is
# the GKE pod-service-account wired up by item #13's workload-identity
# pipeline; the topic-scoped grant below is what lets that account publish
# trade events into the topic.

resource "google_service_account" "bex_analytics" {
  account_id   = "bex-analytics"
  display_name = "BEX analytics streaming"
}

# cSpell:ignore iam

# Grant the service account publish access to the trade-event topic. This is
# the OMS pod's workload-identity account (item #13); the topic-scoped grant
# is what lets it publish trade events into the topic.
resource "google_pubsub_topic_iam_member" "bex_analytics_topic_publisher" {
  topic = google_pubsub_topic.bex_trade_events.name
  role  = "roles/pubsub.publisher"
  # cSpell:ignore serviceaccount
  member = "serviceAccount:${google_service_account.bex_analytics.email}"
}
