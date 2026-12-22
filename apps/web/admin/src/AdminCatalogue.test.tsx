import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, expect, it, vi } from 'vitest'
import App from './App'
import type { AdminCatalogueProduct } from './identity-api'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  Reflect.deleteProperty(HTMLDialogElement.prototype, 'showModal')
  Reflect.deleteProperty(HTMLDialogElement.prototype, 'close')
})

function product(id: string, name: string, overrides: Partial<AdminCatalogueProduct> = {}): AdminCatalogueProduct {
  return {
    id, name, storeId: 'store', storeName: 'Test Store', vendorName: 'Test Vendor',
    categoryId: 'cat', categoryName: 'Home', productGroupId: null, suggestedProductGroupId: null,
    suggestedProductGroupName: null, sku: id, gtin: null, price: 99, status: 'Pending approval',
    reviewReason: null, weightKg: 1.5, packedLengthCm: 20, packedWidthCm: 10, packedHeightCm: 5,
    collectionOnly: false, hasParcelDetails: true,
    images: [{ id: 'image', url: `/api/v1/admin/products/${id}/images/image`, displayOrder: 0, isPrimary: true }],
    updatedAt: '2026-12-20T10:00:00Z', ...overrides,
  }
}

function setup(initial: AdminCatalogueProduct[], reviewStatus = 204) {
  Object.defineProperty(HTMLDialogElement.prototype, 'showModal', {
    configurable: true, value() { this.setAttribute('open', '') },
  })
  Object.defineProperty(HTMLDialogElement.prototype, 'close', {
    configurable: true, value() { this.removeAttribute('open') },
  })
  const products = initial.map(item => ({ ...item }))
  const fetchMock = vi.fn(async (url: string, options?: RequestInit) => {
    if (url.endsWith('/session')) return new Response(null, { status: 204 })
    if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
    if (url.endsWith('/categories')) return Response.json([{ id: 'cat', name: 'Home' }])
    if (url.endsWith('/product-groups')) return Response.json([])
    if (url.endsWith('/parcel-details-needed-count')) return Response.json({
      count: products.filter(item => item.status === 'Approved' && !item.collectionOnly && !item.hasParcelDetails).length,
    })
    if (url.includes('/review') && options?.method === 'POST') {
      if (reviewStatus !== 204) return new Response(null, { status: reviewStatus })
      const item = products.find(entry => url.includes(`/${entry.id}/review`))!
      const data = JSON.parse(options.body as string) as { approved: boolean; reason: string | null }
      item.status = data.approved ? 'Approved' : 'Rejected'
      item.reviewReason = data.reason
      return new Response(null, { status: 204 })
    }
    if (url.includes('/admin/products')) {
      const status = new URL(url, 'http://localhost').searchParams.get('status')
      return Response.json(products.filter(item => !status || item.status === status))
    }
    throw new Error(`Unexpected request: ${url}`)
  })
  vi.stubGlobal('fetch', fetchMock)
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(<QueryClientProvider client={client}><MemoryRouter initialEntries={['/admin/products']}><App /></MemoryRouter></QueryClientProvider>)
  return fetchMock
}

it('reviews pending products and refreshes the list and parcel count', async () => {
  const fetchMock = setup([
    product('one', 'Lamp'),
    product('two', 'Chair', { collectionOnly: true }),
    product('three', 'Cable', { status: 'Approved', hasParcelDetails: false }),
  ])
  const user = userEvent.setup()
  expect(await screen.findByText('Lamp')).toBeTruthy()
  expect(screen.getByText('1.5 kg')).toBeTruthy()
  expect(screen.getByText('20 × 10 × 5 cm')).toBeTruthy()
  expect(screen.getByText('Collection only')).toBeTruthy()
  expect(screen.getByText(/1 approved listing is missing parcel details/)).toBeTruthy()
  expect(screen.getByRole('link', { name: 'Open Lamp photo 1' }).getAttribute('href'))
    .toBe('/api/v1/admin/products/one/images/image')
  await user.click(screen.getByRole('button', { name: 'Approve Lamp' }))
  await waitFor(() => expect(screen.queryByText('Lamp')).toBeNull())
  const posted = fetchMock.mock.calls.find(([url]) => url.endsWith('/one/review'))!
  expect(posted[1]?.body).toBe(JSON.stringify({ approved: true, reason: null }))
  expect(new Headers(posted[1]?.headers).get('X-CSRF-TOKEN')).toBe('csrf-token')
  expect(fetchMock.mock.calls.filter(([url]) => url.endsWith('/parcel-details-needed-count')).length).toBeGreaterThan(1)
  await user.selectOptions(screen.getByLabelText('Product status'), 'Approved')
  expect(await screen.findByText('Cable')).toBeTruthy()
  expect(screen.getByText('Missing')).toBeTruthy()
  expect(screen.queryByRole('button', { name: 'Approve Cable' })).toBeNull()
  await user.type(screen.getByLabelText('Search products'), 'lamp')
  expect(screen.getByText('Lamp')).toBeTruthy()
  expect(screen.queryByText('Cable')).toBeNull()
})

it('requires a trimmed rejection reason, posts it, and shows it on rejected listings', async () => {
  const fetchMock = setup([product('one', 'Lamp')])
  const user = userEvent.setup()
  await user.click(await screen.findByRole('button', { name: 'Reject Lamp' }))
  const dialog = screen.getByRole('dialog')
  const submit = within(dialog).getByRole('button', { name: 'Reject product' })
  expect(submit.hasAttribute('disabled')).toBe(true)
  await user.type(within(dialog).getByLabelText('Reason shown to the vendor'), '  Not allowed  ')
  await user.click(submit)
  await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
  const posted = fetchMock.mock.calls.find(([url]) => url.endsWith('/one/review'))!
  expect(posted[1]?.body).toBe(JSON.stringify({ approved: false, reason: 'Not allowed' }))
  await user.selectOptions(screen.getByLabelText('Product status'), 'Rejected')
  expect(await screen.findByText('Not allowed')).toBeTruthy()
  expect(screen.queryByRole('button', { name: 'Reject Lamp' })).toBeNull()
})

it('keeps the rejection reason and dialog on conflict', async () => {
  setup([product('one', 'Lamp')], 409)
  const user = userEvent.setup()
  await user.click(await screen.findByRole('button', { name: 'Reject Lamp' }))
  await user.type(screen.getByLabelText('Reason shown to the vendor'), 'Please update photos')
  await user.click(screen.getByRole('button', { name: 'Reject product' }))
  const dialog = screen.getByRole('dialog')
  expect((await within(dialog).findByRole('alert')).textContent).toContain('current state')
  expect((within(dialog).getByLabelText('Reason shown to the vendor') as HTMLTextAreaElement).value)
    .toBe('Please update photos')
  expect(screen.getByText('Lamp')).toBeTruthy()
})

it('reports load failures and an empty pending list', async () => {
  const fetchMock = setup([])
  expect(await screen.findByText('No products match these filters.')).toBeTruthy()
  fetchMock.mockImplementation(async (url: string) => {
    if (url.includes('/admin/products?')) return new Response(null, { status: 500 })
    if (url.endsWith('/parcel-details-needed-count')) return new Response(null, { status: 500 })
    throw new Error(`Unexpected request: ${url}`)
  })
  await userEvent.click(screen.getByRole('button', { name: 'Refresh' }))
  expect(await screen.findByText('We could not load catalogue data. Please retry.')).toBeTruthy()
  expect(await screen.findByText('The parcel details count is unavailable.')).toBeTruthy()
})
