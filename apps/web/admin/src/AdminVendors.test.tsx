import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, expect, it, vi } from 'vitest'
import { MemoryRouter } from 'react-router-dom'
import App from './App'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

it('loads vendor review details and keeps approval blocked until required documents are verified', async () => {
  const vendorId = '550e8400-e29b-41d4-a716-446655440000'
  const summary = {
    id: vendorId, businessName: 'Test Foods (Pty) Ltd', tradingName: 'Test Foods',
    contactPerson: 'Test Owner', email: 'owner@example.test', status: 'Submitted',
    verificationStatus: 'Pending', createdAt: '2026-12-20T10:00:00Z', submittedAt: '2026-12-20T10:00:00Z',
  }
  const detail = {
    id: vendorId, businessName: summary.businessName, tradingName: summary.tradingName,
    registrationNumber: '2026/123456/07', vatNumber: null, businessType: 'Company',
    contactPerson: summary.contactPerson, email: summary.email, phoneNumber: '+27115550100',
    businessAddress: null, city: 'Johannesburg', province: 'Gauteng', status: 'Submitted',
    verificationStatus: 'Pending', agreementVersion: 'agreement-v1', agreementAcceptedAt: null,
    submittedAt: summary.submittedAt, reviewedAt: null, reviewReason: null,
    documents: ['BusinessRegistration', 'BankConfirmation', 'AuthorizedPersonId'].map((documentType, index) => ({
      id: `550e8400-e29b-41d4-a716-44665544000${index + 1}`,
      documentType, fileName: `${documentType}.pdf`, verificationStatus: 'Verified',
      submittedAt: '2026-12-20T10:00:00Z', reviewNote: null, scanStatus: index === 0 ? 'Pending' : 'Clean',
    })), stores: [],
  }
  vi.stubGlobal('fetch', vi.fn(async (url: string) => {
    if (url.endsWith('/api/v1/admin/auth/session')) return new Response(null, { status: 204 })
    if (url.endsWith(`/api/v1/admin/vendors?status=Submitted`)) return Response.json([summary])
    if (url.endsWith(`/api/v1/admin/vendors/${vendorId}`)) return Response.json(detail)
    throw new Error(`Unexpected request: ${url}`)
  }))
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(<QueryClientProvider client={client}><MemoryRouter initialEntries={['/admin/vendors']}><App /></MemoryRouter></QueryClientProvider>)

  expect(await screen.findByRole('heading', { name: 'Test Foods' })).toBeTruthy()
  expect(screen.getByText('2026/123456/07')).toBeTruthy()
  expect(screen.getByText('BusinessRegistration.pdf · Safety check pending')).toBeTruthy()
  expect(screen.getAllByRole('link', { name: 'Open privately' })).toHaveLength(2)
  expect(screen.getByRole('button', { name: 'Approve vendor' }).hasAttribute('disabled')).toBe(true)
})
