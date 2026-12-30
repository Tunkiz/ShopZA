# ShopZA

A South African multi-vendor online marketplace. Customers discover, compare and buy products from many physical shops through **one cart and one checkout**. Each shop fulfils and delivers its own part of the order.

**Customer → Cart → Parent order → Vendor orders → Payments → Deliveries**

## Status

Phase 1 foundation is complete: the frontend and API run locally, communicate, and connect to PostgreSQL; hosted CI also passes. Phase 2 includes customer registration, email verification, sign-in, sign-out and password reset, opt-in vendor registration and MFA, and administrator MFA, access management, invitations and recovery. Clickable prototypes are in [`prototype/`](prototype/), including the approved customer registration, verification and session screens and [admin portal](prototype/admin/index.html).

## Phase 1 local setup

### Prerequisites

- .NET SDK 10.0
- Node.js 24 and npm
- Podman for Windows with a running Podman machine (Compose provider recommended)

### Backend

```powershell
dotnet restore apps/backend/ShopZa.slnx
dotnet build apps/backend/ShopZa.slnx
dotnet dev-certs https --trust
```

The HTTPS profile serves `https://localhost:7213` and `http://localhost:5000`. Registration, verification, password reset and customer sessions require HTTPS. OpenAPI is available at `/openapi/v1.json`, database readiness at `/health`, liveness at `/health/live`, and version at `/api/v1/version`.

PostgreSQL configuration is the `ConnectionStrings:ShopZa` setting. The local development value is intended for Docker/Podman only. Never commit a real credential.

Before running the API or migrations for the first time, create a local development verification key:

```powershell
$bytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
@{ EmailVerification = @{ HashKey = [Convert]::ToBase64String($bytes) } } |
  ConvertTo-Json | dotnet user-secrets set --project apps/backend/ShopZa.Api/ShopZa.Api.csproj
Remove-Variable bytes, rng
```

Keep this key stable across restarts; replacing it invalidates outstanding numeric codes. Outside development, supply `EmailVerification__HashKey` from a secret manager: it must be a base64-encoded random key of at least 32 bytes and identical on every instance.

Apply migrations before starting the API:

```powershell
dotnet ef database update --project apps/backend/ShopZa.Infrastructure/ShopZa.Infrastructure.csproj --startup-project apps/backend/ShopZa.Api/ShopZa.Api.csproj --context ShopZaDbContext
dotnet run --project apps/backend/ShopZa.Api/ShopZa.Api.csproj --launch-profile https
```

The customer-session migration must be applied before using sign-in. Existing customer cookies are invalidated when the server-side session store is first deployed.

### Frontends

```powershell
npm --prefix apps/web/customer install
npm --prefix apps/web/vendor install
npm --prefix apps/web/admin install
# Export only the public development certificate for the customer and admin proxies.
dotnet dev-certs https --export-path "$env:TEMP\shopza-api-dev-cert.pem" --format PEM
$env:SHOPZA_DEV_CERT_PATH = "$env:TEMP\shopza-api-dev-cert.pem"
npm --prefix apps/web/customer run dev
npm --prefix apps/web/vendor run dev
npm --prefix apps/web/admin run dev
```

Run each dev server in a separate terminal; set `SHOPZA_DEV_CERT_PATH` in each terminal. The customer, vendor, and admin shells on ports 5173, 5174, and 5175 proxy `/api` and `/health` to the HTTPS API at `https://localhost:7213` and verify its certificate using the exported public certificate. Set `SHOPZA_API_TARGET` to override the API origin when running an isolated local instance. Re-export the certificate if the .NET development certificate changes. Features not yet implemented are disabled rather than linked to placeholder pages.

### Podman Compose

```powershell
# Load the existing development key without printing it.
$entry = dotnet user-secrets list --project apps/backend/ShopZa.Api/ShopZa.Api.csproj |
  Where-Object { $_ -like "EmailVerification:HashKey = *" }
if (-not $entry) { throw "Create the development verification key first." }
$env:EmailVerification__HashKey = $entry.Substring("EmailVerification:HashKey = ".Length)
Remove-Variable entry
podman machine start
podman compose -f infrastructure/docker/docker-compose.yml up --build -d
```

Compose waits for PostgreSQL, then the API applies pending migrations at startup. Automatic migration is enabled only in the local Compose configuration; other environments should run migrations as a separate deployment step.
Podman needs a Compose provider. If the Docker-compatible socket is unavailable on Windows, install `podman-compose` in a Python environment and set `PODMAN_COMPOSE_PROVIDER` to its executable. On Windows this provider may require an explicit `--env-file` containing `EmailVerification__HashKey`; keep that file private and out of version control. Stop the standalone `shopza-postgres` container first if it is using port 5432. Compose creates a separate project-scoped volume; it does not reuse the standalone `shopza_postgres` volume.
The Compose API currently exposes HTTP only: it cannot serve customer registration or the customer Vite proxy. For that flow, use the HTTPS API launch profile and local PostgreSQL and Mailpit as described below.

### Podman on Windows

Start the Podman machine, then create the local PostgreSQL container once:

```powershell
podman machine start
podman run -d --name shopza-postgres --restart unless-stopped `
  -e POSTGRES_DB=shopza `
  -e POSTGRES_USER=shopza `
  -e POSTGRES_PASSWORD=shopza_dev `
  -p 127.0.0.1:5432:5432 `
  -v shopza_postgres:/var/lib/postgresql/data `
  docker.io/library/postgres:17
```

On later sessions, start the existing database container with `podman start shopza-postgres`. The named volume preserves local database data. Stop it with `podman stop shopza-postgres`; do not remove the volume unless you intend to delete that data.

Run the migration command from the Backend section, then start the API and frontends as described above. If you have just installed Podman, restart VS Code so its terminal picks up the updated PATH.

### Initial administrator setup

The initial SuperAdministrator is created through an interactive deployment command, not the public API. Apply migrations first and configure the normal database and data-protection settings. Using the deployment secret manager, provide `AdminBootstrap__SecretHash` as the base64-encoded SHA-256 hash of a randomly generated 32-byte secret, and set `AdminBootstrap__MinimumPasswordLength` to the approved administrator password minimum (at least the existing Identity minimum and no more than 128 characters). Administrator passwords are limited to 128 characters, matching the login API. Deliver the base64-encoded secret separately to the person setting up the account; do not put it in source control, command arguments, or terminal history.

Run `dotnet ShopZa.Api.dll bootstrap-admin` from an interactive terminal in the deployed application directory. The administrator enters the secret and chooses their own email and password, adds the displayed private key to an authenticator app, and enters its six-digit code. Setup rolls back if the code is invalid. After successful setup, the command displays ten one-time recovery codes; store them securely because they cannot be retrieved again. The database records successful setup and refuses subsequent bootstrap attempts, including concurrent attempts. Remove the deployment secret hash after setup and keep the data-protection certificate and keys safe: losing them also makes authenticator keys inaccessible. The bootstrap command does not start the web server.

Administrator sign-in is disabled until deployment sets `AdminAuthentication__Enabled=true` and supplies the agreed positive integer values `AdminAuthentication__IdleMinutes`, `AdminAuthentication__AbsoluteMinutes`, `AdminAuthentication__ChallengeMinutes`, `AdminAuthentication__FailedAttempts`, `AdminAuthentication__LockoutMinutes`, and `AdminAuthentication__RequestsPerMinute`. There are no default business-policy values. Startup rejects unsafe settings: idle must be shorter than absolute, absolute shorter than the customer cookie's 14-day idle limit, the challenge no longer than 15 minutes, and the per-minute admin limit below the customer limit of 30. The minimum password length must not exceed the login API's 128-character maximum.

The admin portal signs in with a password followed by an authenticator or unused recovery code. `GET /api/v1/admin/auth/antiforgery` supplies the token required for `POST /api/v1/admin/auth/login`, `POST /api/v1/admin/auth/verify`, and `POST /api/v1/admin/auth/logout`; `GET /api/v1/admin/auth/session` checks the resulting administrator session. Admin and customer sessions use separate cookies. MFA challenges are single-use, recent authenticator codes cannot be replayed, recovery codes are single-use, and account lockout survives application restarts. Session validation checks account status, current roles, MFA, security stamp, and absolute expiry.

The server defines `AdminAccess` for Administrator and SuperAdministrator actions and `SuperAdminAccess` for SuperAdministrator-only actions. Both require an authenticated identity with the role and `amr=mfa` claim together. Administrator sign-in issues that claim only after successful two-step verification; admin endpoints must apply the appropriate policy and any resource-specific checks.

Administrator invitations and MFA recovery are independently disabled by default. To enable them, configure `AdminInvitations__Enabled=true`, `AdminInvitations__Origin` (the trusted HTTPS admin-portal origin; HTTP loopback is allowed only in development), `AdminInvitations__LifetimeHours` (1–48), `AdminInvitations__MinimumPasswordLength` (12–128), and `AdminInvitations__BlockedPasswordHashesPath`. The blocklist file must contain at least one SHA-256 password hash per line (64 hexadecimal characters); password checks are local and do not call a third party. Configure `Email:Smtp:Host`, `Email:Smtp:From`, `Email:Smtp:Port`, and `Email:Smtp:EnableSsl`; optional SMTP credentials are `Email:Smtp:Username` and `Email:Smtp:Password`, and must be supplied together. Outside development, SMTP TLS is mandatory. Enabling invitations validates these settings at startup. All API instances need the same settings, blocklist and data-protection keys.

SuperAdministrators can invite an Administrator or SuperAdministrator and view pending invitations in the admin portal. The invitee chooses their password and must finish authenticator setup before the role is granted. Invitation links are single-use and expire within the configured lifetime. SuperAdministrators can also request another administrator's MFA recovery with a written audit reason of at least 10 characters. This temporarily disables admin access, invalidates existing sessions and emails a one-time link; the target confirms their current password and enrolls a new authenticator to regain access. Self-recovery is not permitted, and the last active SuperAdministrator cannot be locked out. Keep at least two active SuperAdministrators so another administrator can help if one loses all factors. Access and role changes invalidate existing admin sessions without disabling the person's customer account.

Administrators enrolled before recovery codes were introduced do not receive codes automatically during migration. After enabling invitations, have each existing administrator complete an MFA recovery with another active SuperAdministrator to issue a fresh recovery-code set; establish a second SuperAdministrator before relying on peer recovery.

### Vendor sign-in

Vendor sign-in is disabled by default. After approval of the shared Identity password policy, deployment can set `VendorAuthentication__Mode=PasswordOnly`; `Disabled` or an absent setting disables it. Invalid settings prevent startup. Accounts with Identity-wide MFA or an administrator role cannot use vendor sign-in. Verified, active VendorApplicant accounts can access their own onboarding application, but cannot sell or manage active stores. The Vendor role is granted only after administrator approval; VendorStaff access remains limited to approved vendors.

`GET /api/v1/vendors/auth/antiforgery` supplies the CSRF token for vendor login and logout. Vendor sessions use a separate secure cookie and are checked against the current account status, roles, and security stamp on every request. Disabling vendor sign-in invalidates existing vendor sessions.
Future vendor-role changes must also update the user's security stamp when access is revoked, so an old session cannot revive if the same role is later restored.

Vendor MFA is independently disabled by default. Apply the database migrations before deploying the new API, even when MFA is disabled. To enable enrollment, configure `VendorMfa__Enabled=true`, `VendorMfa__ChallengeMinutes` (1-15), `VendorMfa__EnrollmentMinutes` (1-30), `VendorMfa__FailedAttempts` (1-10), and `VendorMfa__LockoutMinutes` (1-1440). Set the values consistently on all API nodes, alongside shared data-protection keys. `VendorMfa__Required` defaults to false. Enable enrollment first and ensure existing vendors have enrolled before setting it to true: unenrolled vendors cannot sign in or enroll once it is required.

Vendors enroll from two-step verification settings after re-entering their password. They must save the one-time recovery codes; a code can replace an authenticator code at sign-in, and an authenticated vendor can replace the authenticator and recovery codes. Enrollment or replacement invalidates existing vendor sessions without changing customer sessions. Disabling vendor MFA does not downgrade enrolled accounts: they cannot sign in until MFA is re-enabled. If both the authenticator and all recovery codes are lost, there is currently no self-service or administrator reset; do not enable a mandatory rollout without an approved support recovery procedure.

Vendor login returns 204 for a password-only session or 202 for a second-factor challenge. `POST /api/v1/vendors/auth/mfa/verify` completes the challenge; authenticated vendor sessions use `GET /api/v1/vendors/auth/mfa`, `POST /api/v1/vendors/auth/mfa/enrollment` and `POST /api/v1/vendors/auth/mfa/enrollment/confirm` for setup. All POSTs require the antiforgery token. Authenticator secrets and recovery codes are displayed only during setup and must not be logged or shared.

An eligible customer may also hold Vendor or VendorStaff roles. Customer sign-in and password recovery remain available for those accounts, but the customer session carries only the Customer role; vendor access requires a separate vendor session. Changing or resetting the shared account password invalidates the other sessions, including vendor sessions. Accounts with administrator, MFA, or unknown roles cannot use customer password-only sign-in or recovery.

Vendor password recovery is separately disabled by default. After approval of vendor password recovery, the shared Identity password policy and the existing `PasswordReset__TokenLifetimeMinutes` lifetime, set `VendorPasswordReset__Enabled=true` and `VendorPasswordReset__VendorOrigin` to the trusted HTTPS vendor origin (HTTP loopback is permitted only in development). Vendor password sign-in must also be enabled. All API instances need the same settings and shared data-protection keys. The reset email link puts its secret in the fragment, which the vendor app removes from the address bar. Do not copy it into logs or support requests. Recovery is available only to active, verified vendors with an existing password, no Identity-wide MFA, and no roles other than Customer, Vendor and VendorStaff. Resetting the password does not remove vendor MFA. Requests use the existing shared account and IP limits; account limits are process-local and need a shared store before scaling. Disabling recovery or vendor sign-in holds queued vendor reset emails until both are enabled again.

### Tests

```powershell
dotnet test apps/backend/ShopZa.slnx
```

The PostgreSQL integration test applies migrations and is skipped unless `SHOPZA_TEST_CONNECTION` is set. Create a dedicated test database once, then run:

```powershell
podman exec shopza-postgres createdb -U shopza shopza_test
$env:SHOPZA_TEST_CONNECTION = "Host=localhost;Port=5432;Database=shopza_test;Username=shopza;Password=shopza_dev"
dotnet test apps/backend/ShopZa.slnx
Remove-Item Env:SHOPZA_TEST_CONNECTION
```

### Local registration

Use fake data only. Run the migrations, start PostgreSQL and a local-only test inbox:

```powershell
podman run -d --name shopza-mailpit -p 127.0.0.1:1025:1025 -p 127.0.0.1:8025:8025 docker.io/axllent/mailpit:v1.29.2
dotnet dev-certs https --trust
dotnet run --project apps/backend/ShopZa.Api/ShopZa.Api.csproj --launch-profile https
```

On later sessions use `podman start shopza-mailpit`. Mailpit captures mail locally at `http://localhost:8025`; it does not deliver real email. Start the customer frontend as described above, visit `http://localhost:5173/register`, and enter matching passwords. Use the 12-digit verification code from Mailpit on the verification screen, including any leading zeroes. Then sign in with that fake account at `http://localhost:5173/login`. Alternatively, in another PowerShell terminal, test the API directly:

```powershell
$api = "https://localhost:7213/api/v1/auth"
$csrf = Invoke-RestMethod "$api/antiforgery" -SessionVariable session
$headers = @{ "X-CSRF-TOKEN" = $csrf.token }
$password = Read-Host "Disposable test password" -AsSecureString
$plainPassword = [System.Net.NetworkCredential]::new("", $password).Password
$registration = @{
  firstName = "Test"; lastName = "Customer"; email = "customer@example.test"
  phoneNumber = "0123456789"; password = $plainPassword
} | ConvertTo-Json
Invoke-RestMethod "$api/register" -Method Post -WebSession $session -Headers $headers -ContentType "application/json" -Body $registration
Remove-Variable plainPassword, password, registration
```

The password must have at least eight characters, including uppercase, lowercase, a digit and a non-alphanumeric character. The response is intentionally identical for existing email addresses. Once the outbox worker delivers the message, copy its verification code from Mailpit and submit it using the same session:

```powershell
$token = Read-Host "Verification code from Mailpit"
$verification = @{ token = $token } | ConvertTo-Json
Invoke-RestMethod "$api/verify-email" -Method Post -WebSession $session -Headers $headers -ContentType "application/json" -Body $verification
Remove-Variable token, verification
```

Verification codes and CSRF tokens are secrets; do not share them. New development emails contain a 12-digit code rather than a browser link. Codes expire after 15 minutes and can be used once. Previously issued verification codes can still be pasted into the verification screen until they expire.

On the verification screen, select **Resend verification code**, enter the account email and submit. The confirmation shows a countdown before another request. The resend API also accepts `{ "email": "customer@example.test" }` at `POST /api/v1/auth/resend-verification` with the same antiforgery requirements. It returns the same accepted response for any valid email, with a 60-second `Retry-After` header. Requests during the cooldown return `429`; other shared and IP limits also apply. Pending delivery is retried and an unexpired code is reused.

Set `SHOPZA_TEST_SMTP=true` alongside `SHOPZA_TEST_CONNECTION` to run the registration integration test against this local inbox; otherwise it uses a test sender.

### Customer session API

Only active, verified customers without MFA can sign in through this endpoint; their only additional roles may be Vendor or VendorStaff. Use an invented, verified test account and a fresh antiforgery token with the same HTTPS client session:

1. `GET /api/v1/auth/antiforgery`, then `POST /api/v1/auth/login` with `{ "email": "...", "password": "..." }` and the `X-CSRF-TOKEN` header. Success is `204`; invalid credentials or an ineligible account return the same `401` response, and throttling returns `429`.
2. `GET /api/v1/auth/session` returns `204` when authenticated and `401` otherwise. The session cookie is secure, HTTP-only, host-only and not persistent across browser sessions.
3. Fetch a **new** antiforgery token after login, then `POST /api/v1/auth/logout` with that token. Success is `204` and revokes that session, including copies of its cookie. Other sessions are unaffected. Fetch another token before any subsequent anonymous unsafe request.

Login is rate-limited per IP and account, and repeated failed passwords trigger Identity's temporary lockout. These in-memory rate limits require a shared store before scaling. Verification attempts also have a database-backed limit of 60 per minute shared across instances; it can temporarily throttle legitimate users under load. An already-authenticated request may finish after logout. Session records are stored in PostgreSQL with protected tickets; all instances must share the data-protection key ring and its encryption certificate. Signed-in customers can use the header's Sign out action.

Customers can list active customer sessions at `GET /api/v1/auth/sessions` and revoke another customer session at `POST /api/v1/auth/sessions/{id}/revoke` with a fresh antiforgery token. The current session cannot be revoked through that endpoint; use sign-out instead. New sessions retain a coarse browser and operating-system label inside the protected ticket, not a location or full user-agent string. Older sessions may not have a device label.

The session metadata migration preserves existing tickets. Session listing classifies up to 100 older unexpired customer or vendor tickets per request using the shared data-protection key ring. While classification remains incomplete, the API returns 503 and the customer can retry. If a ticket cannot be classified, the list warns that it may be incomplete; use sign-out everywhere and investigate the logged warning. All API instances must be upgraded before relying on a complete list.

### Customer password reset

On the customer sign-in page, choose **Forgot password?** and enter an invented account's email. The response is the same for eligible and unknown addresses. Open the link in Mailpit, choose a new password and sign in again. Successful reset invalidates existing sessions on their next request. The link can be used once; queued email delivery is retried and an expired or superseded link is not sent.

Development uses `http://localhost:5173` and a 60-minute example lifetime. Outside development, set `PasswordReset__CustomerOrigin` to the trusted HTTPS origin of the customer site (no path, query, credentials or fragment) and `PasswordReset__TokenLifetimeMinutes` to the approved positive lifetime. All API instances must use the same settings and shared data-protection key ring. The reset URL carries its secret in the fragment, which the customer app removes from the address bar; do not copy reset links into logs or support requests. The existing per-IP and per-account request limits are process-local and need a shared store before scaling.
### Vendor account requests

Vendor registration is disabled by default. After approving the shared Identity password policy, the legal documents, the consent text (including the authority to sell), and the verification-link lifetime, configure all API instances identically and set `VendorRegistration__Enabled=true`. Set `VendorRegistration__VendorOrigin` to the trusted HTTPS vendor origin (HTTP loopback is allowed only in development), `VendorRegistration__TermsUrl` and `VendorRegistration__PrivacyUrl` to the approved HTTPS documents, `VendorRegistration__TermsVersion`, `VendorRegistration__PrivacyVersion`, `VendorRegistration__ConsentText`, `VendorRegistration__ConsentVersion`, and a positive `VendorRegistration__VerificationLifetimeMinutes`. Change the corresponding version whenever a document or consent wording changes. Incomplete or unsafe enabled settings prevent startup. Share data-protection keys across instances.

The vendor registration form displays the configured legal text and links and records their exact versions and the accepted text. Email confirmation uses a single-use link with its secret in the fragment; the app removes the fragment and asks for an explicit confirmation click. Verification atomically confirms the email and grants the limited VendorApplicant portal role; it does not permit selling. Applicants complete a business application, upload required verification documents, add a store and service areas, accept the configured seller agreement, then submit for administrator review. Approval grants the Vendor role; rejection records a reason. Duplicate emails receive the same generic response without changing an existing account. An active, verified existing customer can instead request a vendor account through `POST /api/v1/auth/vendor-role-request` using their customer session and a fresh antiforgery token. Registration and resend limits include process-local account and IP limits; use shared limits before scaling.

Onboarding submission remains unavailable until an approved seller agreement version is configured consistently on all API instances as `VendorOnboarding__AgreementVersion`. Configure distinct persistent private directories outside `wwwroot` for `VendorDocuments__StoragePath`, `ProductImages__StoragePath` and `Uploads__QuarantinePath`. Uploaded PDF, JPEG and PNG documents are capped at 5 MB and are served only through authenticated owner or administrator endpoints once clean. Scanner outages queue uploads for retry. Before deploying upload changes, follow the [upload migration and backup requirements](documentation/architecture/09-upload-safeguards.md). Do not store real applicant documents until the legal agreement and [readiness checklist](documentation/process/readiness-checklist.md) are approved.

### Customer profile

Signed-in customers can view and update their name and cellphone number on the account profile page. The profile endpoints use the customer session, and updates require a fresh antiforgery token. Email is shown read-only; changing email and the other account settings are not yet available.

The local mail and unencrypted development data-protection keys are **not for production**. Outside development, configure SMTP with TLS (`Email__Smtp__Host`, `Email__Smtp__Port`, `Email__Smtp__From`, `Email__Smtp__EnableSsl`, and credentials if needed) and a private-key certificate via `DataProtection__CertificatePath` and `DataProtection__CertificatePassword`. Keep the key ring and its encryption certificate available across restarts and instances. Rate limits currently use process memory; production needs a shared limiter and trusted-proxy configuration before scaling. Do not store real personal data until the [readiness checklist](documentation/process/readiness-checklist.md) is satisfied.

## Where to start

| If you want to... | Read |
|---|---|
| Understand the product and the requirements | [Specification v1.2](documentation/requirements/ShopZA-Specification-v1.2.md) |
| See how it is built | [Architecture overview](documentation/architecture/01-overview.md) and the other architecture documents |
| See why it is built that way | [Architecture decision records](documentation/decisions/README.md) |
| See what is still undecided | [Decision log](documentation/decisions/decision-log.md) |
| Know what to build next | [Implementation roadmap](documentation/process/implementation-roadmap.md) and [readiness checklist](documentation/process/readiness-checklist.md) |
| Build or review any screen | [Design system](documentation/design/design-system.md) and [design tokens](packages/design-tokens/tokens.css) |
| Look up a table or an endpoint | [Data dictionary](documentation/database/data-dictionary.md), [API catalogue](documentation/api/api-catalogue.md) |
| Check legal and compliance inputs | [Compliance register](documentation/process/compliance-register.md) |
| Start coding with an AI assistant | [Copilot instructions](documentation/copilot-instructions.md) (copy to `.github/copilot-instructions.md` in the GitHub repository) and specification sections 16 and 17 |

Full index: [documentation/README.md](documentation/README.md).

## Key decisions (summary)

- Modular monolith: ASP.NET Core on .NET 10 LTS, PostgreSQL, React with TypeScript.
- One monorepo; three web apps (customer, vendor, admin) plus shared packages.
- Cookie-based sessions for the web; bearer tokens added later for mobile.
- The UI always uses the approved prototype in `prototype/` and ShopZA's own [design system](documentation/design/design-system.md) ([ADR-0013](documentation/decisions/0013-prototype-is-the-ui-reference.md)); never a third-party UI kit's look.
- Hosted on Afrihost, self-managed, run with Docker Compose (details to confirm with Afrihost). Not Azure for now.
- Payment provider and model are **not yet decided**; a single multi-vendor payment cannot be split with PayFast Split Payments.

## Repository layout

```text
apps/web/{customer,vendor,admin}   three React + TypeScript applications
apps/backend/ShopZa.*              ASP.NET Core solution projects (Api, Application, Domain, Infrastructure, Contracts)
packages/                          design tokens (present), shared UI components, typed API client, shared types
tests/                             unit, integration and architecture tests
infrastructure/docker              Docker Compose files and images
infrastructure/iac                 Ansible playbooks and server provisioning
documentation/                     requirements, architecture, database, api, decisions, process
prototype/                         approved clickable prototypes (design reference only)
scripts/                           helper scripts (generate-docs.py)
.github/                           workflows and Copilot instructions
```

Most code folders are empty placeholders (`.gitkeep`) until Phase 1.

## Working with the documentation

- The specification is the source of requirements. Change it deliberately and bump its version.
- The [data dictionary](documentation/database/data-dictionary.md), [ERDs](documentation/database/erd.md) and [API catalogue](documentation/api/api-catalogue.md) are generated from the specification: run `python3 scripts/generate-docs.py` after changing section 6 or 7.
- Significant technical decisions get an ADR ([how](documentation/decisions/README.md)).
- Do not hardcode anything listed as open in the decision log.

## Security

Never commit secrets, passwords or keys. Never store card details. Prototype data is sample data only; do not enter real card details into it.
