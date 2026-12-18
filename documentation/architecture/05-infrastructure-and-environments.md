# 5. Infrastructure and environments

Status: baseline, depends on items to confirm with Afrihost ([ADR-0009](../decisions/0009-hosting-on-afrihost-with-docker.md)). Nothing here is built yet.

## 1. Environments

| Environment | Purpose | Where | Data |
|---|---|---|---|
| Local | Daily development | Developer machine, `docker compose up` | Seed and fake data only |
| CI | Build, test, scan on every push | GitHub Actions runners with Testcontainers | Throwaway |
| Staging | Production-like rehearsal, payment and courier sandboxes | Afrihost (smaller server, or the same server in a separate Compose project) | Fake or anonymised; never a copy of real personal data |
| Production | Real customers | Afrihost | Real |

Staging and production must differ only by configuration.

## 2. Server layout (first release)

Start simple, split when needed:

| Stage | Layout |
|---|---|
| Prototype and staging | One Linux server: proxy, web, API, worker, PostgreSQL, uploads volume |
| Launch (minimum recommended) | Two servers: application, and database; private network if Afrihost offers it, otherwise firewall rules limiting the database to the application server |
| Growth | Add a second application server behind a load balancer, move the database to a dedicated machine with a standby, move files to an S3-compatible store |

Containers: `proxy` (Caddy or Nginx), `web` (static files for the three apps, may be served by the proxy), `api`, `worker`, `postgres`, optional `redis`, optional `minio`. Images are built in CI, tagged with the commit, and pushed to a registry (GitHub Container Registry is the default choice, to confirm); servers pull and restart. Pin base image and PostgreSQL major versions.

## 3. Provisioning and deployment

| Concern | Approach |
|---|---|
| Server setup | Ansible playbooks in `infrastructure/iac/`: users, SSH keys only, firewall, automatic security updates, Docker, fail2ban or equivalent, log rotation, time sync |
| Application config | Compose files in `infrastructure/docker/` plus an environment file per environment, kept on the server with restricted permissions, generated from the CI secret store. Never committed |
| Deploy | GitHub Actions: build, test, scan, push images, then SSH to the server (a dedicated, limited deploy user) to run migrations and `docker compose up -d` |
| Database migrations | Run as a separate step with a migration-only database user before the new API starts; backwards compatible with the previous release so a rollback is possible |
| Rollback | Redeploy the previous image tag; destructive migrations are avoided or split into two releases |
| Zero downtime | Not required at first; brief restarts are acceptable. Revisit with a second application server |

## 4. Backups and recovery

Required before any real data is loaded.

| Item | Plan |
|---|---|
| Database | Nightly full backup plus continuous WAL archiving (pgBackRest or WAL-G) for point-in-time recovery |
| Files | Nightly copy of uploads and private documents |
| Location | Off the primary server **and** at a second provider or location. A backup server at the same provider is a convenience, not a disaster plan |
| Encryption | Encrypted before leaving the server; keys stored separately |
| Retention | To be defined with POPIA and tax-record retention in mind |
| Objectives | Recovery point objective and recovery time objective set before launch (specification section 11.3) |
| Proof | A restore is rehearsed on staging before launch and then on a schedule |

## 5. Monitoring and operations

| Area | Approach |
|---|---|
| Health | `/health/live` and `/health/ready` endpoints (database, disk, outbox lag) |
| Uptime | External uptime monitor with alerts to a person |
| Logs | Structured logs (Serilog) with correlation ids, rotated, searchable; later shipped to a self-hosted log stack |
| Metrics and traces | OpenTelemetry-ready code; add a self-hosted metrics stack when needed |
| Alerts | Failed payments, failed webhooks, outbox backlog, job failures, slow queries, disk space, certificate expiry, backup failure |
| Runbooks | One page each for: deploy, rollback, restore from backup, rotate a secret, handle a failed webhook backlog, handle a security incident. Written in Phase 11 at the latest |

## 6. Configuration

All configuration through environment variables (twelve-factor). Provider settings (payment, courier, email), reservation expiry, acceptance window, safety buffer, VAT rate and feature flags for open decisions are configuration, never constants.

## 7. Open points

Afrihost product and sizing, data-centre location, off-site backup target, container registry, and whether a private network between servers is available. Tracked as C1 in the [decision log](../decisions/decision-log.md).
