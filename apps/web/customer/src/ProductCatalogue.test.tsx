import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { ProductCatalogue, ProductDetail } from './ProductCatalogue'
import { MarketplaceLocationProvider } from './MarketplaceLocation'

const product = {
  id: 'milk-product', storeId: 'store-one', storeName: 'Corner Shop', categoryId: 'groceries',
  categoryName: 'Groceries', productGroupId: 'milk-group', name: 'Long Life Milk', slug: 'long-life-milk',
  description: 'Long-life whole milk.', sku: 'MILK-1L', gtin: '6000000000000', brand: 'Farm',
  price: 20, compareAtPrice: null, vatCategory: 'Standard', availableQuantity: 4, images: [],
  collectionOnly: false, hasParcelDetails: true,
}

function renderProductDetail() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={['/products/milk-product']}>
        <MarketplaceLocationProvider>
          <Routes><Route path="/products/:productId" element={<ProductDetail />} /></Routes>
        </MarketplaceLocationProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

function renderCatalogue() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={['/products']}>
        <MarketplaceLocationProvider>
          <Routes><Route path="/products" element={<ProductCatalogue />} /></Routes>
        </MarketplaceLocationProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return client
}

afterEach(() => {
  cleanup()
  localStorage.clear()
  vi.unstubAllGlobals()
})

describe('product detail offers', () => {
  it('adds a catalogue card to the cart and exposes stock errors', async () => {
    let fail = false
    vi.stubGlobal('fetch', vi.fn(async (input: string | URL | Request) => {
      const url = String(input)
      if (url === '/api/v1/categories') return Response.json([])
      if (url === '/api/v1/discovery/filters') return Response.json({ brands: [], cities: [], provinces: [] })
      if (url.startsWith('/api/v1/discovery/stores?')) return Response.json({ items: [], page: 1, pageSize: 48, totalCount: 0 })
      if (url.startsWith('/api/v1/discovery/products?')) return Response.json({
        items: [{ ...product, storeSlug: 'corner-shop', storeCity: 'Johannesburg', storeProvince: 'Gauteng',
          collectionEnabled: true, offerCount: 1, deliveryAvailability: 'Not selected' }],
        page: 1, pageSize: 24, totalCount: 1,
      })
      if (url === '/api/v1/auth/antiforgery') return Response.json({ token: 'csrf-token' })
      if (url === '/api/v1/carts/me/items') return fail
        ? Response.json({ title: 'Insufficient stock' }, { status: 409 })
        : Response.json({ id: 'cart', guestCartToken: 'guest-token', stores: [], subtotal: 20, itemCount: 1 })
      throw new Error(`Unexpected request: ${url}`)
    }))
    const client = renderCatalogue()
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Add to cart' }))
    expect(await screen.findByRole('link', { name: 'View cart' })).toBeTruthy()
    expect(client.getQueryData<{ itemCount: number }>(['cart'])?.itemCount).toBe(1)
    fail = true
    await user.click(screen.getByRole('button', { name: 'Add to cart' }))
    expect((await screen.findByRole('alert')).textContent).toBe('Insufficient stock')
  })

  it('applies category and stock filters to the paginated discovery query', async () => {
    const fetchMock = vi.fn(async (input: string | URL | Request) => {
      const url = String(input)
      if (url === '/api/v1/categories') return Response.json([{ id: 'groceries', name: 'Groceries', isActive: true }])
      if (url === '/api/v1/discovery/filters') return Response.json({
        brands: ['Farm'], cities: ['Johannesburg'], provinces: ['Gauteng'],
      })
      if (url.startsWith('/api/v1/discovery/stores?')) return Response.json({
        items: [], page: 1, pageSize: 48, totalCount: 0,
      })
      if (url.startsWith('/api/v1/discovery/products?')) return Response.json({
        items: [{
          id: 'milk-product', storeId: 'store-one', storeName: 'Corner Shop', storeSlug: 'corner-shop',
          storeCity: 'Johannesburg', storeProvince: 'Gauteng', collectionEnabled: true,
          categoryId: 'groceries', categoryName: 'Groceries', productGroupId: null, offerCount: 1,
          name: 'Long Life Milk', slug: 'long-life-milk', description: 'Long-life milk.',
          sku: 'MILK-1L', brand: 'Farm', price: 20, compareAtPrice: null, availableQuantity: 4,
          deliveryAvailability: 'Not selected', collectionOnly: false, hasParcelDetails: true, images: [],
        }],
        page: 1, pageSize: 24, totalCount: 1,
      })
      throw new Error(`Unexpected request: ${url}`)
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()

    renderCatalogue()
    expect(await screen.findByRole('heading', { name: 'Long Life Milk' })).toBeTruthy()
    await user.selectOptions(screen.getByLabelText('Category'), 'groceries')
    await user.click(screen.getByLabelText('In stock'))

    expect(await screen.findByText('Corner Shop · Johannesburg')).toBeTruthy()
    expect(fetchMock).toHaveBeenCalledWith(
      expect.stringContaining('categoryId=groceries&inStockOnly=true'),
      expect.objectContaining({ cache: 'no-store' }),
    )
  })

  it('loads grouped offers and links to the other store listing', async () => {
    const fetchMock = vi.fn(async (input: string | URL | Request) => {
      const url = String(input)
      if (url === '/api/v1/products/milk-product') return Response.json(product)
      if (url.startsWith('/api/v1/discovery/products?productGroupId=milk-group')) return Response.json({
        items: [{
          id: 'milk-second', storeId: 'store-two', storeName: 'Town Market', storeSlug: 'town-market',
          storeCity: 'Cape Town', storeProvince: 'Western Cape', collectionEnabled: false,
          categoryId: 'groceries', categoryName: 'Groceries', productGroupId: 'milk-group',
          offerCount: 2, name: 'Long Life Milk', slug: 'long-life-milk', description: 'Long-life milk.',
          sku: 'MILK-1L', brand: 'Farm', price: 18.5, compareAtPrice: null, availableQuantity: 7,
          deliveryAvailability: 'Not selected', collectionOnly: false, hasParcelDetails: true, images: [],
        }],
        page: 1, pageSize: 48, totalCount: 1,
      })
      throw new Error(`Unexpected request: ${url}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    renderProductDetail()

    expect(await screen.findByText('Town Market')).toBeTruthy()
    expect(screen.getByText('R 18.50')).toBeTruthy()
    expect(screen.getByRole('link', { name: 'View offer' }).getAttribute('href')).toBe('/products/milk-second')
    expect(fetchMock).toHaveBeenCalledWith(expect.stringContaining('/api/v1/discovery/products?productGroupId=milk-group'),
      expect.objectContaining({ cache: 'no-store' }))
  })

  it('does not request offers for a product without a group', async () => {
    const fetchMock = vi.fn(async () => Response.json({ ...product, productGroupId: null }))
    vi.stubGlobal('fetch', fetchMock)

    renderProductDetail()

    expect(await screen.findByRole('heading', { name: 'Long Life Milk' })).toBeTruthy()
    expect(screen.queryByRole('heading', { name: 'Compare store offers' })).toBeNull()
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })

  it('explains delivery limits for collection-only products', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => Response.json({
      ...product, productGroupId: null, collectionOnly: true, hasParcelDetails: false,
    })))
    renderProductDetail()
    expect(await screen.findByText('Collection only.')).toBeTruthy()
    expect(screen.queryByText(/Parcel details needed/)).toBeNull()
  })

  it('explains when parcel details are missing from an approved product', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => Response.json({
      ...product, productGroupId: null, collectionOnly: false, hasParcelDetails: false,
    })))
    renderProductDetail()
    expect(await screen.findByText(
      'Parcel details needed — delivery is unavailable; check whether store collection is available.',
    )).toBeTruthy()
  })

  it('adds an in-stock product to the guest cart', async () => {
    const fetchMock = vi.fn(async (input: string | URL | Request, init?: RequestInit) => {
      const url = String(input)
      if (url === '/api/v1/products/milk-product') return Response.json({ ...product, productGroupId: null })
      if (url === '/api/v1/auth/antiforgery') return Response.json({ token: 'csrf-token' })
      if (url === '/api/v1/carts/me/items') {
        expect(JSON.parse(String(init?.body))).toEqual({ productId: product.id, variantId: null, quantity: 1 })
        expect(new Headers(init?.headers).get('X-CSRF-TOKEN')).toBe('csrf-token')
        return Response.json({ id: 'cart', guestCartToken: 'guest-token', stores: [], subtotal: 20, itemCount: 1 })
      }
      throw new Error(`Unexpected request: ${url}`)
    })
    vi.stubGlobal('fetch', fetchMock)
    renderProductDetail()
    await userEvent.click(await screen.findByRole('button', { name: 'Add to cart' }))
    expect(await screen.findByRole('link', { name: 'View cart' })).toBeTruthy()
    expect(localStorage.getItem('shopza.guestCartToken')).toBe('guest-token')
  })

  it('shows cart errors and prevents adding out-of-stock products', async () => {
    vi.stubGlobal('fetch', vi.fn(async (input: string | URL | Request) => {
      const url = String(input)
      if (url === '/api/v1/products/milk-product') return Response.json({ ...product, productGroupId: null })
      if (url === '/api/v1/auth/antiforgery') return Response.json({ token: 'csrf-token' })
      return Response.json({ title: 'Insufficient stock' }, { status: 409 })
    }))
    renderProductDetail()
    await userEvent.click(await screen.findByRole('button', { name: 'Add to cart' }))
    expect((await screen.findByRole('alert')).textContent).toBe('Insufficient stock')
    cleanup()
    vi.stubGlobal('fetch', vi.fn(async () => Response.json({ ...product, productGroupId: null, availableQuantity: 0 })))
    renderProductDetail()
    expect((await screen.findByRole('button', { name: 'Add to cart' }) as HTMLButtonElement).disabled).toBe(true)
  })
})
