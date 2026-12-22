import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, expect, it, vi } from 'vitest'
import { MemoryRouter } from 'react-router-dom'
import { CheckoutPage } from './Checkout'
import { MarketplaceLocationProvider } from './MarketplaceLocation'

afterEach(() => {
  cleanup()
  localStorage.clear()
  vi.unstubAllGlobals()
})

it('requests per-store delivery quotes and supports collection when delivery is unavailable', async () => {
  localStorage.setItem('shopza.guestCartToken', 'guest-token')
  const requests: { body: { fulfilmentMethod: string }; headers: Headers }[] = []
  vi.stubGlobal('fetch', vi.fn(async (input: string | URL | Request, init?: RequestInit) => {
    const url = String(input)
    if (url === '/api/v1/auth/session') return new Response(null, { status: 401 })
    if (url === '/api/v1/auth/antiforgery') return Response.json({ token: 'csrf-token' })
    if (url === '/api/v1/carts/me') return Response.json({
      id: 'cart', guestCartToken: 'guest-token', subtotal: 230, itemCount: 2,
      stores: [{
        storeId: 'store', storeName: 'Test Store', subtotal: 230,
        items: [{ id: 'item', productId: 'product', variantId: null, name: 'Apples', sku: 'A',
          unitPrice: 115, quantity: 2, lineTotal: 230, available: true, unavailableReason: null }],
      }],
    })
    if (url === '/api/v1/checkout/quote') {
      const body = JSON.parse(String(init?.body)) as { fulfilmentMethod: string }
      requests.push({ body, headers: new Headers(init?.headers) })
      return Response.json({
        id: `quote-${body.fulfilmentMethod}`, fulfilmentMethod: body.fulfilmentMethod,
        expiresAt: '2026-12-21T14:15:00Z', itemSubtotal: 230,
        deliveryTotal: body.fulfilmentMethod === 'Collection' ? 0 : null,
        grandTotal: body.fulfilmentMethod === 'Collection' ? 230 : null,
        currency: 'ZAR',
        stores: [{
          storeId: 'store', storeName: 'Test Store', itemSubtotal: 230,
          deliveryFee: body.fulfilmentMethod === 'Collection' ? 0 : null,
          available: body.fulfilmentMethod === 'Collection',
          unavailableReason: body.fulfilmentMethod === 'Collection' ? null : 'A delivery price is not available yet.',
          items: [{ cartItemId: 'item', productId: 'product', variantId: null, name: 'Apples',
            sku: 'A', unitPrice: 115, quantity: 2, lineTotal: 230 }],
        }],
      })
    }
    throw new Error(`Unexpected request: ${url}`)
  }))

  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={['/checkout']}>
        <MarketplaceLocationProvider><CheckoutPage /></MarketplaceLocationProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )

  const user = userEvent.setup()
  await user.type(await screen.findByLabelText('Delivery city'), 'Johannesburg')
  await user.type(screen.getByLabelText('Province'), 'Gauteng')
  await user.click(screen.getByRole('button', { name: 'Get delivery price' }))
  expect(await screen.findAllByText('A delivery price is not available yet.')).toHaveLength(1)
  expect(screen.queryByText(/^VAT$/i)).toBeNull()
  expect(screen.getByText(/Prices include VAT/)).toBeTruthy()
  expect(screen.getByText('A delivery price is unavailable. Choose collection or try again later.')).toBeTruthy()

  await user.click(screen.getByRole('radio', { name: /Click & collect/ }))
  await user.click(screen.getByRole('button', { name: 'Get collection total' }))
  expect((await screen.findByText('Total')).parentElement?.textContent).toContain('230,00')
  await waitFor(() => expect(requests).toHaveLength(2))
  expect(requests[0].body).toEqual({
    fulfilmentMethod: 'Delivery', deliveryCity: 'Johannesburg', deliveryProvince: 'Gauteng',
  })
  expect(requests[1].body).toEqual({ fulfilmentMethod: 'Collection' })
  expect(requests[0].headers.get('X-CSRF-TOKEN')).toBe('csrf-token')
  expect(requests[0].headers.get('X-ShopZa-Cart-Token')).toBe('guest-token')
})
