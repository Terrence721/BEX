# Looker Studio dashboards — Phase 6.4.
#
# The TCA + strategy-performance Looker Studio dashboards read the bex_analytics
# dataset. This file wires the data side of that:
#
#   Analytics service (GKE pod service account) --publish--> bex-tca-events
#   bex-tca-events --streaming (managed BigQuery destination)--> bex_analytics
#   Looker Studio connection (bex-analytics SA) --read--> bex_analytics
#
# The dashboards' query models live under dashboards/ as version-controlled
# SQL (BigQuery query connections): the pinned Terraform provider does not
# expose Looker Studio connection/dashboard resources, so the dashboards
# themselves are created in Looker Studio by pointing them at the committed
# queries. Same-day TCA numbers, per the design doc's analytics backbone —
# no nightly batch job.

# cSpell:ignore pubsub bigquery lookerservice dashboards

# --- TCA event Pub/Sub topic ---------------------------------------------------
#
# The Analytics service publishes TcaEvent messages (the JSON wire contract in
# src/Analytics/Analytics.Domain/TcaEvent.cs) here; a managed BigQuery
# destination (created by the BigQuery console, mirroring the Phase 6.3 trade
# pattern) streams them into bex_analytics. Topic-scoped publisher grant on
# the bex-analytics service account, the same shape as the OMS grant in
# analytics-streaming.tf.

resource "google_pubsub_topic" "bex_tca_events" {
  name = "bex-tca-events"
}

# cSpell:ignore iam serviceaccount

resource "google_pubsub_topic_iam_member" "bex_analytics_tca_topic_publisher" {
  topic = google_pubsub_topic.bex_tca_events.name
  role  = "roles/pubsub.publisher"
  # cSpell:ignore serviceaccount
  member = "serviceAccount:${google_service_account.bex_analytics.email}"
}

# --- BigQuery dataset access for the dashboard connection ----------------------
#
# The Looker Studio dashboard connects through the bex-analytics service
# account and needs to read the streamed events. A dataset-scoped data viewer
# grant keeps the access scoped to bex_analytics rather than project-wide.

resource "google_bigquery_dataset_iam_member" "bex_analytics_data_viewer" {
  dataset_id = google_bigquery_dataset.bex_analytics.dataset_id
  role       = "roles/bigquery.dataViewer"
  # cSpell:ignore serviceaccount
  member = "serviceAccount:${google_service_account.bex_analytics.email}"
}
