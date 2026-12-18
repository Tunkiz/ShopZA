# Docker

Phase 1 adds the Compose files here (and a root `docker-compose.yml` that includes them for local development).

Intended services ([architecture 05](../../documentation/architecture/05-infrastructure-and-environments.md)): `proxy`, `web`, `api`, `worker`, `postgres` (pinned major version), optional `redis` and `minio`. Configuration comes from environment variables; secrets never live in this folder.

Current local services:

- `postgres:17`
- `api` built from `apps/backend/ShopZa.Api`

Run from the repository root:

```powershell
docker compose up --build
```
