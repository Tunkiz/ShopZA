import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { ProductDetail } from './ProductCatalogue'

const product = {
  id: 'milk-product', storeId: 'store-one', storeName: 'Corner Shop', categoryId: 'groceries',
  categoryName: 'Groceries', productGroupId: 'milk-group', name: 'Long Life Milk', slug: 'long-life-milk',
  description: 'Long-life whole milk.', sku: 'MILK-1L', gtin: '6000000000000', brand: 'Farm',
  price: 20, compareAtPrice: null, vatCategory: 'Standard', availableQuantity: 4, images: [],
}

function renderProductDetail() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={['/products/milk-product']}>
        <Routes><Route path="/products/:productId" element={<ProductDetail />} /></Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

describe('product detail offers', () => {
  it('loads grouped offers and links to the other store listing', async () => {
    const fetchMock = vi.fn(async (input: string | URL | Request) => {
      const url = String(input)
      if (url === '/api/v1/products/milk-product') return Response.json(product)
      if (url === '/api/v1/products/milk-product/offers') return Response.json([{
        productId: 'milk-second', storeId: 'store-two', storeName: 'Town Market',
        price: 18.5, availableQuantity: 7, imageUrl: null, deliveryAvailability: 'Not yet confirmed',
      }])
      throw new Error(`Unexpected request: ${url}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    renderProductDetail()

    expect(await screen.findByRole('heading', { name: 'Town Market' })).toBeTruthy()
    expect(screen.getByText('R 18.50')).toBeTruthy()
    expect(screen.getByRole('link', { name: 'View offer' }).getAttribute('href')).toBe('/products/milk-second')
    expect(fetchMock).toHaveBeenCalledWith('/api/v1/products/milk-product/offers', expect.objectContaining({
      cache: 'no-store',
    }))
  })

  it('does not request offers for a product without a group', async () => {
    const fetchMock = vi.fn(async () => Response.json({ ...product, productGroupId: null }))
    vi.stubGlobal('fetch', fetchMock)

    renderProductDetail()

    expect(await screen.findByRole('heading', { name: 'Long Life Milk' })).toBeTruthy()
    expect(screen.queryByRole('heading', { name: 'Other stores selling this product' })).toBeNull()
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })
})
