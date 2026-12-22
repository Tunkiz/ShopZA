import { cleanup, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { VendorOrders } from './VendorOrders'
import type { VendorOrder, VendorOrderStatus } from './identity-api'

const order = (status: VendorOrderStatus, deliveryMethod = 'Courier'): VendorOrder => ({
  vendorOrderId: 'vendor-order-1',
  vendorOrderNumber: 'VO-1001',
  orderNumber: 'SZ-1001',
  storeId: 'store-1',
  storeName: 'Central Store',
  deliveryMethod,
  status,
  subtotal: 299,
  deliveryFee: 59,
  createdAt: '2026-12-20T10:00:00Z',
  acceptanceDeadline: '2026-12-21T10:00:00Z',
  items: [{
    productName: 'Wireless mouse', sku: 'MOUSE-01', quantity: 2,
    unitPrice: 149.5, lineTotal: 299, variantSnapshot: null,
  }],
  history: [{
    previousStatus: null, newStatus: status, reason: null, createdAt: '2026-12-20T10:00:00Z',
  }],
})

const list = (items: ReturnType<typeof order>[]) => ({
  items, page: 1, pageSize: 20, totalCount: items.length,
})
const props = { onSignOut: vi.fn(), onMfaSetup: vi.fn(), pending: false, signOutError: '' }
const jsonResponse = (body: unknown) => Response.json(body)

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  vi.clearAllMocks()
})

describe('vendor order dashboard and details', () => {
  it('announces loading, renders orders and filters by status', async () => {
    let finishList: ((response: Response) => void) | undefined
    const fetchMock = vi.fn((url: string) => {
      if (url.endsWith('/orders?status=Preparing')) return Promise.resolve(jsonResponse(list([])))
      return new Promise<Response>(resolve => { finishList = resolve })
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    render(<VendorOrders {...props} />)
    expect(screen.getByRole('status').textContent).toContain('Loading orders')
    finishList?.(jsonResponse(list([order('AwaitingVendorAcceptance')])))
    expect(await screen.findByRole('link', { name: 'VO-1001' })).toBeTruthy()
    expect(screen.getByText('Central Store')).toBeTruthy()
    expect(screen.queryByText(/customer|email|address/i)).toBeNull()
    await user.selectOptions(screen.getByLabelText('Filter by status'), 'Preparing')
    expect(await screen.findByText('No orders found')).toBeTruthy()
    expect(fetchMock).toHaveBeenCalledWith(
      '/api/v1/vendors/me/orders?status=Preparing', expect.objectContaining({ credentials: 'same-origin' }),
    )
  })

  it('loads subsequent order pages and disables pagination at the end', async () => {
    const firstPage = { ...list([order('AwaitingVendorAcceptance')]), pageSize: 1, totalCount: 2 }
    const secondPage = { ...firstPage, items: [order('Accepted')], page: 2 }
    const fetchMock = vi.fn(async (url: string) =>
      jsonResponse(url.endsWith('?page=2') ? secondPage : firstPage))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    render(<VendorOrders {...props} />)
    expect(await screen.findByRole('link', { name: 'VO-1001' })).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'Next' }))
    expect(await screen.findByRole('link', { name: 'VO-1001' })).toBeTruthy()
    await waitFor(() => expect(fetchMock).toHaveBeenCalledWith(
      '/api/v1/vendors/me/orders?page=2', expect.objectContaining({ credentials: 'same-origin' }),
    ))
    expect(screen.getByText('Page 2 of 2')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Next' }).hasAttribute('disabled')).toBe(true)
  })

  it('does not display an epoch deadline when the order has no acceptance deadline', async () => {
    const withoutDeadline = { ...order('AwaitingVendorAcceptance'), acceptanceDeadline: null }
    vi.stubGlobal('fetch', vi.fn(async () => jsonResponse(withoutDeadline)))
    render(<VendorOrders {...props} orderId="vendor-order-1" />)
    expect(await screen.findByText('This order is waiting for you')).toBeTruthy()
    expect(screen.queryByText(/Acceptance deadline|1970/)).toBeNull()
  })

  it('submits a rejection reason and refreshes order details after success', async () => {
    let currentOrder = order('AwaitingVendorAcceptance')
    const fetchMock = vi.fn(async (url: string, options?: RequestInit) => {
      if (url.endsWith('/antiforgery')) return jsonResponse({ token: 'csrf-token' })
      if (url.endsWith('/orders/vendor-order-1/reject')) {
        currentOrder = order('Rejected')
        return new Response(null, { status: 204 })
      }
      if (url.endsWith('/orders/vendor-order-1')) return jsonResponse(currentOrder)
      if (options?.method === 'POST') return new Response(null, { status: 404 })
      return jsonResponse(list([]))
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    render(<VendorOrders {...props} orderId="vendor-order-1" />)
    expect(await screen.findByRole('button', { name: 'Accept order' })).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'Reject order' }))
    expect(screen.getByRole('button', { name: 'Submit rejection' }).hasAttribute('disabled')).toBe(true)
    await user.type(screen.getByLabelText('Reason for rejecting'), 'The item is no longer available.')
    await user.click(screen.getByRole('button', { name: 'Submit rejection' }))
    await waitFor(() => expect(fetchMock).toHaveBeenCalledWith(
      '/api/v1/vendors/me/orders/vendor-order-1/reject',
      expect.objectContaining({ method: 'POST', body: JSON.stringify({ reason: 'The item is no longer available.' }) }),
    ))
    expect((await screen.findAllByText('Rejected by you')).length).toBeGreaterThan(0)
    expect(screen.queryByRole('button', { name: 'Accept order' })).toBeNull()
  })

  it('accepts an order without a request body and refreshes its available actions', async () => {
    let currentOrder = order('AwaitingVendorAcceptance')
    const fetchMock = vi.fn(async (url: string, options?: RequestInit) => {
      if (url.endsWith('/antiforgery')) return jsonResponse({ token: 'csrf-token' })
      if (url.endsWith('/orders/vendor-order-1/accept')) {
        expect(options?.body).toBeUndefined()
        currentOrder = order('Accepted')
        return new Response(null, { status: 204 })
      }
      if (url.endsWith('/orders/vendor-order-1')) return jsonResponse(currentOrder)
      return jsonResponse(list([]))
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    render(<VendorOrders {...props} orderId="vendor-order-1" />)
    await user.click(await screen.findByRole('button', { name: 'Accept order' }))
    expect(await screen.findByRole('button', { name: 'Start preparing' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Reject order' })).toBeNull()
  })

  it('announces an order load error and retries the request', async () => {
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(new Response(null, { status: 503 }))
      .mockResolvedValueOnce(jsonResponse(list([])))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    render(<VendorOrders {...props} />)
    expect(await screen.findByRole('alert')).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'Retry' }))
    expect(await screen.findByText('No orders yet')).toBeTruthy()
    expect(fetchMock).toHaveBeenCalledTimes(2)
  })

  it.each([
    ['AwaitingVendorAcceptance', 'Courier', ['Accept order', 'Reject order']],
    ['Accepted', 'Courier', ['Start preparing', 'Cancel order']],
    ['Preparing', 'Courier', ['Mark as ready for collection', 'Cancel order']],
    ['ReadyForCollection', 'StoreCollection', ['Customer has collected']],
  ] as const)('offers only the allowed actions for %s (%s)', async (status, method, actions) => {
    vi.stubGlobal('fetch', vi.fn(async () => jsonResponse(order(status, method))))
    render(<VendorOrders {...props} orderId="vendor-order-1" />)
    for (const action of actions) expect(await screen.findByRole('button', { name: action })).toBeTruthy()
    expect(screen.getAllByRole('button').filter(button =>
      ['Accept order', 'Reject order', 'Start preparing', 'Mark as ready for collection',
        'Customer has collected', 'Cancel order'].includes(button.textContent ?? '')).length).toBe(actions.length)
  })

  it.each([
    ['ReadyForCollection', 'Courier'],
    ['Collected', 'StoreCollection'],
    ['Delivered', 'Courier'],
    ['Cancelled', 'Courier'],
  ] as const)('does not expose any transition denied for %s (%s)', async (status, method) => {
    vi.stubGlobal('fetch', vi.fn(async () => jsonResponse(order(status, method))))
    render(<VendorOrders {...props} orderId="vendor-order-1" />)
    expect(await screen.findByText('No actions are available for this order status.')).toBeTruthy()
    expect(screen.queryByRole('button', { name: /accept|reject|preparing|ready|collected|cancel/i })).toBeNull()
  })
})
