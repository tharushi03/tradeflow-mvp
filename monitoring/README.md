# Monitoring — Prometheus and Grafana

Live dashboards for  running app: howthe busy it is, how fast it responds, how many errors,
and how imports are going.

| Concern | Detail |
| --- | --- |
| Stack | Prometheus, Grafana |
| Owner | Tharushi |
| Backlog | #31, #36 |

## Layout

```
monitoring/
├── prometheus/
│   ├── prometheus.yml       # scrape targets
│   └── rules/               # alert rules
├── grafana/
│   ├── datasources/         # Prometheus datasource
│   └── dashboards/          # dashboard JSON
└── alerts.yml               # alert definitions shared by both
```

## Metrics to expose

| Metric | Type | Where it comes from |
| --- | --- | --- |
| `http_requests_total` | counter | ASP.NET Core middleware |
| `http_request_duration_seconds` | histogram | ASP.NET Core middleware |
| `trades_created_total` | counter | Trade service |
| `import_runs_total` | counter | Pipeline |
| `import_rows_accepted_total` | counter | Pipeline |
| `import_rows_rejected_total` | counter | Pipeline |

## Dashboard panels

- Request rate per endpoint
- Error rate and 5xx count
- p50 / p95 / p99 latency
- Rows accepted vs rejected per import
- Import duration

**Status: empty skeleton.** Configuration and dashboards land with #31 and #36.
