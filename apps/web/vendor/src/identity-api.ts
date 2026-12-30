export class ApiError extends Error {
  readonly status: number

  constructor(status: number) {
    super(`Request failed with status ${status}`)
    this.status = status
  }
}

type Registration = {
  firstName: string; lastName: string; email: string; phoneNumber: string; password: string;
  accepted: boolean; termsUrl: string; termsVersion: string; privacyUrl: string; privacyVersion: string;
  consentText: string; consentVersion: string;
}
type RequestData = { email: string; password: string } | { email: string } |
  { userId: string; token: string; password: string } | { userId: string; token: string } | Registration |
  { code: string } | { password: string } | { reason: string }

export async function post(path: string, data?: RequestData, expectedStatus: number | number[] = 204) {
  return write(`/api/v1/vendors/auth/${path}`, data, expectedStatus)
}

export async function postRegistration(path: string, data: RequestData, expectedStatus: number) {
  return write(`/api/v1/vendors/registration${path ? `/${path}` : ''}`, data, expectedStatus)
}

async function write(
  path: string, data: unknown, expectedStatus: number | number[],
  method: 'POST' | 'PUT' | 'DELETE' = 'POST',
) {
  const csrfResponse = await fetch('/api/v1/vendors/auth/antiforgery', { credentials: 'same-origin', cache: 'no-store' })
  if (!csrfResponse.ok) throw new ApiError(csrfResponse.status)
  const csrf: unknown = await csrfResponse.json()
  if (typeof csrf !== 'object' || csrf === null || !('token' in csrf) || typeof csrf.token !== 'string' || !csrf.token)
    throw new Error('Invalid antiforgery response')
  const formData = data instanceof FormData
  const response = await fetch(path, {
    method,
    credentials: 'same-origin',
    headers: { ...(data && !formData ? { 'Content-Type': 'application/json' } : {}), 'X-CSRF-TOKEN': csrf.token },
    body: data ? (formData ? data : JSON.stringify(data)) : undefined,
  })
  if (!(Array.isArray(expectedStatus) ? expectedStatus : [expectedStatus]).includes(response.status))
    throw new ApiError(response.status)
  return response
}

export type StoreArea = { areaType: 'Province' | 'City' | 'Suburb' | 'PostalCode' | 'RadiusKm'; areaValue: string }
export type StoreOpeningHours = { closed: boolean; opensAt: string | null; closesAt: string | null }
export type VendorDocument = {
  id: string; documentType: string; fileName: string; verificationStatus: string;
  submittedAt: string; reviewNote: string | null; scanStatus: 'Pending' | 'Clean' | 'Failed'
}
export type VendorStore = {
  id: string; name: string; address: string; city: string; province: string; postalCode: string | null;
  phoneNumber: string; mainCategory: string; collectionEnabled: boolean; status: string;
  reviewReason: string | null; operatingHours: Record<string, StoreOpeningHours>; serviceAreas: StoreArea[]
}
export type VendorApplication = {
  id: string; status: string; verificationStatus: string; businessName: string; tradingName: string;
  registrationNumber: string; vatNumber: string | null; businessType: string; contactPerson: string;
  email: string; phoneNumber: string; businessAddress: string | null; city: string; province: string;
  reviewReason: string | null; submittedAt: string | null; documents: VendorDocument[]; firstStore: VendorStore | null
}
export type VendorApplicationDraft = {
  businessName: string; tradingName: string; registrationNumber: string; vatNumber: string;
  businessType: string; contactPerson: string; email: string; phoneNumber: string;
  businessAddress: string; city: string; province: string;
  firstStore: {
    name: string; address: string; city: string; province: string; postalCode: string; phoneNumber: string;
    mainCategory: string; collectionEnabled: boolean; operatingHours: Record<string, StoreOpeningHours>;
    serviceAreas: StoreArea[]
  } | null
}
export type VendorStoreRequest = Omit<VendorStore, 'id' | 'status' | 'reviewReason'>

export async function getVendorApplication(signal?: AbortSignal): Promise<VendorApplication | null> {
  const response = await fetch('/api/v1/vendors/me', {
    credentials: 'same-origin', cache: 'no-store', signal,
  })
  if (response.status === 404) return null
  if (!response.ok) throw new ApiError(response.status)
  return await response.json() as VendorApplication
}

export async function getVendorAgreement(signal?: AbortSignal): Promise<{ version: string }> {
  const response = await fetch('/api/v1/vendors/me/agreement', {
    credentials: 'same-origin', cache: 'no-store', signal,
  })
  if (!response.ok) throw new ApiError(response.status)
  return await response.json() as { version: string }
}

export async function saveVendorDraft(data: VendorApplicationDraft): Promise<VendorApplication> {
  const response = await write('/api/v1/vendors/me', data, 200, 'PUT')
  return await response.json() as VendorApplication
}

export async function submitVendorApplication(agreementVersion: string) {
  return write('/api/v1/vendors/me/submit', { agreementVersion }, 204)
}

export async function uploadVendorDocument(documentType: string, file: File) {
  const form = new FormData()
  form.append('documentType', documentType)
  form.append('file', file)
  return write('/api/v1/vendors/me/documents', form, [200, 202])
}

export async function getVendorStores(signal?: AbortSignal): Promise<VendorStore[]> {
  const response = await fetch('/api/v1/vendors/me/stores', {
    credentials: 'same-origin', cache: 'no-store', signal,
  })
  if (!response.ok) throw new ApiError(response.status)
  return await response.json() as VendorStore[]
}

export async function createVendorStore(data: VendorStoreRequest): Promise<VendorStore> {
  const response = await write('/api/v1/vendors/me/stores', data, 202)
  return await response.json() as VendorStore
}

export async function updateVendorStore(id: string, data: VendorStoreRequest): Promise<VendorStore> {
  const response = await write(`/api/v1/vendors/me/stores/${encodeURIComponent(id)}`, data, 202, 'PUT')
  return await response.json() as VendorStore
}

export type CatalogueCategory = {
  id: string; parentCategoryId: string | null; name: string; description: string | null;
  slug: string; isActive: boolean; displayOrder: number
}
export type CatalogueProductImage = {
  id: string; url: string | null; displayOrder: number; isPrimary: boolean; scanStatus: 'Pending' | 'Clean' | 'Failed'
}
export type VendorProduct = {
  id: string; storeId: string; storeName: string; categoryId: string; categoryName: string;
  productGroupId: string | null; suggestedProductGroupId: string | null; suggestedProductGroupName: string | null;
  name: string; slug: string; description: string; sku: string; gtin: string | null; brand: string | null;
  price: number; compareAtPrice: number | null; vatCategory: string; status: string; reviewReason: string | null;
  weightKg: number | null; packedLengthCm: number | null; packedWidthCm: number | null; packedHeightCm: number | null;
  collectionOnly: boolean; hasParcelDetails: boolean;
  images: CatalogueProductImage[]; createdAt: string; updatedAt: string
}
export type VendorProductRequest = {
  storeId: string; categoryId: string; name: string; description: string; sku: string;
  gtin: string | null; brand: string | null; price: number; compareAtPrice: number | null;
  vatCategory: 'Standard' | 'ZeroRated' | 'Exempt'; weightKg: number | null;
  packedLengthCm: number | null; packedWidthCm: number | null; packedHeightCm: number | null;
  collectionOnly: boolean
}
export type VendorInventory = {
  id: string; productId: string; storeId: string; storeName: string; productName: string;
  gtin: string | null; price: number; physicalQuantity: number; reservedQuantity: number;
  availableQuantity: number; productStatus: string; updatedAt: string
}

async function getCatalogueJson<T>(path: string, signal?: AbortSignal): Promise<T> {
  const response = await fetch(path, {
    credentials: 'same-origin', cache: 'no-store', signal,
  })
  if (!response.ok) throw new ApiError(response.status)
  return await response.json() as T
}

export const getCatalogueCategories = (signal?: AbortSignal) =>
  getCatalogueJson<CatalogueCategory[]>('/api/v1/categories', signal)

export const getVendorProducts = (signal?: AbortSignal) =>
  getCatalogueJson<VendorProduct[]>('/api/v1/vendors/me/products', signal)

export const getVendorInventory = (signal?: AbortSignal) =>
  getCatalogueJson<VendorInventory[]>('/api/v1/vendors/me/inventory', signal)

export async function createVendorProduct(data: VendorProductRequest): Promise<VendorProduct> {
  const response = await write('/api/v1/vendors/me/products', data, 201)
  return await response.json() as VendorProduct
}

export async function updateVendorProduct(id: string, data: VendorProductRequest): Promise<VendorProduct> {
  const response = await write(`/api/v1/vendors/me/products/${encodeURIComponent(id)}`, data, 200, 'PUT')
  return await response.json() as VendorProduct
}

export const submitVendorProduct = (id: string) =>
  write(`/api/v1/vendors/me/products/${encodeURIComponent(id)}/submit`, undefined, 204)

export const archiveVendorProduct = (id: string) =>
  write(`/api/v1/vendors/me/products/${encodeURIComponent(id)}`, undefined, 204, 'DELETE')

export async function uploadVendorProductImage(id: string, file: File) {
  const form = new FormData()
  form.append('file', file)
  const response = await write(`/api/v1/vendors/me/products/${encodeURIComponent(id)}/images`, form, [200, 202])
  return await response.json() as CatalogueProductImage
}

export const updateVendorInventory = (
  id: string, data: { physicalQuantity: number; price: number; reason: string },
) => write(`/api/v1/vendors/me/inventory/${encodeURIComponent(id)}`, data, 204, 'PUT')

export type VendorOrderStatus =
  | 'PendingPayment' | 'PaymentFailed' | 'AwaitingVendorAcceptance' | 'Accepted'
  | 'Preparing' | 'ReadyForCollection' | 'Collected' | 'OutForDelivery'
  | 'Delivered' | 'DeliveryFailed' | 'Rejected' | 'Cancelled' | 'RefundPending' | 'Refunded'

export type VendorOrderSummary = {
  vendorOrderId: string
  vendorOrderNumber: string
  orderNumber: string
  storeName: string
  deliveryMethod: string
  status: VendorOrderStatus
  subtotal: number
  createdAt: string
}

export type VendorOrderList = {
  items: VendorOrderSummary[]
  page: number
  pageSize: number
  totalCount: number
}

export type VendorOrder = VendorOrderSummary & {
  storeId: string
  deliveryFee: number
  acceptanceDeadline: string | null
  items: {
    productName: string
    sku: string | null
    quantity: number
    unitPrice: number
    lineTotal: number
    variantSnapshot: string | null
  }[]
  history: {
    previousStatus: VendorOrderStatus | null
    newStatus: VendorOrderStatus
    reason: string | null
    createdAt: string
  }[]
}

export type VendorOrderAction = 'accept' | 'reject' | 'preparing' | 'ready' | 'collected' | 'cancel'

async function getVendorOrdersJson<T>(path: string, signal?: AbortSignal): Promise<T> {
  const response = await fetch(path, {
    credentials: 'same-origin', cache: 'no-store', signal,
  })
  if (!response.ok) throw new ApiError(response.status)
  return await response.json() as T
}

export function getVendorOrders(status?: VendorOrderStatus, page = 1, signal?: AbortSignal) {
  const query = new URLSearchParams()
  if (status) query.set('status', status)
  if (page > 1) query.set('page', String(page))
  const queryString = query.toString()
  return getVendorOrdersJson<VendorOrderList>(
    `/api/v1/vendors/me/orders${queryString ? `?${queryString}` : ''}`, signal,
  )
}

export function getVendorOrder(id: string, signal?: AbortSignal) {
  return getVendorOrdersJson<VendorOrder>(
    `/api/v1/vendors/me/orders/${encodeURIComponent(id)}`, signal,
  )
}

export function performVendorOrderAction(id: string, action: VendorOrderAction, reason?: string) {
  const body = action === 'reject' || action === 'cancel' ? { reason: reason ?? '' } : undefined
  return write(`/api/v1/vendors/me/orders/${encodeURIComponent(id)}/${action}`, body, 204)
}
