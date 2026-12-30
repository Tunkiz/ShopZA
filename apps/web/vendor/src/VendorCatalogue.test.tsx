import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, expect, it, vi } from 'vitest'
import { VendorCatalogue } from './VendorCatalogue'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

it('shows unscanned images without opening them or allowing submission', async () => {
  const product = {
    id: 'product', name: 'Test milk', status: 'Draft', storeName: 'Test store', categoryName: 'Food',
    sku: 'milk', price: 20, collectionOnly: true, hasParcelDetails: false, reviewReason: null,
    suggestedProductGroupName: null,
    images: [{ id: 'image', url: null, displayOrder: 0, isPrimary: true, scanStatus: 'Pending' }],
  }
  vi.stubGlobal('fetch', vi.fn(async (url: string) => {
    if (url.startsWith('/api/v1/vendors/me/products')) return Response.json([product])
    if (url.startsWith('/api/v1/categories') || url.startsWith('/api/v1/vendors/me/stores') ||
        url.startsWith('/api/v1/vendors/me/inventory')) return Response.json([])
    throw new Error(`Unexpected request: ${url}`)
  }))
  render(<VendorCatalogue onSignOut={() => {}} onMfaSetup={() => {}} pending={false} signOutError="" />)

  expect(await screen.findByText('Image safety check pending')).toBeTruthy()
  expect(screen.queryByRole('img')).toBeNull()
  expect(screen.getByRole('button', { name: 'Submit for review' }).hasAttribute('disabled')).toBe(true)
})
