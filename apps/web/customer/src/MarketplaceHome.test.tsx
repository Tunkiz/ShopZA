import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, fireEvent, render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, expect, it } from 'vitest'
import type { DiscoveryHome, DiscoveryProduct } from './discovery-api'
import { MarketplaceHome } from './MarketplaceHome'
import { MarketplaceLocationProvider } from './MarketplaceLocation'

function product(id: string, hasImage = true): DiscoveryProduct {
  return {
    id, name: `Product ${id}`, slug: id, storeId: 'store', storeName: 'Store', storeSlug: 'store',
    storeCity: 'Cape Town', storeProvince: 'Western Cape', collectionEnabled: true,
    categoryId: 'category', categoryName: 'Category', productGroupId: null, offerCount: 1,
    description: '', sku: id, brand: null, price: 42, compareAtPrice: null, availableQuantity: 1,
    deliveryAvailability: 'Not selected', collectionOnly: false, hasParcelDetails: true,
    images: hasImage ? [{ id, url: `/images/${id}.png`, displayOrder: 0, isPrimary: true }] : [],
  }
}

function renderHome(data: DiscoveryHome) {
  const client = new QueryClient({ defaultOptions: { queries: { staleTime: Infinity } } })
  client.setQueryData(['discovery-home', '', ''], data)
  return render(<QueryClientProvider client={client}><MemoryRouter><MarketplaceLocationProvider>
    <MarketplaceHome />
  </MarketplaceLocationProvider></MemoryRouter></QueryClientProvider>)
}

afterEach(() => {
  cleanup()
  localStorage.clear()
})

it('fills the hero collage with up to five distinct pictured products', () => {
  const { container } = renderHome({
    categories: [], stores: [],
    popularProducts: [product('1'), product('2'), product('no-image', false)],
    recentProducts: [product('1'), product('3'), product('4')],
    deals: [product('4'), product('5'), product('6')],
  })
  const collage = container.querySelector<HTMLElement>('.marketplace-hero-products')
  expect(collage).not.toBeNull()
  const links = within(collage!).getAllByRole('link')
  expect(links.map(link => link.getAttribute('href'))).toEqual([
    '/products/1', '/products/2', '/products/3', '/products/4', '/products/5',
  ])
  expect(links[0].textContent).toContain('R 42.00')
})

it('omits the collage when there are no product photos', () => {
  const { container } = renderHome({
    categories: [], stores: [], popularProducts: [product('1', false)], recentProducts: [], deals: [],
  })
  expect(container.querySelector('.marketplace-hero-products')).toBeNull()
})

it('shows a fallback when a product photo fails to load', () => {
  const { container } = renderHome({
    categories: [], stores: [], popularProducts: [product('1')], recentProducts: [], deals: [],
  })
  const heroImage = container.querySelector<HTMLImageElement>('.marketplace-hero-product img')
  expect(heroImage).not.toBeNull()
  fireEvent.error(heroImage!)
  expect(container.querySelector('.marketplace-hero-placeholder')?.textContent).toBe('Image unavailable')
  fireEvent.error(screen.getByRole('img', { name: 'Product 1' }))
  expect(screen.getByRole('img', { name: 'Image unavailable for Product 1' })).toBeTruthy()
})
