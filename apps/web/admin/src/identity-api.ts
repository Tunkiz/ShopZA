import { z } from 'zod'

export const credentialsSchema = z.object({
  email: z.string().trim().email('Enter a valid email address.').max(256),
  password: z.string().min(1, 'Enter your password.').max(128),
})
export const codeSchema = z.object({
  code: z.string().regex(/^(?:[0-9]{6}|[A-Za-z2-7]{26})$/, 'Enter a 6-digit authenticator code or an unused recovery code.')
    .transform(value => value.toUpperCase()),
})
export type Credentials = z.infer<typeof credentialsSchema>
export type Code = z.infer<typeof codeSchema>
export const adminSessionQueryKey = ['admin-session'] as const

export class AdminApiError extends Error {
  readonly status: number

  constructor(status: number) {
    super(`Request failed with status ${status}`)
    this.status = status
  }
}

export function createAdminInvitation(email: string, role: AdminUser['role'], reason: string) {
  return write('/api/v1/admin/users/invitations', 'POST', { email, role, reason }, 202)
}

export function requestAdminMfaRecovery(id: string, reason: string) {
  return write(`/api/v1/admin/users/${encodeURIComponent(id)}/mfa-recovery`, 'POST', { reason }, 202)
}

const enrollmentSchema = z.object({ email: z.string().email(), role: z.enum(['Administrator', 'SuperAdministrator']), authenticatorKey: z.string().min(1) })
const recoveryCodesSchema = z.object({ recoveryCodes: z.array(z.string().length(26)).length(10) })

export async function beginAdminInvitationEnrollment(data: { token: string; firstName: string; lastName: string; password: string }) {
  const response = await write('/api/v1/admin/auth/invitation/enrollment', 'POST', data, 200)
  return enrollmentSchema.parse(await response.json())
}

export async function confirmAdminInvitationEnrollment(data: { token: string; code: string }) {
  const response = await write('/api/v1/admin/auth/invitation/confirm', 'POST', data, 200)
  return recoveryCodesSchema.parse(await response.json())
}

const csrfSchema = z.object({ token: z.string().min(1) })

type AdminWriteData = Credentials | Code | { reason: string; role?: AdminUser['role'] } |
  { email: string; role: AdminUser['role']; reason: string } |
  { note?: string } |
  AdminCategoryRequest | AdminProductGroupRequest | { approved: boolean; reason: string | null } |
  { productGroupId: string | null } |
  { token: string; firstName: string; lastName: string; password: string } |
  { token: string; code: string }

async function write(path: string, method: 'POST' | 'PUT', data?: AdminWriteData, expectedStatus = 204): Promise<Response> {
  const csrfResponse = await fetch('/api/v1/admin/auth/antiforgery', { credentials: 'same-origin', cache: 'no-store' })
  if (!csrfResponse.ok) throw new AdminApiError(csrfResponse.status)
  const csrf = csrfSchema.parse(await csrfResponse.json())
  const response = await fetch(path, {
    method,
    credentials: 'same-origin',
    headers: {
      ...(data ? { 'Content-Type': 'application/json' } : {}),
      'X-CSRF-TOKEN': csrf.token,
    },
    body: data ? JSON.stringify(data) : undefined,
  })
  if (response.status !== expectedStatus) throw new AdminApiError(response.status)
  return response
}

export const beginAdminSignIn = (data: Credentials) => write('/api/v1/admin/auth/login', 'POST', data)
export const verifyAdminSignIn = (data: Code) => write('/api/v1/admin/auth/verify', 'POST', data)
export const signOutAdmin = () => write('/api/v1/admin/auth/logout', 'POST')

const adminUsersSchema = z.object({
  users: z.array(z.object({
    id: z.string().uuid(),
    firstName: z.string(),
    lastName: z.string(),
    email: z.string().nullable(),
    role: z.enum(['Administrator', 'SuperAdministrator']),
    twoFactorEnabled: z.boolean(),
    status: z.string(),
    lastSignIn: z.string().nullable(),
    isCurrentUser: z.boolean(),
    canChangeAccess: z.boolean(),
  })),
  page: z.number().int().positive(),
  hasMore: z.boolean(),
  canManage: z.boolean(),
  invitations: z.array(z.object({
    id: z.string().uuid(), email: z.string(), role: z.enum(['Administrator', 'SuperAdministrator']),
    expiresAt: z.string(),
  })).default([]),
})
export type AdminUser = z.infer<typeof adminUsersSchema>['users'][number]
export const adminUsersQueryKey = ['admin-users'] as const

export async function getAdminUsers(page: number, signal?: AbortSignal) {
  const response = await fetch(`/api/v1/admin/users?page=${page}`, {
    credentials: 'same-origin', cache: 'no-store', signal,
  })
  if (!response.ok) throw new AdminApiError(response.status)
  return adminUsersSchema.parse(await response.json())
}

export function changeAdminAccess(id: string, disabled: boolean, reason: string) {
  return write(`/api/v1/admin/users/${encodeURIComponent(id)}/${disabled ? 'disable' : 'enable'}`, 'POST', { reason })
}

export function changeAdminRole(id: string, role: AdminUser['role'], reason: string) {
  return write(`/api/v1/admin/users/${encodeURIComponent(id)}/role`, 'PUT', { role, reason })
}

export async function getAdminSession(signal?: AbortSignal): Promise<boolean> {
  const response = await fetch('/api/v1/admin/auth/session', {
    credentials: 'same-origin', cache: 'no-store', signal,
  })
  if (response.status === 204) return true
  if (response.status === 401) return false
  throw new AdminApiError(response.status)
}

const vendorDocumentSchema = z.object({
  id: z.string().uuid(), documentType: z.string(), fileName: z.string(), verificationStatus: z.string(),
  submittedAt: z.string(), reviewNote: z.string().nullable(), scanStatus: z.enum(['Pending', 'Clean', 'Failed']),
})
const storeAreaSchema = z.object({ areaType: z.string(), areaValue: z.string() })
const storeHoursSchema = z.object({ closed: z.boolean(), opensAt: z.string().nullable(), closesAt: z.string().nullable() })
const vendorStoreSchema = z.object({
  id: z.string().uuid(), name: z.string(), address: z.string(), city: z.string(), province: z.string(),
  postalCode: z.string().nullable(), phoneNumber: z.string(), mainCategory: z.string(),
  collectionEnabled: z.boolean(), status: z.string(), reviewReason: z.string().nullable(),
  operatingHours: z.record(z.string(), storeHoursSchema), serviceAreas: z.array(storeAreaSchema),
})
const vendorSummarySchema = z.object({
  id: z.string().uuid(), businessName: z.string(), tradingName: z.string(), contactPerson: z.string(),
  email: z.string(), status: z.string(), verificationStatus: z.string(), createdAt: z.string(),
  submittedAt: z.string().nullable(),
})
const vendorDetailSchema = z.object({
  id: z.string().uuid(), businessName: z.string(), tradingName: z.string(), registrationNumber: z.string(),
  vatNumber: z.string().nullable(), businessType: z.string(), contactPerson: z.string(), email: z.string(),
  phoneNumber: z.string(), businessAddress: z.string().nullable(), city: z.string(), province: z.string(),
  status: z.string(), verificationStatus: z.string(), agreementVersion: z.string(),
  agreementAcceptedAt: z.string().nullable(), submittedAt: z.string().nullable(), reviewedAt: z.string().nullable(),
  reviewReason: z.string().nullable(), documents: z.array(vendorDocumentSchema), stores: z.array(vendorStoreSchema),
})
export type AdminVendorSummary = z.infer<typeof vendorSummarySchema>
export type AdminVendorDetail = z.infer<typeof vendorDetailSchema>
export type AdminStore = z.infer<typeof vendorStoreSchema>

export async function getAdminVendors(status: string, signal?: AbortSignal): Promise<AdminVendorSummary[]> {
  const response = await fetch(`/api/v1/admin/vendors?status=${encodeURIComponent(status)}`, {
    credentials: 'same-origin', cache: 'no-store', signal,
  })
  if (!response.ok) throw new AdminApiError(response.status)
  return z.array(vendorSummarySchema).parse(await response.json())
}

export async function getAdminVendor(id: string, signal?: AbortSignal): Promise<AdminVendorDetail> {
  const response = await fetch(`/api/v1/admin/vendors/${encodeURIComponent(id)}`, {
    credentials: 'same-origin', cache: 'no-store', signal,
  })
  if (!response.ok) throw new AdminApiError(response.status)
  return vendorDetailSchema.parse(await response.json())
}

export async function getAdminStores(status: string, signal?: AbortSignal): Promise<AdminStore[]> {
  const response = await fetch(`/api/v1/admin/stores?status=${encodeURIComponent(status)}`, {
    credentials: 'same-origin', cache: 'no-store', signal,
  })
  if (!response.ok) throw new AdminApiError(response.status)
  return z.array(vendorStoreSchema).parse(await response.json())
}

export const verifyVendorDocument = (vendorId: string, documentId: string) =>
  write(`/api/v1/admin/vendors/${encodeURIComponent(vendorId)}/documents/${encodeURIComponent(documentId)}/verify`,
    'POST', { note: '' })
export const rejectVendorDocument = (vendorId: string, documentId: string, note: string) =>
  write(`/api/v1/admin/vendors/${encodeURIComponent(vendorId)}/documents/${encodeURIComponent(documentId)}/reject`,
    'POST', { note })
export const approveVendor = (vendorId: string) =>
  write(`/api/v1/admin/vendors/${encodeURIComponent(vendorId)}/approve`, 'POST')
export const rejectVendor = (vendorId: string, reason: string) =>
  write(`/api/v1/admin/vendors/${encodeURIComponent(vendorId)}/reject`, 'POST', { reason })
export const approveStore = (storeId: string) =>
  write(`/api/v1/admin/stores/${encodeURIComponent(storeId)}/approve`, 'POST')
export const rejectStore = (storeId: string, reason: string) =>
  write(`/api/v1/admin/stores/${encodeURIComponent(storeId)}/reject`, 'POST', { reason })

export type AdminCategory = {
  id: string; parentCategoryId: string | null; name: string; description: string | null;
  slug: string; isActive: boolean; displayOrder: number
}
export type AdminCategoryRequest = {
  name: string; description: string | null; parentCategoryId: string | null;
  isActive: boolean; displayOrder: number
}
export type AdminProductGroup = {
  id: string; name: string; gtin: string | null; categoryId: string; categoryName: string;
  productCount: number; createdAt: string
}
export type AdminProductGroupRequest = { name: string; gtin: string | null; categoryId: string }
export type AdminCatalogueProduct = {
  id: string; storeId: string; storeName: string; vendorName: string; categoryId: string; categoryName: string;
  productGroupId: string | null; suggestedProductGroupId: string | null; suggestedProductGroupName: string | null;
  name: string; sku: string; gtin: string | null; price: number; status: string; reviewReason: string | null;
  weightKg: number | null; packedLengthCm: number | null; packedWidthCm: number | null; packedHeightCm: number | null;
  collectionOnly: boolean; hasParcelDetails: boolean;
  images: { id: string; url: string | null; displayOrder: number; isPrimary: boolean; scanStatus: 'Pending' | 'Clean' | 'Failed' }[]; updatedAt: string
}

async function getAdminCatalogueData<T>(path: string, signal?: AbortSignal): Promise<T> {
  const response = await fetch(path, {
    credentials: 'same-origin', cache: 'no-store', signal,
  })
  if (!response.ok) throw new AdminApiError(response.status)
  return await response.json() as T
}

export const getAdminCategories = (signal?: AbortSignal) =>
  getAdminCatalogueData<AdminCategory[]>('/api/v1/admin/categories', signal)

export const getAdminCatalogueProducts = (status: string, signal?: AbortSignal) =>
  getAdminCatalogueData<AdminCatalogueProduct[]>(
    `/api/v1/admin/products${status ? `?status=${encodeURIComponent(status)}` : ''}`, signal)

export const getAdminProductsMissingParcelDetails = (signal?: AbortSignal) =>
  getAdminCatalogueData<{ count: number }>('/api/v1/admin/products/parcel-details-needed-count', signal)

export const getAdminProductGroups = (signal?: AbortSignal) =>
  getAdminCatalogueData<AdminProductGroup[]>('/api/v1/admin/product-groups', signal)

export const createAdminCategory = (data: AdminCategoryRequest) =>
  write('/api/v1/admin/categories', 'POST', data, 201)
export const updateAdminCategory = (id: string, data: AdminCategoryRequest) =>
  write(`/api/v1/admin/categories/${encodeURIComponent(id)}`, 'PUT', data)
export const reviewAdminProduct = (id: string, approved: boolean, reason: string | null) =>
  write(`/api/v1/admin/products/${encodeURIComponent(id)}/review`, 'POST', { approved, reason })
export const createAdminProductGroup = (data: AdminProductGroupRequest) =>
  write('/api/v1/admin/product-groups', 'POST', data, 201)
export const updateAdminProductGroup = (id: string, data: AdminProductGroupRequest) =>
  write(`/api/v1/admin/product-groups/${encodeURIComponent(id)}`, 'PUT', data)
export const assignAdminProductGroup = (productId: string, productGroupId: string | null) =>
  write(`/api/v1/admin/products/${encodeURIComponent(productId)}/group`, 'PUT', { productGroupId })
