import { cleanup, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { VendorOnboarding } from './VendorOnboarding'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

describe('vendor onboarding', () => {
  it('saves business details as a draft before allowing document uploads', async () => {
    const application = {
      id: '550e8400-e29b-41d4-a716-446655440000',
      status: 'Draft',
      verificationStatus: 'Pending',
      businessName: 'Test Foods (Pty) Ltd',
      tradingName: 'Test Foods',
      registrationNumber: '2026/123456/07',
      vatNumber: null,
      businessType: 'Company',
      contactPerson: 'Test Owner',
      email: 'owner@example.test',
      phoneNumber: '+27115550100',
      businessAddress: '',
      city: 'Johannesburg',
      province: 'Gauteng',
      reviewReason: null,
      submittedAt: null,
      documents: [],
      firstStore: null,
    }
    const fetchMock = vi.fn(async (url: string, options?: RequestInit) => {
      if (url.endsWith('/api/v1/vendors/me') && options?.method === 'PUT') return Response.json(application)
      if (url.endsWith('/api/v1/vendors/me')) return new Response(null, { status: 404 })
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      throw new Error(`Unexpected request: ${url}`)
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    render(<VendorOnboarding onSignOut={() => {}} onMfaSetup={() => {}} pending={false} signOutError="" />)

    await user.type(await screen.findByRole('textbox', { name: /Registered business name/ }), application.businessName)
    await user.type(screen.getByRole('textbox', { name: /Trading name/ }), application.tradingName)
    await user.type(screen.getByRole('textbox', { name: /Company registration number/ }), application.registrationNumber)
    await user.selectOptions(screen.getByRole('combobox', { name: /Business type/ }), 'Company')
    await user.type(screen.getByRole('textbox', { name: /Authorised contact person/ }), application.contactPerson)
    await user.type(screen.getByRole('textbox', { name: /Business email/ }), application.email)
    await user.type(screen.getByRole('textbox', { name: /Phone number/ }), application.phoneNumber)
    await user.type(screen.getByRole('textbox', { name: /^City/ }), application.city)
    await user.type(screen.getByRole('textbox', { name: /^Province/ }), application.province)
    await user.click(screen.getByRole('button', { name: 'Continue' }))

    expect(await screen.findByRole('heading', { name: 'Verification documents' })).toBeTruthy()
    await waitFor(() => {
      const request = fetchMock.mock.calls.find(([, options]) => options?.method === 'PUT')
      expect(request).toBeTruthy()
      expect(request?.[0]).toBe('/api/v1/vendors/me')
      expect(new Headers(request?.[1]?.headers).get('X-CSRF-TOKEN')).toBe('csrf-token')
      expect(JSON.parse(String(request?.[1]?.body)).businessName).toBe(application.businessName)
    })
  })
})
