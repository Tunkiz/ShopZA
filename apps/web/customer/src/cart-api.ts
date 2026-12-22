export type CartLine = {
  id: string
  productId: string
  variantId: string | null
  name: string
  sku: string | null
  unitPrice: number
  quantity: number
  lineTotal: number
  available: boolean
  unavailableReason: string | null
}

export type CartStore = {
  storeId: string
  storeName: string
  items: CartLine[]
  subtotal: number
}

export type Cart = {
  id: string
  guestCartToken: string | null
  stores: CartStore[]
  subtotal: number
  itemCount: number
}

const tokenKey = 'shopza.guestCartToken'
let lastCartMutation: Promise<void> = Promise.resolve()

function queueCartMutation<T>(mutation: () => Promise<T>) {
  const result = lastCartMutation.then(mutation)
  lastCartMutation = result.then(() => undefined, () => undefined)
  return result
}

export function getGuestCartToken() {
  return localStorage.getItem(tokenKey)
}

function rememberToken(cart: Cart, tokenAtStart: string | null) {
  if (cart.guestCartToken && getGuestCartToken() === tokenAtStart)
    localStorage.setItem(tokenKey, cart.guestCartToken)
}

export async function requestWithCartToken<T>(path: string, init: RequestInit = {}) {
  const csrf = await fetch('/api/v1/auth/antiforgery', { credentials: 'same-origin', signal: init.signal })
  if (!csrf.ok) throw new Error('Could not prepare the cart request')
  const csrfBody = await csrf.json() as { token: string }
  const token = getGuestCartToken()
  const headers = new Headers(init.headers)
  headers.set('X-CSRF-TOKEN', csrfBody.token)
  if (token) headers.set('X-ShopZa-Cart-Token', token)
  const response = await fetch(path, {
    ...init,
    credentials: 'same-origin',
    headers,
  })
  if (!response.ok) {
    const problem = await response.json().catch(() => null) as { title?: string } | null
    throw new Error(problem?.title ?? 'The cart could not be updated')
  }
  return await response.json() as T
}

async function performCartRequest(path: string, init: RequestInit = {}) {
  const tokenAtStart = getGuestCartToken()
  const cart = await requestWithCartToken<Cart>(path, init)
  rememberToken(cart, tokenAtStart)
  return cart
}

function cartRequest(path: string, init: RequestInit = {}) {
  return queueCartMutation(() => performCartRequest(path, init))
}

export async function getCart() {
  const headers = new Headers()
  const token = getGuestCartToken()
  if (token) headers.set('X-ShopZa-Cart-Token', token)
  const response = await fetch('/api/v1/carts/me', { credentials: 'same-origin', headers })
  if (!response.ok) throw new Error('The cart could not be loaded')
  const cart = await response.json() as Cart
  rememberToken(cart, token)
  return cart
}

export function updateCartItem(id: string, quantity: number) {
  return cartRequest(`/api/v1/carts/me/items/${id}`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ quantity }),
  })
}

export function addCartItem(productId: string) {
  return cartRequest('/api/v1/carts/me/items', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ productId, variantId: null, quantity: 1 }),
  })
}

export function removeCartItem(id: string) {
  return cartRequest(`/api/v1/carts/me/items/${id}`, { method: 'DELETE' })
}

export function mergeGuestCart(signal?: AbortSignal) {
  return queueCartMutation(async () => {
    const guestCartToken = getGuestCartToken()
    if (!guestCartToken) return null
    const cart = await performCartRequest('/api/v1/carts/me/merge', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ guestCartToken }),
      signal,
    })
    if (getGuestCartToken() === guestCartToken) localStorage.removeItem(tokenKey)
    return cart
  })
}
