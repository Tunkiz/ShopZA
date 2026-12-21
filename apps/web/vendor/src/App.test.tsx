import { cleanup, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from './App'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

describe('vendor sign-in', () => {
  it('signs in and out using antiforgery tokens', async () => {
    const fetchMock = vi.fn(async (url: string, _options?: RequestInit) => {
      if (url.endsWith('/session')) return new Response(null, { status: 401 })
      if (url.endsWith('/api/v1/vendors/me')) return new Response(null, { status: 404 })
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      return new Response(null, { status: 204 })
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    render(<App />)
    await user.type(await screen.findByLabelText('Email'), 'vendor@example.test')
    await user.type(screen.getByLabelText('Password'), 'Password1!')
    await user.click(screen.getByRole('button', { name: 'Continue' }))
    expect(await screen.findByRole('heading', { name: 'Apply to sell' })).toBeTruthy()
    await waitFor(() => expect(document.title).toBe('Apply to sell - ShopZA Vendor'))
    await user.click(screen.getByRole('button', { name: 'Sign out' }))
    expect(await screen.findByRole('heading', { name: 'Vendor sign-in' })).toBeTruthy()
    expect((screen.getByLabelText('Password') as HTMLInputElement).value).toBe('')
    const posts = fetchMock.mock.calls.filter(([, options]) => options?.method === 'POST')
    expect(posts.map(([url]) => url)).toEqual(['/api/v1/vendors/auth/login', '/api/v1/vendors/auth/logout'])
    expect(posts.every(([, options]) => new Headers(options?.headers).get('X-CSRF-TOKEN') === 'csrf-token')).toBe(true)
  })

  it('surfaces disabled sign-in without opening the dashboard', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) => {
      if (url.endsWith('/session')) return new Response(null, { status: 401 })
      if (url.endsWith('/api/v1/vendors/me')) return new Response(null, { status: 404 })
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      return new Response(null, { status: 503 })
    }))
    const user = userEvent.setup()
    render(<App />)
    await user.type(await screen.findByLabelText('Email'), 'vendor@example.test')
    await user.type(screen.getByLabelText('Password'), 'Password1!')
    await user.click(screen.getByRole('button', { name: 'Continue' }))
    await waitFor(() => expect(screen.getByRole('alert').textContent).toContain('Vendor sign-in is unavailable.'))
    expect(screen.queryByRole('heading', { name: 'Apply to sell' })).toBeNull()
  })

  it('requires a second factor after a password challenge', async () => {
    const fetchMock = vi.fn(async (url: string) => {
      if (url.endsWith('/session')) return new Response(null, { status: 401 })
      if (url.endsWith('/api/v1/vendors/me')) return new Response(null, { status: 404 })
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      if (url.endsWith('/login')) return new Response(null, { status: 202 })
      return new Response(null, { status: 204 })
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    render(<App />)
    await user.type(await screen.findByLabelText('Email'), 'vendor@example.test')
    await user.type(screen.getByLabelText('Password'), 'Password1!')
    await user.click(screen.getByRole('button', { name: 'Continue' }))
    expect(await screen.findByRole('heading', { name: 'Two-step verification' })).toBeTruthy()
    expect(screen.queryByRole('heading', { name: 'Dashboard' })).toBeNull()
    await user.type(screen.getByLabelText('Verification code'), '123456')
    await user.click(screen.getByRole('button', { name: 'Verify' }))
    expect(await screen.findByRole('heading', { name: 'Apply to sell' })).toBeTruthy()
  })

  it('shows recovery codes once setup is confirmed', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) => {
      if (url.endsWith('/session')) return new Response(null, { status: 204 })
      if (url.endsWith('/api/v1/vendors/me')) return new Response(null, { status: 404 })
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      if (url.endsWith('/mfa')) return Response.json({ enabled: true, enrolled: false })
      if (url.endsWith('/enrollment')) return Response.json({ secret: 'SETUPKEY' })
      if (url.endsWith('/confirm')) return Response.json({ recoveryCodes: ['RECOVERYCODE'] })
      return new Response(null, { status: 404 })
    }))
    const user = userEvent.setup()
    render(<App />)
    await user.click(await screen.findByRole('button', { name: 'Two-step verification' }))
    await user.type(await screen.findByLabelText('Current password'), 'Password1!')
    await user.click(screen.getByRole('button', { name: 'Start setup' }))
    expect(await screen.findByText('SETUPKEY')).toBeTruthy()
    await user.type(screen.getByLabelText('Authenticator code'), '123456')
    await user.click(screen.getByRole('button', { name: 'Confirm setup' }))
    expect(await screen.findByText('RECOVERYCODE')).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'I saved my codes; sign in' }))
    expect(await screen.findByRole('heading', { name: 'Vendor sign-in' })).toBeTruthy()
  })

  it('allows retrying a failed session check', async () => {
    const fetchMock = vi.fn()
      .mockRejectedValueOnce(new Error('Network unavailable'))
      .mockResolvedValueOnce(new Response(null, { status: 401 }))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    render(<App />)
    expect(await screen.findByRole('alert')).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'Retry' }))
    expect(await screen.findByRole('heading', { name: 'Vendor sign-in' })).toBeTruthy()
  })
})
