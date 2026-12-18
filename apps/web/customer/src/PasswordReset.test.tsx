import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ForgotPasswordPage, PasswordResetDonePage, PasswordResetExpiredPage, PasswordResetPage, PasswordResetSentPage } from './PasswordReset'

function Location() {
  const { pathname, hash } = useLocation()
  return <div data-testid="location">{pathname}{hash}</div>
}

function renderPage(path: string) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })
  render(<QueryClientProvider client={client}>
    <MemoryRouter initialEntries={[path]}>
      <Routes>
        <Route path="/forgot-password" element={<ForgotPasswordPage />} />
        <Route path="/forgot-password/sent" element={<PasswordResetSentPage />} />
        <Route path="/reset-password" element={<PasswordResetPage />} />
        <Route path="/reset-password/done" element={<PasswordResetDonePage />} />
        <Route path="/reset-password/expired" element={<PasswordResetExpiredPage />} />
      </Routes>
      <Location />
    </MemoryRouter>
  </QueryClientProvider>)
}

function csrfResponse() {
  return new Response(JSON.stringify({ token: 'test-csrf-token' }), { status: 200 })
}

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

describe('customer password reset', () => {
  it('sends an antiforgery-protected request and displays an account-independent confirmation', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce(csrfResponse()).mockResolvedValueOnce(new Response(null, { status: 202 }))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/forgot-password')
    await user.type(screen.getByLabelText('Email address'), 'sample@example.test')
    await user.click(screen.getByRole('button', { name: 'Send reset link' }))
    expect(await screen.findByRole('heading', { name: 'Check your email' })).toBeTruthy()
    expect(screen.getByText(/If there is a ShopZA account/)).toBeTruthy()
    const [url, options] = fetchMock.mock.calls[1]
    expect(url).toBe('/api/v1/auth/forgot-password')
    expect(options.headers['X-CSRF-TOKEN']).toBe('test-csrf-token')
    expect(JSON.parse(options.body)).toEqual({ email: 'sample@example.test' })
  })

  it('reports throttling without displaying a success confirmation', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce(csrfResponse()).mockResolvedValueOnce(new Response(null, { status: 429 })))
    const user = userEvent.setup()
    renderPage('/forgot-password')
    await user.type(screen.getByLabelText('Email address'), 'sample@example.test')
    await user.click(screen.getByRole('button', { name: 'Send reset link' }))
    expect((await screen.findByRole('alert')).textContent).toContain('Too many requests')
    expect(screen.queryByRole('heading', { name: 'Check your email' })).toBeNull()
  })

  it('removes the reset secret from the URL, checks matching passwords and submits once valid', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce(csrfResponse()).mockResolvedValueOnce(new Response(null, { status: 204 }))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/reset-password#id=0123456789abcdef0123456789abcdef&token=sample_token')
    await waitFor(() => expect(screen.getByTestId('location').textContent).toBe('/reset-password'))
    await user.type(screen.getByLabelText('New password'), 'ChangedPass1!')
    await user.type(screen.getByLabelText('Repeat the new password'), 'WrongPass1!')
    await user.click(screen.getByRole('button', { name: 'Change password' }))
    expect(await screen.findByText('Passwords do not match.')).toBeTruthy()
    expect(fetchMock).not.toHaveBeenCalled()
    await user.clear(screen.getByLabelText(/Repeat the new password/))
    await user.type(screen.getByLabelText(/Repeat the new password/), 'ChangedPass1!')
    await user.click(screen.getByRole('button', { name: 'Change password' }))
    expect(await screen.findByRole('heading', { name: 'Password changed' })).toBeTruthy()
    const [url, options] = fetchMock.mock.calls[1]
    expect(url).toBe('/api/v1/auth/reset-password')
    expect(options.headers['X-CSRF-TOKEN']).toBe('test-csrf-token')
    expect(JSON.parse(options.body)).toEqual({
      userId: '0123456789abcdef0123456789abcdef', token: 'sample_token', password: 'ChangedPass1!',
    })
  })

  it('shows an expired-link screen for missing or rejected tokens', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce(csrfResponse()).mockResolvedValueOnce(new Response(null, { status: 400 })))
    const user = userEvent.setup()
    renderPage('/reset-password#id=0123456789abcdef0123456789abcdef&token=sample_token')
    await user.type(screen.getByLabelText('New password'), 'ChangedPass1!')
    await user.type(screen.getByLabelText('Repeat the new password'), 'ChangedPass1!')
    await user.click(screen.getByRole('button', { name: 'Change password' }))
    expect(await screen.findByRole('heading', { name: 'This link no longer works' })).toBeTruthy()
    cleanup()
    renderPage('/reset-password')
    expect(await screen.findByRole('heading', { name: 'This link no longer works' })).toBeTruthy()
  })

  it('keeps the form on server failure', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce(csrfResponse()).mockResolvedValueOnce(new Response(null, { status: 503 })))
    const user = userEvent.setup()
    renderPage('/reset-password#id=0123456789abcdef0123456789abcdef&token=sample_token')
    await user.type(screen.getByLabelText('New password'), 'ChangedPass1!')
    await user.type(screen.getByLabelText('Repeat the new password'), 'ChangedPass1!')
    await user.click(screen.getByRole('button', { name: 'Change password' }))
    expect((await screen.findByRole('alert')).textContent).toContain('could not change your password')
    expect(screen.getByRole('heading', { name: 'Choose a new password' })).toBeTruthy()
  })
})
