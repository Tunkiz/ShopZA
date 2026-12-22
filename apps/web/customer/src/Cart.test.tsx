import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, expect, it, vi } from 'vitest'
import { CartPage } from './Cart'
import { addCartItem, getCart, mergeGuestCart } from './cart-api'

afterEach(() => {
  cleanup()
  localStorage.clear()
  vi.unstubAllGlobals()
})

it('loads the saved guest cart with its token', async () => {
  localStorage.setItem('shopza.guestCartToken', 'guest-token')
  const fetchMock = vi.fn(async (_url: string, options?: RequestInit) => {
    if (new Headers(options?.headers).get('X-ShopZa-Cart-Token') !== 'guest-token') {
      return Response.json({ id: '', guestCartToken: null, stores: [], subtotal: 0, vatTotal: 0, itemCount: 0 })
    }
    return Response.json({
      id: 'cart', guestCartToken: 'guest-token', subtotal: 115, vatTotal: 15, itemCount: 1,
      stores: [{
        storeId: 'store', storeName: 'Test Store', subtotal: 115,
        items: [{ id: 'item', productId: 'product', variantId: null, name: 'Apples', sku: 'A',
          unitPrice: 115, vatRate: 0.15, quantity: 1, lineTotal: 115, available: true, unavailableReason: null }],
      }],
    })
  })
  vi.stubGlobal('fetch', fetchMock)
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(<QueryClientProvider client={client}><MemoryRouter><CartPage /></MemoryRouter></QueryClientProvider>)
  expect(await screen.findByText('Apples')).toBeTruthy()
  expect(screen.queryByText('Your cart is empty.')).toBeNull()
  expect(screen.getByRole('complementary').querySelector('strong')?.textContent)
    .toBe(new Intl.NumberFormat('en-ZA', { style: 'currency', currency: 'ZAR' }).format(115))
  expect(screen.queryByText(/VAT/i)).toBeNull()
  expect(new Headers(fetchMock.mock.calls[0][1]?.headers).get('X-ShopZa-Cart-Token')).toBe('guest-token')
})

it('keeps an unavailable item visible and removable instead of showing an empty cart', async () => {
  vi.stubGlobal('fetch', vi.fn(async () => Response.json({
    id: 'cart', guestCartToken: null, subtotal: 0, vatTotal: 0, itemCount: 0,
    stores: [{
      storeId: 'store', storeName: 'Test Store', subtotal: 0,
      items: [{ id: 'item', productId: 'product', variantId: null, name: 'Apples', sku: 'A',
        unitPrice: 115, vatRate: 0.15, quantity: 1, lineTotal: 115, available: false, unavailableReason: 'Only 0 left.' }],
    }],
  })))
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(<QueryClientProvider client={client}><MemoryRouter><CartPage /></MemoryRouter></QueryClientProvider>)
  expect(await screen.findByText('Apples')).toBeTruthy()
  expect(screen.getByRole('alert').textContent).toBe('Only 0 left.')
  expect(screen.getByRole('button', { name: 'Remove' })).toBeTruthy()
  expect((screen.getByRole('button', { name: 'Continue to checkout' }) as HTMLButtonElement).disabled).toBe(true)
  expect(screen.queryByText('Your cart is empty.')).toBeNull()
})

it('updates quantity with the cart controls and prevents concurrent updates', async () => {
  const cart = (quantity: number) => ({
    id: 'cart', guestCartToken: null, subtotal: 115 * quantity, itemCount: quantity,
    stores: [{
      storeId: 'store', storeName: 'Test Store', subtotal: 115 * quantity,
      items: [{ id: 'item', productId: 'product', variantId: null, name: 'Apples', sku: 'A',
        unitPrice: 115, quantity, lineTotal: 115 * quantity, available: true, unavailableReason: null }],
    }],
  })
  let finishUpdate: (value: Response) => void = () => { throw new Error('Update was not started') }
  const pending = new Promise<Response>(resolve => { finishUpdate = resolve })
  const fetchMock = vi.fn(async (url: string, options?: RequestInit) => {
    if (url === '/api/v1/carts/me') return Response.json(cart(1))
    if (url === '/api/v1/auth/antiforgery') return Response.json({ token: 'csrf-token' })
    if (url === '/api/v1/carts/me/items/item' && options?.method === 'PUT') return pending
    throw new Error(`Unexpected request: ${url}`)
  })
  vi.stubGlobal('fetch', fetchMock)
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(<QueryClientProvider client={client}><MemoryRouter><CartPage /></MemoryRouter></QueryClientProvider>)
  const user = userEvent.setup()
  const decrease = await screen.findByRole('button', { name: 'Decrease quantity of Apples' }) as HTMLButtonElement
  const increase = screen.getByRole('button', { name: 'Increase quantity of Apples' }) as HTMLButtonElement
  expect(decrease.disabled).toBe(true)
  await user.click(increase)
  expect(increase.disabled).toBe(true)
  expect(decrease.disabled).toBe(true)
  await waitFor(() => expect(fetchMock.mock.calls.find(([url]) => url === '/api/v1/carts/me/items/item')?.[1]?.body)
    .toBe(JSON.stringify({ quantity: 2 })))
  finishUpdate(Response.json(cart(2)))
  await waitFor(() => expect((screen.getByRole('spinbutton', { name: 'Quantity of Apples' }) as HTMLInputElement).value).toBe('2'))
  expect(decrease.disabled).toBe(false)
})

it('does not restore a merged guest token from delayed cart responses', async () => {
  localStorage.setItem('shopza.guestCartToken', 'guest-token')
  let finishGet: (value: Response) => void = () => { throw new Error('Cart fetch was not started') }
  const pendingGet = new Promise<Response>(resolve => { finishGet = resolve })
  const fetchMock = vi.fn(async (url: string) => {
    if (url === '/api/v1/carts/me') return pendingGet
    if (url === '/api/v1/auth/antiforgery') return Response.json({ token: 'csrf-token' })
    if (url === '/api/v1/carts/me/merge') return Response.json({
      id: 'customer-cart', guestCartToken: null, stores: [], subtotal: 0, itemCount: 0,
    })
    throw new Error(`Unexpected request: ${url}`)
  })
  vi.stubGlobal('fetch', fetchMock)
  const get = getCart()
  await mergeGuestCart()
  expect(localStorage.getItem('shopza.guestCartToken')).toBeNull()
  const guestCart = { id: 'guest-cart', guestCartToken: 'guest-token', stores: [], subtotal: 0, itemCount: 1 }
  finishGet(Response.json(guestCart))
  await get
  expect(localStorage.getItem('shopza.guestCartToken')).toBeNull()
})

it('uses the newly created guest cart for concurrent additions', async () => {
  let finishFirst: (value: Response) => void = () => { throw new Error('First add was not started') }
  const pendingFirst = new Promise<Response>(resolve => { finishFirst = resolve })
  const tokens: (string | null)[] = []
  vi.stubGlobal('fetch', vi.fn(async (url: string, options?: RequestInit) => {
    if (url === '/api/v1/auth/antiforgery') return Response.json({ token: 'csrf-token' })
    if (url === '/api/v1/carts/me/items') {
      tokens.push(new Headers(options?.headers).get('X-ShopZa-Cart-Token'))
      if (tokens.length === 1) return pendingFirst
      return Response.json({ id: 'guest-cart', guestCartToken: 'guest-token', stores: [], subtotal: 0, itemCount: 2 })
    }
    throw new Error(`Unexpected request: ${url}`)
  }))
  const first = addCartItem('first')
  const second = addCartItem('second')
  await waitFor(() => expect(tokens).toEqual([null]))
  finishFirst(Response.json({ id: 'guest-cart', guestCartToken: 'guest-token', stores: [], subtotal: 0, itemCount: 1 }))
  const results = await Promise.all([first, second])
  expect(tokens).toEqual([null, 'guest-token'])
  expect(results[1].itemCount).toBe(2)
})

it('continues processing cart mutations after a failed request', async () => {
  let attempts = 0
  vi.stubGlobal('fetch', vi.fn(async (url: string) => {
    if (url === '/api/v1/auth/antiforgery') return Response.json({ token: 'csrf-token' })
    if (url === '/api/v1/carts/me/items') return ++attempts === 1
      ? Response.json({ title: 'Out of stock' }, { status: 409 })
      : Response.json({ id: 'guest-cart', guestCartToken: 'guest-token', stores: [], subtotal: 0, itemCount: 1 })
    throw new Error(`Unexpected request: ${url}`)
  }))
  const first = addCartItem('first')
  const second = addCartItem('second')
  await expect(first).rejects.toThrow('Out of stock')
  expect((await second).itemCount).toBe(1)
})
