# ADR-0009: Host on Afrihost, self-managed, with Docker Compose and scripted provisioning

- **Status:** Accepted for now, with items to confirm (project owner, 18 December 2026)
- **Date:** 2026-12-18
- **Deciders:** ShopZA project owner

## Context
The specification assumed Azure (App Service or Container Apps, Azure Database for PostgreSQL, Blob Storage, Key Vault, Application Insights, Service Bus) and asked whether to use Bicep or Terraform. The project owner answered "I want to use afrihost for now".

This record reads that answer as: **host ShopZA on Afrihost instead of Azure for now**. Afrihost is a South African hosting and internet provider, not an infrastructure-as-code tool, so Bicep and Terraform no longer apply. If a different meaning was intended, change this record before Phase 1 infrastructure work starts.

What Afrihost's product pages show (checked December 2026): cloud servers (self-managed packages with administrator access, SAN storage, tiers from 1 vCPU and 100 GB upward), dedicated servers (they build and run the hardware; the customer manages installation, maintenance and backups), and rack hosting. Pricing is listed on those pages and changes; it is not recorded here. No managed database, object storage, message queue, secrets or monitoring service appeared on those pages. That is an observation about the pages reviewed, not proof that none exist.

## Decision
- Host the first environments on Afrihost Linux servers that ShopZA administers.
- Run everything as Docker containers described by Docker Compose: reverse proxy, API, the three web frontends (static files), PostgreSQL, and optionally Redis and a separate worker.
- A reverse proxy (Caddy or Nginx) terminates TLS (Let's Encrypt certificates) and routes `/`, `/vendor`, `/admin` and `/api` ([ADR-0003](0003-monorepo-and-frontend-packaging.md)).
- The API trusts `X-Forwarded-For` and `X-Forwarded-Proto` only from the networks listed in the setting `ReverseProxy:TrustedNetworks` (CIDR, for example the Docker network; as an environment variable `ReverseProxy__TrustedNetworks__0`). Without it the headers are ignored. This keeps per-IP rate limits and the HTTPS redirect correct behind the proxy.
- The API container runs as the non-root user of the .NET base image.
- Provisioning and deployment are code: Ansible playbooks (server hardening, Docker, firewall, users, backups) and deployment scripts triggered from GitHub Actions over SSH, kept in `infrastructure/`. Bicep and Terraform are not used.
- Replace the Azure services with provider-neutral equivalents behind abstractions:

| Specification assumed | Used instead |
|---|---|
| Blob Storage | `IFileStorage`: local volume first, S3-compatible store (for example MinIO) later |
| Key Vault | Environment secrets with restricted permissions, supplied at deploy time from the CI secret store; never committed. A secrets manager later if justified |
| Application Insights | Structured logs (Serilog to files and a log viewer), OpenTelemetry-ready, health endpoints, an external uptime monitor. A self-hosted metrics and log stack when needed |
| Service Bus | Transactional outbox and background worker ([ADR-0007](0007-outbox-idempotency-and-webhooks.md)); a self-hosted broker later if needed |
| Managed PostgreSQL | PostgreSQL in a container or installed on the server, with scheduled dumps plus continuous WAL archiving (for example pgBackRest or WAL-G) |

- Keep data and compute in South Africa. Confirm Afrihost's data-centre location in writing; it matters for POPIA cross-border transfer rules (specification section 10.3).
- Local development, CI and staging use the same Compose files, so "works on my machine" and production differ only by configuration.

## To confirm with Afrihost before Phase 1 infrastructure work
1. Which product: cloud server, dedicated server or rack, and the sizing for the app, database and growth.
2. Data-centre location, and whether a second server in another location is available.
3. Backup arrangements. A backup server on the same provider is not enough on its own; plan an off-site copy.
4. Network, firewall, DDoS and IP terms, and whether a private network between servers is offered.
5. Operating system choices and who patches the host (self-managed means the team does).
6. Whether their terms allow running a payment-related e-commerce platform and what support hours apply.

## Consequences
- Lower and more predictable cost, local data, and full control.
- A single server is a single point of failure, and scaling is vertical (a bigger server) unless a second server is added. The 99.9% availability target is not achievable on one server. Accepted for the prototype and early launch; revisit before the production launch decision.
- Security hardening, patching, TLS, backups, monitoring and restore testing are the team's responsibility. They are tracked in the [readiness checklist](../process/readiness-checklist.md).
- Portability is a design rule, not a hope: no cloud-vendor SDKs in business code, containers everywhere, configuration through environment variables. Moving to another provider later (including Azure) should be a deployment change.

## Alternatives considered
- Azure as originally specified: richer managed services, but more cost and more cloud-specific design. Not chosen for now.
- Another South African host or a hyperscaler region in South Africa: not evaluated. The owner chose Afrihost.

## Review trigger
Before the Phase 11 production launch decision, or earlier if availability, traffic, compliance or Afrihost's answers to the questions above change the picture.
