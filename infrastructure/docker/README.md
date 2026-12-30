# Container runtime

Phase 1 adds the Compose files here (and a root `docker-compose.yml` that includes them for local development). Podman is the preferred Windows container runtime for this workspace.

Intended services ([architecture 05](../../documentation/architecture/05-infrastructure-and-environments.md)): `proxy`, `web`, `api`, `worker`, `postgres` (pinned major version), optional `redis` and `minio`. Configuration comes from environment variables; secrets never live in this folder.

Current local services:

- `postgres:17`
- `mailpit:v1.29.2`
- `clamav/clamav:1.4`
- `api` built from `apps/backend/ShopZa.Api`

Uploads, including quarantine, are kept in distinct directories in the `shopza_uploads` persistent container volume. ClamAV signatures are kept in `shopza_clamdb`. Include the database and upload volume in coordinated backups and restore drills. The local volume is not an off-site backup. Apply all upload migrations before enabling the retry worker, and follow the [legacy upload migration runbook](../../documentation/architecture/09-upload-safeguards.md#migrating-existing-uploads).

Run from the repository root:

```powershell
podman machine start
podman compose -f infrastructure/docker/docker-compose.yml up --build -d
```
