import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, expect, it, vi } from 'vitest'
import { CartPage } from './Cart'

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
