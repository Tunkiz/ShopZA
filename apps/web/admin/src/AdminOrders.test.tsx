import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, expect, it, vi } from 'vitest'
import App from './App'

afterEach(() => { cleanup(); vi.unstubAllGlobals() })
const summary = { id: '00000000-0000-0000-0000-000000000001', orderNumber: 'SZ-123', customerId: 'customer-id',
  createdAt: '2026-01-01T10:00:00Z', grandTotal: 120, currency: 'ZAR', paymentStatus: 'Pending',
  orderStatus: 'PendingPayment', stores: ['Store A'] }
const detail = { ...summary, deliveryCity: 'Pretoria', subtotal: 100, deliveryTotal: 20, discountTotal: 0, vatTotal: 13,
  vendorOrders: [{ id: 'vendor-order', vendorOrderNumber: 'VO-123', storeName: 'Store A', deliveryMethod: 'Courier',
    status: 'Accepted', subtotal: 100, deliveryFee: 20,
    items: [{ productName: 'Snapshot item', sku: 'SKU', variantSnapshot: null, quantity: 2, unitPrice: 50, lineTotal: 100 }] }],
  history: [{ vendorOrderId: 'vendor-order', previousStatus: 'PendingPayment', newStatus: 'Accepted', createdAt: summary.createdAt }],
  payments: [{ id: 'payment', provider: 'Test provider', providerReference: null, status: 'Pending', amount: 120, currency: 'ZAR', createdAt: summary.createdAt }] }

function renderAt(path: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(<QueryClientProvider client={client}><MemoryRouter initialEntries={[path]}><App /></MemoryRouter></QueryClientProvider>)
}

it('filters orders on the server and opens a read-only detail', async () => {
  const fetchMock = vi.fn(async (url: string) => {
    if (url.endsWith('/session')) return new Response(null, { status: 204 })
    if (url.includes(`/orders/${summary.id}`)) return Response.json(detail)
    if (url.includes('/orders?')) return Response.json({ items: [summary], page: 1, pageSize: 10, totalCount: 1 })
    return new Response(null, { status: 404 })
  })
  vi.stubGlobal('fetch', fetchMock)
  const user = userEvent.setup()
  renderAt('/admin/orders')
  await user.type(await screen.findByLabelText('Search orders'), 'SZ-123')
  await waitFor(() => expect(fetchMock.mock.calls.some(([url]) => url.includes('search=SZ-123'))).toBe(true))
  await user.click(await screen.findByRole('link', { name: 'SZ-123' }))
  expect(await screen.findByText('Snapshot item', { exact: false })).toBeTruthy()
  expect(screen.getByText('Reference: Not available')).toBeTruthy()
  expect(screen.getByText('Pretoria')).toBeTruthy()
  expect(screen.getByText(/PendingPayment → Accepted/)).toBeTruthy()
  expect(screen.queryByRole('button', { name: /refund|retry delivery/i })).toBeNull()
})

it('handles empty lists and missing orders', async () => {
  vi.stubGlobal('fetch', vi.fn(async (url: string) => {
    if (url.endsWith('/session')) return new Response(null, { status: 204 })
    if (url.includes('/orders?')) return Response.json({ items: [], page: 1, pageSize: 10, totalCount: 0 })
    return new Response(null, { status: 404 })
  }))
  renderAt('/admin/orders')
  expect(await screen.findByText('No orders found.')).toBeTruthy()
  cleanup()
  renderAt('/admin/orders/00000000-0000-0000-0000-000000000000')
  expect((await screen.findByRole('alert')).textContent).toContain('Order not found.')
})
