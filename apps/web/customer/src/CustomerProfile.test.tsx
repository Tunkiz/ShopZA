import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { StrictMode } from 'react'
import { cleanup, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { BrowserRouter, MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from './App'
import { MarketplaceLocationProvider } from './MarketplaceLocation'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  Reflect.deleteProperty(HTMLDialogElement.prototype, 'showModal')
  Reflect.deleteProperty(HTMLDialogElement.prototype, 'close')
  window.history.replaceState(null, '', '/')
})

function renderProfile() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(<QueryClientProvider client={client}><MemoryRouter initialEntries={['/account/profile']}><MarketplaceLocationProvider><App /></MarketplaceLocationProvider></MemoryRouter></QueryClientProvider>)
}

describe('customer profile', () => {
  it('lists sessions and retries a failed individual sign out', async () => {
    const currentId = 'A'.repeat(64)
    const otherId = 'B'.repeat(64)
    let attempts = 0
    let revoked = false
    const fetchMock = vi.fn(async (url: string, options?: RequestInit) => {
      if (url.endsWith('/session')) return new Response(null, { status: 204 })
      if (url.endsWith('/sessions')) return Response.json({ incomplete: false, sessions: [
        { id: currentId, current: true, issuedAt: null, device: null },
        ...(revoked ? [] : [{ id: otherId, current: false, issuedAt: '2026-12-19T12:00:00Z', device: 'Chrome on Windows' }]),
      ] })
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      if (url.endsWith(`/sessions/${otherId}/revoke`) && options?.method === 'POST') {
        if (++attempts === 1) return new Response(null, { status: 503 })
        revoked = true
        return new Response(null, { status: 204 })
      }
      throw new Error(`Unexpected request: ${url}`)
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })
    render(<QueryClientProvider client={client}><MemoryRouter initialEntries={['/account/security']}><MarketplaceLocationProvider><App /></MarketplaceLocationProvider></MemoryRouter></QueryClientProvider>)
    expect(await screen.findByText('Chrome on Windows')).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'Sign out this device' }))
    expect((await screen.findByRole('alert')).textContent).toContain('could not sign out that device')
    await user.click(screen.getByRole('button', { name: 'Sign out this device' }))
    await waitFor(() => expect(screen.queryByText('Chrome on Windows')).toBeNull())
    const action = fetchMock.mock.calls.find(([url]) => url.endsWith(`/sessions/${otherId}/revoke`))
    expect(new Headers(action?.[1]?.headers).get('X-CSRF-TOKEN')).toBe('csrf-token')
  })

  it('confirms sign out everywhere and handles a failed attempt', async () => {
    Object.defineProperty(HTMLDialogElement.prototype, 'showModal', {
      configurable: true, value() { this.setAttribute('open', '') },
    })
    Object.defineProperty(HTMLDialogElement.prototype, 'close', {
      configurable: true, value() { this.removeAttribute('open') },
    })
    let attempts = 0
    const fetchMock = vi.fn(async (url: string, options?: RequestInit) => {
      if (url.endsWith('/session')) return new Response(null, { status: 204 })
      if (url.endsWith('/sessions')) return Response.json({ sessions: [], incomplete: false })
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      if (url.endsWith('/logout-everywhere') && options?.method === 'POST')
        return new Response(null, { status: ++attempts === 1 ? 503 : 204 })
      throw new Error(`Unexpected request: ${url}`)
    })
    vi.stubGlobal('fetch', fetchMock)
    const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })
    window.history.replaceState(null, '', '/account/security')
    render(<StrictMode><QueryClientProvider client={client}><BrowserRouter><MarketplaceLocationProvider><App /></MarketplaceLocationProvider></BrowserRouter></QueryClientProvider></StrictMode>)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Sign out everywhere' }))
    let dialog = screen.getByRole('dialog')
    await user.click(within(dialog).getByRole('button', { name: 'Cancel' }))
    expect(attempts).toBe(0)
    await user.click(screen.getByRole('button', { name: 'Sign out everywhere' }))
    dialog = screen.getByRole('dialog')
    await user.click(within(dialog).getByRole('button', { name: 'Sign out everywhere' }))
    expect((await within(dialog).findByRole('alert')).textContent).toContain('could not sign you out everywhere')
    await user.click(within(dialog).getByRole('button', { name: 'Sign out everywhere' }))
    expect(await screen.findByRole('heading', { name: 'Signed out' })).toBeTruthy()
    expect(window.location.pathname).toBe('/signed-out')
    const action = fetchMock.mock.calls.find(([url]) => url.endsWith('/logout-everywhere'))
    expect(new Headers(action?.[1]?.headers).get('X-CSRF-TOKEN')).toBe('csrf-token')
  })

  it('changes the password with CSRF and keeps the current session', async () => {
    const fetchMock = vi.fn(async (url: string, options?: RequestInit) => {
      if (url.endsWith('/session')) return new Response(null, { status: 204 })
      if (url.endsWith('/sessions')) return Response.json({ sessions: [], incomplete: false })
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      if (url.endsWith('/change-password') && options?.method === 'POST') return new Response(null, { status: 204 })
      throw new Error(`Unexpected request: ${url}`)
    })
    vi.stubGlobal('fetch', fetchMock)
    const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })
    window.history.replaceState(null, '', '/account/security')
    render(<StrictMode><QueryClientProvider client={client}><BrowserRouter><MarketplaceLocationProvider><App /></MarketplaceLocationProvider></BrowserRouter></QueryClientProvider></StrictMode>)
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('Current password'), 'ValidPass1!')
    await user.type(screen.getByLabelText('New password'), 'ChangedPass1!')
    await user.click(screen.getByRole('button', { name: 'Change password' }))
    expect(await screen.findByText('Password changed. Other devices were signed out.')).toBeTruthy()
    expect(window.location.pathname).toBe('/account/security')
    expect(screen.getByRole('button', { name: 'Sign out' })).toBeTruthy()
    expect((screen.getByLabelText('Current password') as HTMLInputElement).value).toBe('')
    const action = fetchMock.mock.calls.find(([url]) => url.endsWith('/change-password'))
    expect(JSON.parse(String(action?.[1]?.body))).toEqual({ currentPassword: 'ValidPass1!', newPassword: 'ChangedPass1!' })
    expect(new Headers(action?.[1]?.headers).get('X-CSRF-TOKEN')).toBe('csrf-token')
  })

  it('keeps the customer signed in if the current password is incorrect', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) => {
      if (url.endsWith('/session')) return new Response(null, { status: 204 })
      if (url.endsWith('/sessions')) return Response.json({ sessions: [], incomplete: false })
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      if (url.endsWith('/change-password')) return new Response(null, { status: 400 })
      throw new Error(`Unexpected request: ${url}`)
    }))
    const user = userEvent.setup()
    const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })
    render(<QueryClientProvider client={client}><MemoryRouter initialEntries={['/account/security']}><MarketplaceLocationProvider><App /></MarketplaceLocationProvider></MemoryRouter></QueryClientProvider>)
    await user.type(await screen.findByLabelText('Current password'), 'WrongPass1!')
    await user.type(screen.getByLabelText('New password'), 'ChangedPass1!')
    await user.click(screen.getByRole('button', { name: 'Change password' }))
    expect((await screen.findByRole('alert')).textContent).toContain('Your current password is incorrect.')
    expect(screen.getByRole('button', { name: 'Sign out' })).toBeTruthy()
  })

  it('updates details using CSRF and leaves the email unchanged', async () => {
    let firstName = 'Test'
    const fetchMock = vi.fn(async (url: string, options?: RequestInit) => {
      if (url.endsWith('/session')) return new Response(null, { status: 204 })
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      if (url.endsWith('/profile') && options?.method === 'PUT') {
        firstName = 'Updated'
        return new Response(null, { status: 204 })
      }
      if (url.endsWith('/profile')) return Response.json({ firstName, lastName: 'Customer', phoneNumber: '0123456789', email: 'customer@example.test' })
      throw new Error('Unexpected request')
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderProfile()
    const first = await screen.findByLabelText('First name')
    await user.clear(first)
    await user.type(first, 'Updated')
    await user.click(screen.getByRole('button', { name: 'Save changes' }))
    await screen.findByText('Your details have been saved.')
    await waitFor(() => expect((first as HTMLInputElement).value).toBe('Updated'))
    const action = fetchMock.mock.calls.find(([, options]) => options?.method === 'PUT')
    expect(JSON.parse(String(action?.[1]?.body))).toEqual({ firstName: 'Updated', lastName: 'Customer', phoneNumber: '0123456789' })
    expect(new Headers(action?.[1]?.headers).get('X-CSRF-TOKEN')).toBe('csrf-token')
    expect((screen.getByLabelText('Email address') as HTMLInputElement).disabled).toBe(true)
  })

  it('shows an error when the profile cannot be loaded', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) => {
      if (url.endsWith('/session')) return new Response(null, { status: 204 })
      if (url.endsWith('/profile')) return new Response(null, { status: 500 })
      throw new Error('Unexpected request')
    }))
    renderProfile()
    expect((await screen.findByRole('alert')).textContent).toContain('We could not load your details.')
    expect(screen.getByRole('button', { name: 'Retry' })).toBeTruthy()
  })

  it('validates required fields and reports a failed save', async () => {
    const fetchMock = vi.fn(async (url: string, options?: RequestInit) => {
      if (url.endsWith('/session')) return new Response(null, { status: 204 })
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      if (options?.method === 'PUT') return new Response(null, { status: 500 })
      if (url.endsWith('/profile')) return Response.json({ firstName: 'Test', lastName: 'Customer', phoneNumber: '0123456789', email: 'customer@example.test' })
      throw new Error('Unexpected request')
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderProfile()
    const first = await screen.findByLabelText('First name')
    await user.clear(first)
    await user.click(screen.getByRole('button', { name: 'Save changes' }))
    expect(await screen.findByText('Enter your first name.')).toBeTruthy()
    expect(fetchMock.mock.calls.some(([, options]) => options?.method === 'PUT')).toBe(false)
    await user.type(first, 'Test')
    await user.click(screen.getByRole('button', { name: 'Save changes' }))
    expect((await screen.findByRole('alert')).textContent).toContain('We could not save your details.')
  })
})
