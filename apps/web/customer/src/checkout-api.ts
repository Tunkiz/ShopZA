import { requestWithCartToken } from './cart-api'

export type CheckoutQuoteRequest = {
  fulfilmentMethod: 'Delivery' | 'Collection'
  deliveryCity?: string
  deliveryProvince?: string
}

export type CheckoutQuoteLine = {
  cartItemId: string
  productId: string
  variantId: string | null
  name: string
  sku: string | null
  unitPrice: number
  quantity: number
  lineTotal: number
}

export type CheckoutStoreQuote = {
  storeId: string
  storeName: string
  itemSubtotal: number
  deliveryFee: number | null
  available: boolean
  unavailableReason: string | null
  items: CheckoutQuoteLine[]
}

export type CheckoutQuote = {
  id: string
  fulfilmentMethod: CheckoutQuoteRequest['fulfilmentMethod']
  expiresAt: string
  itemSubtotal: number
  deliveryTotal: number | null
  grandTotal: number | null
  currency: 'ZAR'
  stores: CheckoutStoreQuote[]
}

export function createCheckoutQuote(request: CheckoutQuoteRequest) {
  return requestWithCartToken<CheckoutQuote>('/api/v1/checkout/quote', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(request),
  })
}
