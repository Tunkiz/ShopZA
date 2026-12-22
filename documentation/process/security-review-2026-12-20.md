# Security review: main branch, 20 December 2026

**Status: findings open. No critical vulnerability found.** This is a code and configuration review, not a penetration test. It is not a substitute for the penetration test in readiness item R7.

## 1. Scope and method

- **What was reviewed:** the `main` branch of `Tunkiz/ShopZA` at commit `259fa55`, which matched GitHub when the review ran. The local `main` branch was 55 commits behind, so it was not used.
- **How:** a secrets search, a read of the API start-up code, all controllers, session storage, sign-in, registration, file uploads and email sending, a check of the front-end code for unsafe patterns, `npm audit` on the three web apps, and a read of the Dockerfile, compose file and CI workflow.
- **Not done:**
  - The application was not built or run, so nothing here was confirmed by testing.
  - NuGet packages were not checked for known vulnerabilities, because the package feed was not reachable. Run `dotnet list package --vulnerable --include-transitive` on a developer machine.
  - Object-level access control was not checked line by line. This means whether a vendor can reach another vendor's stores, documents, products or stock by guessing an id. The controllers take the user id from the session, which is the right pattern, but the services (`VendorOnboardingService`, `CatalogueService`) need a focused review and tests.
  - There was no dynamic testing, no review of the production proxy (it is not in the repository) and no review of server hardening at Afrihost.
  - Only the Identity, Vendors and Catalogue code exists today. Orders, payments, delivery and finance still need review when they are built.

## 2. What passed

| Area | Result |
|---|---|
| Secrets in the repository | None found: no keys, tokens or live credentials. `.gitignore` covers `.env`, `.pem`, `.pfx` and local settings |
| Dependencies (npm) | `npm audit`: 0 vulnerabilities in the customer, vendor and admin apps |
| Cross-site request forgery | Every state-changing endpoint (POST, PUT, DELETE) requires an anti-forgery token. A script check found none without one |
| Cookies | Server-side sessions with hashed, 256-bit random keys. Cookies use the `__Host-` prefix, HttpOnly, Secure and SameSite=Strict. Separate cookies for customers, vendors and administrators |
| Customer sign-in | Account lockout on repeated failures. A dummy password check keeps the response time the same whether or not the account exists. Log lines carry no email or password |
| Registration and codes | Registering an existing email gives the same response as a new one. Verification codes are 12 digits, stored as keyed hashes (HMAC-SHA256) with a guess limiter |
| Administrator access | Requires a two-step sign-in role. Inviting, disabling and role changes need the SuperAdministrator policy. Admin endpoints use their own rate limit, set by configuration |
| SQL | Parameterised. The two `ExecuteSqlRaw` calls interpolate a constant number only |
| File uploads | Size limit of 5 MB. The file contents (signature) must match the declared type. Files are stored outside the web root under random names. Downloads use `nosniff`, and documents download as attachments |
| Front end | No `dangerouslySetInnerHTML`, `innerHTML` or `eval`. No tokens in local storage. External links use `rel="noopener"` |
| Production start-up checks | The API refuses to start outside development without a data-protection certificate and valid SMTP settings. The legal and policy links must be HTTPS |

## 3. Findings

Severity is my judgement of risk if the code were deployed as it is.

| # | Severity | Finding | Fix by |
|---|---|---|---|
| S1 | Medium | Rate limits and client IP behind a reverse proxy | Before first deployment |
| S2 | Medium | No security response headers | Before first deployment |
| S3 | Medium | The API container runs as root | Before first deployment |
| S4 | Medium | A development database password is in the base configuration | Before first deployment |
| S5 | Medium | The CI workflow has no security checks | Phase 1 |
| S6 | Low | Rate limits cover only sign-in and onboarding | Before public launch |
| S7 | Low | Customer password rules are weaker than the admin design | Before public launch |
| S8 | Low | `AllowedHosts` accepts any host | Before first deployment |
| S9 | Low | A template controller is still public | Next change |
| S10 | Low | Upload content is stored as received and not virus-scanned | Before public launch |
| S11 | Low | Docker base images use floating tags | Phase 11 |
| S12 | Not rated | Parts of the review that were not completed: object-level access control and NuGet vulnerabilities | Before public launch |

### S1. Rate limits and client IP behind a reverse proxy (Medium)

- **Where:** `apps/backend/ShopZa.Api/Program.cs`, the `authentication` and `admin-authentication` rate-limit policies.
- **Issue:** each policy counts requests by `RemoteIpAddress`, and nothing reads `X-Forwarded-For`. Behind the Afrihost reverse proxy (ADR-0009) every visitor would share the proxy's address.
- **Impact:** one shared limit of 30 requests a minute on all customer and vendor sign-in endpoints, so normal traffic could lock everyone out. The limit would also give no protection against one attacker. `UseHttpsRedirection` can also loop behind a proxy that terminates TLS.
- **Fix:** trust `X-Forwarded-For` and `X-Forwarded-Proto` only from the proxy's network, set in configuration as `ReverseProxy:TrustedNetworks`, and run `UseForwardedHeaders` before the rate limiter. A change doing this exists in a working copy but is **not on `main`, not built and not tested**. Add an integration test that sends a forwarded header from a trusted and an untrusted address.

### S2. No security response headers (Medium)

- **Where:** nothing in the repository sets them, and the proxy configuration is not in the repository either.
- **Missing:** `Strict-Transport-Security`, `X-Content-Type-Options` (set only on file downloads), `X-Frame-Options` or `frame-ancestors`, `Content-Security-Policy`, `Referrer-Policy`, `Permissions-Policy`.
- **Impact:** weaker protection against clickjacking, content sniffing and script injection, and no protection against downgrade to HTTP.
- **Fix:** set the headers in the production proxy for the three web apps and in the API for its own responses. Start the content policy in report-only mode. Add the proxy configuration to `infrastructure/` so it is reviewed.

### S3. The API container runs as root (Medium)

- **Where:** `apps/backend/ShopZa.Api/Dockerfile` has no `USER` line.
- **Impact:** a flaw in the application gives the attacker root inside the container.
- **Fix:** add `USER $APP_UID` after the publish copy. This is in a working copy, **not on `main` and not tested**. Check that the app can write to its upload folders (see S10) once it no longer runs as root.

### S4. A development database password is in the base configuration (Medium)

- **Where:** `apps/backend/ShopZa.Api/appsettings.json` holds `Password=shopza_dev`. The compose file repeats it.
- **Impact:** the base file is what every environment inherits. A deployment that forgets to override the connection string starts with a known password.
- **Fix:** move the connection string to `appsettings.Development.json` and leave it empty in the base file. Make start-up fail outside development if it is missing or contains `shopza_dev`. Supply the production value from the server environment, never from the repository.

### S5. The CI workflow has no security checks (Medium)

- **Where:** `.github/workflows/ci.yml`.
- **Issue:** there is no `permissions:` block, so the workflow token gets the repository default. Actions are pinned to tags (`@v4`), not commit hashes. There is no dependency, secret or code scanning.
- **Fix:**
  - add `permissions: contents: read`;
  - add Dependabot for NuGet, npm, GitHub Actions and Docker;
  - add CodeQL for C# and TypeScript;
  - add a secret scanner such as gitleaks;
  - add steps that run `dotnet list package --vulnerable --include-transitive` and `npm audit --omit=dev`;
  - pin third-party actions to commit hashes;
  - turn on branch protection and required checks (readiness item A11).

### S6. Rate limits cover only sign-in and onboarding (Low)

- **Where:** the catalogue controllers (public and admin and vendor), the customer profile controller and the health endpoints have no rate limit.
- **Impact:** scraping and cheap denial of service against the public product and image endpoints.
- **Fix:** add a general per-address limit for public reads and a per-user limit for signed-in actions.

### S7. Customer password rules are weaker than the admin design (Low)

- **Where:** `options.Password.RequiredLength = 8` in `Program.cs`. There is no leaked-password check. The admin design asks for 12 characters and a leaked-password check.
- **Fix:** raise the customer minimum (for example to 10 or 12) and check new passwords against a breached-password list. Decide the vendor rule too. Keep the rule in one shared setting.

### S8. `AllowedHosts` accepts any host (Low)

- **Where:** `appsettings.json` has `"AllowedHosts": "*"`.
- **Impact:** the API answers requests for any host name. Email links already use configured origins, which limits the harm.
- **Fix:** list the real host names in production configuration.

### S9. A template controller is still public (Low)

- **Where:** `WeatherForecastController.cs` and `WeatherForecast.cs`.
- **Fix:** delete both, and remove any matching request from `ShopZa.Api.http`.

### S10. Upload content is stored as received (Low)

- **Where:** `VendorDocumentStorage` and `ProductImageStorage`.
- **Issue:** the files are checked for type and size but are not scanned for malware, and images are not re-encoded. PDFs can carry active content. Files go to `App_Data` inside the container, so they are lost when the container is replaced unless the folder is a volume, and they are not part of any backup yet.
- **Fix:** scan uploads (for example ClamAV) before an administrator can open them. Re-encode product images. Mount the storage folders on a persistent volume and include them in the backup plan (readiness item R11).

### S11. Docker base images use floating tags (Low)

- **Where:** the Dockerfile uses `dotnet/sdk:10.0` and `aspnet:10.0`, and compose uses `postgres:17`.
- **Fix:** pin versions, preferably by digest, and let Dependabot propose updates.

### S12. Not completed in this review (not rated)

- **Object-level access control:** review `VendorOnboardingService` and `CatalogueService`, and write tests that sign in as vendor A and try to read or change vendor B's application, documents, stores, products, images and stock by id. Do the same for customers (profile, sessions) and administrator-only actions.
- **NuGet vulnerabilities:** run `dotnet list package --vulnerable --include-transitive` on a developer machine, because the package feed was not reachable during this review.

## 4. Suggested order

1. S1, S3, S4, S8 and S9 are small changes. Do them first, with tests for S1.
2. S5, so every later change is checked automatically.
3. S2 together with the production proxy configuration.
4. S6, S7, S10 and S11 as the matching features are built.
5. Review object-level access control in the vendor and catalogue services, then repeat this review at the end of Phases 6, 7 and 9 when orders, payments and delivery exist, and before the penetration test (R7).

## 5. Retest

After the fixes, re-run: the build and all tests, `dotnet list package --vulnerable --include-transitive`, `npm audit` in each web app, the secret scan, and a check of the response headers on a running QA server.

## 6. Follow-up status

This review remains a snapshot of `main` at `259fa55`. Subsequent code status:

| Finding | Follow-up |
|---|---|
| S1 | Trusted forwarded headers are configured from `ReverseProxy:TrustedNetworks` and applied before the rate limiter. |
| S3 | The API container runs as the non-root `$APP_UID`. |
| S4 | `feature/phase-11-security-basics` moves the development connection string out of base settings and rejects a missing or `shopza_dev` production connection string. |
| S8 | `feature/phase-11-security-basics` uses an explicit development host list and rejects missing or wildcard production hosts; deployment must provide its real host names. |
| S9 | `feature/phase-11-security-basics` removes the public weather template endpoint and its sample request. |
| S5 | `feature/phase-11-security-scanning` adds least-privilege CI permissions, pinned actions, CodeQL, TruffleHog, Dependabot, and NuGet/npm vulnerability audits. Branch protection and required checks remain an administrator setting. |
| S11 | `feature/phase-11-pinned-images` pins .NET SDK/runtime and PostgreSQL images to current patch tags and verified OCI digests; Dependabot tracks Docker updates. |
| S12 (NuGet) | `dotnet list ... package --vulnerable --include-transitive` reported no vulnerable packages from the current sources. |
| S12 (object-level access) | `VendorOnboardingTests` checks cross-vendor application, document, and store access over HTTP; `CatalogueOwnershipTests` checks cross-vendor product, image, and inventory access. Existing customer profile/session and admin access tests cover their respective boundaries. |

S2, S6-S7, and S10 remain open; completing these code slices does not make the system production-ready.
