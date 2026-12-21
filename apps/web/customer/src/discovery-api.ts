export type Category = {
  id: string
  name: string
  isActive: boolean
}

export type ProductImage = {
  id: string
  url: string
  displayOrder: number
  isPrimary: boolean
}

export type PublicProduct = {
  id: string
  storeId: string
  storeName: string
  categoryId: string
  categoryName: string
  productGroupId: string | null
  name: string
  slug: string
  description: string
  sku: string
  gtin: string | null
  brand: string | null
  price: number
  compareAtPrice: number | null
  vatCategory: string
  availableQuantity: number
  collectionOnly: boolean
  hasParcelDetails: boolean
  images: ProductImage[]
}

export type DiscoveryProduct = {
  id: string
  storeId: string
  storeName: string
  storeSlug: string
  storeCity: string
  storeProvince: string
  collectionEnabled: boolean
  categoryId: string
  categoryName: string
  productGroupId: string | null
  offerCount: number
  name: string
  slug: string
  description: string
  sku: string
  brand: string | null
  price: number
  compareAtPrice: number | null
  availableQuantity: number
  deliveryAvailability: string
  collectionOnly: boolean
  hasParcelDetails: boolean
  images: ProductImage[]
}

export type DiscoveryProductPage = {
  items: DiscoveryProduct[]
  page: number
  pageSize: number
  totalCount: number
}

export type StoreSummary = {
  id: string
  name: string
  slug: string
  mainCategory: string
  city: string
  province: string
  collectionEnabled: boolean
  productCount: number
}

export type StorePage = {
  items: StoreSummary[]
  page: number
  pageSize: number
  totalCount: number
}

export type StoreDetail = {
  id: string
  name: string
  slug: string
  address: string
  mainCategory: string
  city: string
  province: string
  collectionEnabled: boolean
  serviceAreas: string[]
}

export type FilterOptions = {
  brands: string[]
  cities: string[]
  provinces: string[]
}

export type DiscoveryHome = {
  categories: Category[]
  popularProducts: DiscoveryProduct[]
  recentProducts: DiscoveryProduct[]
  deals: DiscoveryProduct[]
  stores: StoreSummary[]
}

export type ProductSearch = {
  search?: string
  categoryId?: string
  brand?: string
  storeId?: string
  storeProvince?: string
  storeCity?: string
  minPrice?: string
  maxPrice?: string
  inStockOnly?: boolean
  deliverableOnly?: boolean
  deliveryCity?: string
  deliveryProvince?: string
  productGroupId?: string
  dealsOnly?: boolean
  sort?: string
  page?: number
  pageSize?: number
}

async function getJson<T>(url: string, signal?: AbortSignal): Promise<T> {
  const response = await fetch(url, { cache: 'no-store', signal })
  if (!response.ok) throw new Error(`Request failed (${response.status})`)
  return await response.json() as T
}

async function getOptionalJson<T>(url: string, signal?: AbortSignal): Promise<T | null> {
  const response = await fetch(url, { cache: 'no-store', signal })
  if (response.status === 404) return null
  if (!response.ok) throw new Error(`Request failed (${response.status})`)
  return await response.json() as T
}

function queryString(values: object): string {
  const query = new URLSearchParams()
  for (const [key, value] of Object.entries(values) as [string, string | number | boolean | undefined][]) {
    if (value !== undefined && value !== '') query.set(key, String(value))
  }
  const encoded = query.toString()
  return encoded ? `?${encoded}` : ''
}

export function getDiscoveryHome(city?: string, province?: string, signal?: AbortSignal) {
  return getJson<DiscoveryHome>(`/api/v1/discovery/home${queryString({ city, province })}`, signal)
}

export function searchDiscoveryProducts(request: ProductSearch, signal?: AbortSignal) {
  return getJson<DiscoveryProductPage>(
    `/api/v1/discovery/products${queryString(request)}`,
    signal,
  )
}

export function searchStores(
  request: { search?: string; city?: string; province?: string; page?: number; pageSize?: number },
  signal?: AbortSignal,
) {
  return getJson<StorePage>(`/api/v1/discovery/stores${queryString(request)}`, signal)
}

export function getStore(slug: string, signal?: AbortSignal) {
  return getOptionalJson<StoreDetail>(`/api/v1/discovery/stores/${encodeURIComponent(slug)}`, signal)
}

export function getFilterOptions(signal?: AbortSignal) {
  return getJson<FilterOptions>('/api/v1/discovery/filters', signal)
}

export function getPublicProduct(productId: string, signal?: AbortSignal) {
  return getOptionalJson<PublicProduct>(`/api/v1/products/${encodeURIComponent(productId)}`, signal)
}
