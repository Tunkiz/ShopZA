# 8. Reviews module

Status: **screens approved 22 December 2026 (D35); open points settled 26 December 2026 (D37); technical design approved.** Upload safeguards: [09 Upload safeguards](09-upload-safeguards.md). The screens are in the prototype ([customer screens 2b](../design/customer-screens.md), [admin portal 4c](../design/admin-portal.md), [vendor portal 4b](../design/vendor-portal.md)). Nothing here is built. The specification (section 3.15) only says: verified customers, linked to a product and a customer, moderated, vendors cannot change them. The remaining rules below follow those requirements and the approved prototype.

## 1. Rules

1. **Verified purchase only.** A customer can review a product only from an order line that belongs to them and whose vendor order has been delivered (or collected), for 90 days after delivery. A refunded or returned line can still be reviewed; a cancelled line cannot. One review for each order line (D37).
2. **Shown to everyone only after an administrator approves it.** A new review, and any later edit, is checked first.
3. **Vendors cannot change or remove reviews.** They can read reviews of purchases from their stores and report a review to ShopZA.
4. **Reviews belong to the product, not one store.** The product page compares stores, so the reviews of every store's buyers are shown together. Each review records the store it was bought from and shows it.
5. **Customer photos are optional** and are checked by an administrator like the text. An administrator can approve the text and leave the photos out.
6. **The customer is shown as first name and initial** ("Thandi M."), stored as a snapshot when the review is sent.
7. **Hidden reviews leave the rating average and the lists.** Hiding is reversible. Rejecting a review gives the customer a reason and lets them change it and send it again.

## 2. Where it sits

| Item | Design |
|---|---|
| Module | Reviews, schema `reviews`, code under `ShopZa.<Layer>.Reviews` ([module catalogue](02-module-catalogue.md)) |
| Phase | Proposed Phase 9a, after delivery exists (see the [roadmap](../process/implementation-roadmap.md)) |
| Needs first | Security finding S10 closed ([09](09-upload-safeguards.md)) (image re-encoding, location data removal, malware scan, persistent storage), delivered orders (Phase 8 and 9) |
| Tables | `Reviews`, `ReviewEdits`, `ReviewPhotos`, `ReviewReports`, `ProductRatingSummaries` ([schema additions](../database/schema-additions-since-spec-v1.2.md)) |
| Calls | Orders (is this line delivered and owned by this customer?), Catalogue (product and group), Stores (store name). Discovery reads rating summaries from Reviews (read only) |
| Events published | `ReviewSubmitted`, `ReviewApproved`, `ReviewRejected`, `ReviewHidden`, `ReviewShown` |
| Events consumed | `ProductGroupChanged` (rebuild summaries), `VendorOrderDelivered` through `DeliveryStatusChanged` (nothing stored; the eligibility check asks Orders) |

## 3. Review lifecycle

```
(customer sends) -> Pending -> Approved <-> Hidden
                       |           |
                       |           +-- customer edits -> pending edit (approved version stays visible)
                       +-- Rejected -> customer edits and sends -> Pending
Customer delete: any state -> removed (soft delete, kept for the audit log)
```

- **Approve**: published, counted in the summary. **Approve text only**: published, photos set to Removed, reason recorded, customer told. **Reject**: category plus a message the customer sees. **Hide**: reason required, customer not told. **Show again**: back to Approved.
- Editing a published review creates a **pending edit**. The approved version stays visible and counted until an administrator approves the edit, which then replaces it; rejecting the edit keeps the approved version and tells the customer why (D37). Only one pending edit exists at a time.
- Every moderation action writes an audit entry (who, what, reason) in Administration's audit log.

## 4. Photo pipeline

A review photo is user-uploaded content shown publicly, so it follows the upload rules in [04 Security](04-security.md) and closes S10 first.

1. **Upload** (`POST /api/v1/reviews/photos`, signed-in customer, rate limited): check size and the declared type; read the file's real type from its bytes; accept JPEG, PNG and WebP only. Limits (decided, D37): 4 photos, 5 MB each.
2. **Process** before saving: decode and **re-encode** the image (this drops embedded scripts and metadata), **remove location and camera data**, cap the pixel size, produce a display size and a thumbnail. Reject files that fail to decode.
3. **Scan** for malware. A photo is not usable until its scan status is Clean.
4. **Store** under a random name outside any public path, on persistent storage that is backed up (not the container's `App_Data`). Public pages receive the image through a controlled path that serves only photos of Approved reviews.
5. **Attach** to the review when the customer sends it. Photos uploaded but never attached are deleted after 24 hours.
6. **Moderate**: the administrator sees every photo. Photos of other people's faces or personal details are removed with "Approve text only".
7. **Delete**: removing a review or a photo removes the stored files (personal information rules, [compliance register](../process/compliance-register.md) P11).

## 5. API additions (proposed)

All under `/api/v1`. Customer routes return only the customer's own data. Money and ids follow [ADR-0011](../decisions/0011-money-vat-and-identifiers.md).

| Method | Path | Access | Notes |
|---|---|---|---|
| GET | `/products/{id}/reviews` | Public | Paged. `sort` (newest, highest, lowest), `rating`, `hasPhotos`. Approved reviews only, for the product's whole group |
| GET | `/products/{id}/reviews/summary` | Public | Average, count, count per star, count with photos |
| GET | `/review-photos/{id}` and `/review-photos/{id}/thumb` | Public | Only photos of Approved reviews |
| GET | `/orders/{orderId}/items/{itemId}/review` | Customer (own data only) | Eligibility, existing review and status |
| POST | `/reviews/photos` | Customer | Upload one photo; returns a temporary id. Rate limited |
| DELETE | `/reviews/photos/{id}` | Customer (own data only) | Before the review is sent |
| POST | `/reviews` | Customer | **Idempotency-Key**. Body: order item id, rating, title, text, photo ids. 409 if the line already has a review |
| PUT | `/reviews/{id}` | Customer (own data only) | Edit; creates a pending edit, the approved version stays visible |
| DELETE | `/reviews/{id}` | Customer (own data only) | |
| POST | `/reviews/{id}/report` | Customer | Reason and details |
| GET | `/vendor/reviews` | Vendor (own stores only) | Reviews of purchases from the vendor's stores; product filter; summary |
| POST | `/vendor/reviews/{id}/report` | Vendor (own stores only) | Reason (category) and details required |
| GET | `/admin/reviews` | Administrator, SuperAdministrator | Status, product, report filters |
| GET | `/admin/reviews/{id}` | Administrator, SuperAdministrator | Text, photos, order, checks, reports |
| POST | `/admin/reviews/{id}/approve` | Administrator, SuperAdministrator | |
| POST | `/admin/reviews/{id}/approve-text-only` | Administrator, SuperAdministrator | Reason required |
| POST | `/admin/reviews/{id}/reject` | Administrator, SuperAdministrator | Category and customer message required |
| POST | `/admin/reviews/{id}/hide` and `/show` | Administrator, SuperAdministrator | Hide needs a reason |

## 6. Automatic checks (help the administrator, never decide)

Phone number, email address or link in the text; blocked words; near-copy of another review; many reviews from one customer in a short time. The result is shown on the check screen. Photos are not judged automatically beyond the safety steps in section 4.

## 7. Authorisation tests required

- A customer cannot review an order line that is not theirs, is not delivered, or already has a review.
- A customer cannot read or change another customer's review or photos.
- A vendor sees only reviews of purchases from their own stores and cannot change, hide or delete one.
- Pending, Rejected and Hidden reviews and their photos never reach a public endpoint.
- Only an administrator can approve, reject or hide; every action is audited.
- Upload tests: wrong type with a correct extension, oversized file, corrupt image, image with location data (data is gone from the stored copy), file that fails the scan.
- Rating summaries stay correct after approve, hide, edit, delete and a product group change.

## 8. Privacy and abuse

- Photos and names are personal information ([compliance register](../process/compliance-register.md) P11). The customer is told what will be shown, and that location data is removed.
- A review must not be paid for or written by the store ("incentivised" or fake reviews): see compliance register L5 for the legal check by a lawyer. Customer and vendor reports exist for this.
- Retention and what happens to a review when the customer deletes their account (suggestion: de-identify the name, keep the text) are decided with P5 and P6.

## 9. Decisions (settled 26 December 2026, D37)

1. Designs approved (D35).
2. Photos: up to 4 per review, 5 MB each, JPG, PNG or WebP.
3. No vendor replies at launch.
4. A delivered line can be reviewed for 90 days after delivery, including a refunded or returned line. A cancelled line cannot be reviewed.
5. An edited published review keeps its approved version visible until the edit is approved.
6. Store-collection orders count once marked collected (assumed by default; change it if you disagree).

Open, outside this module: the legal check of review practices (compliance register L5) and retention (P6).
