# 9. Upload safeguards (closes security finding S10)

Status: **design approved 26 December 2026; implementation incomplete.** Current uploads use a shared content processor and `IFileStore`; they are scanned before use and images are re-encoded, with byte-derived types, EXIF orientation, bounded scanner responses and thumbnail deletion. Vendor-document and product-image requests share a PostgreSQL-backed limit of 30 attempts per account per minute. When the scanner is unavailable, uploads are stored privately as `Pending` and retried; each account is limited to 20 pending uploads and pending files expire after 24 hours. Target-row locks synchronize enqueue, retry and review transitions, and stale uploads are rejected. Deleted records enqueue their files for asynchronous removal, while old orphaned files are cleaned up under a shared storage lock. The scanner was tested with a real ClamAV service and the EICAR test file. Database migrations quarantine existing upload records and add rate-limit, retry and file-deletion tables, and the explicit `migrate-uploads` command scans and processes legacy uploads before serving. Neither migrations nor command have been applied to a deployment merely by adding the code. Deployment backups, restore drills and remaining acceptance tests are still required. Do not treat S10 as closed. It covers vendor documents, product images and (from Phase 9a) customer review photos. Source: [security review S10](../process/security-review-2026-12-20.md), [04 Security](04-security.md), [Reviews module](08-reviews-module.md).

## 1. What exists today and what is missing

`ProductImageStorage` and `VendorDocumentStorage` accept listed types identified from file bytes, enforce a 5 MB limit, use random names and keep files outside the web root. The following original gaps motivated S10; only new uploads have the scanning and processing safeguards so far:

| Gap | Risk |
|---|---|
| Existing images may be stored exactly as received | Hidden data in the file (including phone location) goes public; malformed images can attack image viewers |
| Existing files have not been scanned | A PDF or image with a payload reaches an administrator who opens it |
| Persistent storage and backup need deployment verification | Files can disappear when the container is replaced or be lost without a tested backup |
| No upload quota or cleanup | Storage can be filled by one account; abandoned uploads stay forever |

## 2. Safeguards (approved target)

One shared upload pipeline in the Platform module (`IFileStore` plus the steps below), used by every feature, so a fix is made once.

| # | Safeguard | Rule |
|---|---|---|
| U1 | Request limits | Reject oversized requests before reading them (server body limit and form limit), 5 MB per image, per-feature limit on file count |
| U2 | Type from the bytes | Accept JPEG, PNG and WebP (images) and PDF, JPEG, PNG (vendor documents) only. Read the real type from the file's first bytes; the declared type and extension are ignored |
| U3 | Decode and re-encode images | Decode the image fully, reject if it fails, cap the size (example: 25 megapixels, to stop decompression bombs), apply the camera rotation, then write a **new** file. Product and review images: display size (example: 2000 px longest side) and thumbnail (example: 400 px) |
| U4 | Remove metadata | The new file carries no EXIF, GPS, camera, colour-profile text or comments |
| U5 | Malware scan | Every file is scanned before use. Scanner: ClamAV running as its own container on the internal network, signatures updated automatically. If the scanner is down the file stays `Pending` and is retried; it is never treated as clean |
| U6 | Not usable until clean | Status `Pending`, `Clean` or `Failed`. Only `Clean` files can be opened by an administrator, shown publicly or attached. `Failed` files are deleted and logged |
| U7 | Safe storage | Random names, outside any public path, on a persistent volume that is not part of the container. Stored through `IFileStore`, so moving to object storage later changes one class |
| U8 | Safe serving | Served only through authorised endpoints (public only for approved review photos and live product images); `Content-Type` from our own re-encoded type; `X-Content-Type-Options: nosniff`; documents are downloaded, not rendered in the page; cache headers set per kind |
| U9 | Quotas and cleanup | Upload rate limit per account; cap on unattached uploads per account (example: 20); unattached files deleted after 24 hours; files deleted when their record is deleted |
| U10 | Backup and restore | The upload volume is in the nightly backup and in the restore drill ([05 Infrastructure](05-infrastructure-and-environments.md)). Files are never the only copy of a record: the database row says what each file is |
| U11 | Existing files | A one-off job scans and re-encodes the images already stored before launch; documents are scanned |
| U12 | Non-root | The API runs as a non-root user (S3). The upload volume is writable by that user only |

Examples in brackets are starting values, tuned during build.

## 3. Choices made for you (change them if you disagree)

- **Scanner: ClamAV.** It is free and widely used. It needs a container with roughly 1 to 2 GB of memory for its signature database (to be checked against the server size from Afrihost, C1). If the server is too small, a hosted scanning service is the alternative; it sends files to a third party, which adds a POPIA operator agreement (P9).
- **Image library:** the build picks a maintained library with a licence that allows commercial use, after checking the licence terms and its security update history, and records the choice in a short ADR. Candidates include SkiaSharp and Magick.NET.
- **Storage:** a dedicated folder on the server mounted into the API container, nightly backup, in line with ADR-0009. No separate object storage at launch.

## 4. Build order

1. **Shared pipeline** (U1 to U10, U12) with product images and vendor documents moved onto it. Do this next to the catalogue work, before any real vendor documents are loaded; it is also required before launch.
2. **Existing files** (U11), before launch.
3. **Review photos** use the same pipeline in Phase 9a, with the extra rules in the [Reviews module](08-reviews-module.md) section 4.

### Migrating existing uploads

1. Stop upload writes and take a verified backup of the database and both upload directories before deploying. Invalid or infected legacy files are deleted by the migration command; their records remain `Failed`.
2. Ensure `ProductImages:StoragePath` and `VendorDocuments:StoragePath` point to the directories containing the existing files, including after any move to persistent storage. Do not expose these directories as static files.
3. Apply the database migration and deploy the API version that checks `ScanStatus` to **all** instances before allowing requests. The schema migration marks all existing image and document records `Pending`; only `Clean` records are served or count towards submission and approval.
4. With the database, storage paths and ClamAV configured as for the API, run `dotnet ShopZa.Api.dll migrate-uploads` in the deployment environment. It scans and re-encodes pending images, scans documents, swaps their references and marks successful records `Clean`. The command does not start the web server.
5. A missing file stays `Pending`; a file that fails validation becomes `Failed`. The command exits nonzero while any such files remain, and it aborts on scanner or storage errors. Investigate logs without exposing document contents, restore missing files from backup or have the owner re-upload failed ones, then rerun the command. Applicants and approved vendors can replace failed or rejected documents; replacements must be scanned and reviewed again. An approved vendor's approval and selling eligibility are not automatically changed during remediation; its verification status is shown as pending or rejected until the required clean documents are verified. Vendors can replace failed product images, including when the product has reached its image limit. Rerunning skips clean records. Scanner outages do not make a file clean.

The command operates on the configured storage paths, not a separate legacy path. Old API versions do not enforce scan status, so do not roll back to one while the data is quarantined. Configure `Uploads:QuarantinePath` outside the web root on a private persistent volume writable by the non-root API user; back up this directory alongside the database and clean-upload directories. Product images, vendor documents and quarantine must use distinct directories. The retry worker polls every 30 seconds; its cleanup expires pending entries after 24 hours, processes queued file deletions, removes failed raw files and eventually removes old orphaned files. Monitor worker errors and the `platform.UploadFileDeletions` backlog; removal is asynchronous, not immediate. A fully rehearsed backup/restore procedure is still required.

A local Podman check verified that a synthetic file in a fresh named volume survives replacing the container and a tar copy into another fresh volume. A separate disposable application-level drill dumps and restores PostgreSQL and copies the test upload directories, then signs in and retrieves the restored private document and product image. These checks do not verify a deployment backup, encrypted off-site copy, production restore, or consistency during concurrent writes.

### Browser upload test

The opt-in `BrowserUploadsAreScannedPrivateAndServedToTheirOwner` integration test starts its own loopback API and vendor dev server on dynamic ports. Set `SHOPZA_BROWSER_UPLOAD_E2E=1`, `SHOPZA_TEST_CONNECTION` to a **disposable isolated PostgreSQL database**, and `SHOPZA_TEST_CLAMAV_PORT` to a running ClamAV instance, then run `dotnet test tests/ShopZa.IntegrationTests --filter FullyQualifiedName~BrowserUploadsAreScannedPrivateAndServedToTheirOwner`. It exercises document and product-image uploads, removal of synthetic GPS EXIF metadata from the stored image, thumbnail and served image, clean downloads, EICAR rejection, another account's access denial, approved-vendor document replacement, and pending status followed by automatic retry after a simulated scanner outage. It uses a test-only non-secure antiforgery cookie and assigns test client addresses on loopback; it does not validate production TLS. Node dependencies for the vendor app and `tests/e2e`, plus Playwright Chromium, must already be installed.

On Windows, use Node.js 24.16 or newer in the 24.x line, or Node.js 26.1 or newer. Older releases, including 22.x, 25.x and 26.0, lack the [libuv Windows fix](https://github.com/nodejs/node/pull/62561) for a [loopback crash](https://github.com/nodejs/node/issues/63620) that can terminate this test without an error message. The browser journey rejects those releases rather than retrying or hiding the failure.

To additionally run the local restore drill, set `SHOPZA_RESTORE_POSTGRES_CONTAINER` to the Podman PostgreSQL container serving that test connection. The source database name must start with `shopza_s10_`; the configured database user must be able to create and drop a disposable database and run `pg_dump` and `pg_restore` inside the container. The drill creates and deletes its own restored database and temporary files. It does not configure or test production backups.

### Local container replacement test

The opt-in `ProductLifecyclePublishesApprovedListingAndKeepsPriceAndStockImmediate` integration test can also serve a synthetic uploaded product image from two successive non-root Podman API containers using the same disposable volume. Publish the current API with `dotnet publish apps/backend/ShopZa.Api --no-restore -o <temporary-directory>`, and set `SHOPZA_PODMAN_PUBLISH_PATH` to that directory, `SHOPZA_PODMAN_NETWORK` to the network for an isolated test database, and `SHOPZA_PODMAN_POSTGRES_HOST` to the database's address on that network. Set `SHOPZA_TEST_CONNECTION` to the disposable `shopza_s10_` database, then run `dotnet test tests/ShopZa.IntegrationTests --filter FullyQualifiedName~ProductLifecyclePublishesApprovedListingAndKeepsPriceAndStockImmediate`. The locally available `mcr.microsoft.com/dotnet/aspnet:10.0` image is required. The test removes its own containers and volume; it does not replace shared services. It checks one public image over local HTTP, not every file, production TLS, or a deployed environment.

## 5. S10 is closed when

- An image with GPS data is uploaded and the stored and served copies have none.
- A file with the wrong content but a correct extension is refused; a corrupt image is refused; an oversized pixel count is refused.
- The standard anti-malware test file is refused and logged.
- With the scanner stopped, uploads stay `Pending` and cannot be opened.
- After the API container is replaced, every file is still served; after a restore from backup, the same files are back.
- Another user cannot open a private file; a non-approved review photo is not reachable from a public address.
- Integration tests cover each of the above, and the readiness checklist items S10 and B1 to B2 are marked done.
