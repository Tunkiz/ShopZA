import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { StrictMode } from 'react'
import { act, cleanup, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { BrowserRouter, MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from './App'
import { customerSessionQueryKey } from './identity-api'
import { MarketplaceLocationProvider } from './MarketplaceLocation'

function renderApp(path = '/login') {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[path]}><MarketplaceLocationProvider><App /></MarketplaceLocationProvider></MemoryRouter>
    </QueryClientProvider>,
  )
  return client
}

function csrfResponse() {
  return new Response(JSON.stringify({ token: 'test-csrf-token' }), { status: 200 })
}

afterEach(() => {
  cleanup()
  localStorage.clear()
  vi.unstubAllGlobals()
  window.history.replaceState(null, '', '/')
})

describe('customer session', () => {
  it('shows the shared cart quantity in the prototype header', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(null, { status: 401 })))
    const client = renderApp()
    await waitFor(() => expect(client.getQueryData(customerSessionQueryKey)).toBe(false))
    act(() => client.setQueryData(['cart'], { id: 'cart', stores: [], subtotal: 0, itemCount: 3 }))
    expect((await screen.findByRole('link', { name: 'Cart, 3 items' })).textContent).toContain('3')
    act(() => client.setQueryData(['cart'], { id: 'cart', stores: [], subtotal: 0, itemCount: 0 }))
    await waitFor(() => expect(screen.getByRole('navigation', { name: 'Account' }).querySelector('.cart-badge')).toBeNull())
  })

  it('reports an unavailable cart count and retries it', async () => {
    let cartAttempts = 0
    vi.stubGlobal('fetch', vi.fn(async (url: string) => {
      if (url === '/api/v1/auth/session') return new Response(null, { status: 401 })
      if (url === '/api/v1/categories') return Response.json([])
      if (url === '/api/v1/discovery/filters') return Response.json({ brands: [], cities: [], provinces: [] })
      if (url.startsWith('/api/v1/discovery/stores?')) return Response.json({ items: [], page: 1, pageSize: 48, totalCount: 0 })
      if (url.startsWith('/api/v1/discovery/products?')) return Response.json({ items: [], page: 1, pageSize: 24, totalCount: 0 })
      if (url === '/api/v1/carts/me') return ++cartAttempts === 1
        ? new Response(null, { status: 503 })
        : Response.json({ id: 'cart', guestCartToken: null, stores: [], subtotal: 0, itemCount: 2 })
      throw new Error(`Unexpected request: ${url}`)
    }))
    renderApp('/products')
    expect((await screen.findByRole('alert')).textContent).toContain('could not load your cart count')
    expect(screen.getByRole('link', { name: 'Cart, item count unavailable' })).toBeTruthy()
    await userEvent.setup().click(screen.getByRole('button', { name: 'Retry' }))
    expect(await screen.findByRole('link', { name: 'Cart, 2 items' })).toBeTruthy()
    expect(screen.queryByRole('alert')).toBeNull()
  })

  it('retries a failed guest-cart merge and clears cart caches on sign out', async () => {
    localStorage.setItem('shopza.guestCartToken', 'guest-token')
    let attempts = 0
    const fetchMock = vi.fn(async (url: string) => {
      if (url === '/api/v1/auth/session') return new Response(null, { status: 204 })
      if (url === '/api/v1/auth/antiforgery') return csrfResponse()
      if (url === '/api/v1/carts/me/merge') {
        attempts++
        return attempts === 1
          ? Response.json({ title: 'Merge failed' }, { status: 409 })
          : Response.json({ id: 'cart', guestCartToken: null, stores: [], subtotal: 0, itemCount: 0 })
      }
      if (url === '/api/v1/auth/logout') return new Response(null, { status: 204 })
      throw new Error(`Unexpected request: ${url}`)
    })
    vi.stubGlobal('fetch', fetchMock)
    const client = renderApp()
    const user = userEvent.setup()
    expect((await screen.findByRole('alert')).textContent).toContain('could not add your guest cart')
    expect(localStorage.getItem('shopza.guestCartToken')).toBe('guest-token')
    await user.click(screen.getByRole('button', { name: 'Retry' }))
    await waitFor(() => expect(localStorage.getItem('shopza.guestCartToken')).toBeNull())
    expect(attempts).toBe(2)
    client.setQueryData(['cart'], { id: 'account-cart' })
    await user.click(screen.getByRole('button', { name: 'Sign out' }))
    expect(await screen.findByRole('heading', { name: 'Signed out' })).toBeTruthy()
    expect(client.getQueryData(['cart'])).toBeUndefined()
    expect(client.getQueryData(['cart-merge'])).toBeUndefined()
  })

  it('does not show sign out to an anonymous customer', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(null, { status: 401 })))
    const client = renderApp()
    await waitFor(() => expect(client.getQueryData(customerSessionQueryKey)).toBe(false))
    expect(screen.queryByRole('button', { name: 'Sign out' })).toBeNull()
    expect(screen.queryByRole('alert')).toBeNull()
  })

  it('shows a session check failure and retries it', async () => {
    vi.stubGlobal('fetch', vi.fn()
      .mockResolvedValueOnce(new Response(null, { status: 503 }))
      .mockResolvedValueOnce(new Response(null, { status: 204 })))
    const user = userEvent.setup()
    renderApp()
    expect((await screen.findByRole('alert')).textContent).toContain('could not check your session')
    await user.click(screen.getByRole('button', { name: 'Retry' }))
    expect(await screen.findByRole('button', { name: 'Sign out' })).toBeTruthy()
    expect(screen.queryByRole('alert')).toBeNull()
  })

  it('disables sign out while pending and confirms only after the server succeeds', async () => {
    let finishLogout: (response: Response) => void = () => { throw new Error('Logout was not started') }
    const pending = new Promise<Response>((resolve) => { finishLogout = resolve })
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(new Response(null, { status: 204 }))
      .mockResolvedValueOnce(csrfResponse())
      .mockReturnValueOnce(pending)
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    const client = renderApp()
    await user.click(await screen.findByRole('button', { name: 'Sign out' }))
    expect((await screen.findByRole('button', { name: 'Signing out…' }) as HTMLButtonElement).disabled).toBe(true)
    expect(screen.getByRole('status').textContent).toContain('Signing you out')
    expect(screen.queryByRole('heading', { name: 'Signed out' })).toBeNull()
    await act(async () => { finishLogout(new Response(null, { status: 204 })) })
    expect(await screen.findByRole('heading', { name: 'Signed out' })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Sign in' }).getAttribute('href')).toBe('/login')
    expect(client.getQueryData(customerSessionQueryKey)).toBe(false)
    expect(screen.queryByRole('button', { name: 'Sign out' })).toBeNull()
    const [url, options] = fetchMock.mock.calls[2]
    expect(url).toBe('/api/v1/auth/logout')
    expect(options.method).toBe('POST')
    expect(options.credentials).toBe('same-origin')
    expect(options.headers['X-CSRF-TOKEN']).toBe('test-csrf-token')
  })

  it('keeps the page and session when sign out fails and permits a retry', async () => {
    vi.stubGlobal('fetch', vi.fn()
      .mockResolvedValueOnce(new Response(null, { status: 204 }))
      .mockResolvedValueOnce(csrfResponse())
      .mockResolvedValueOnce(new Response(null, { status: 503 }))
      .mockResolvedValueOnce(csrfResponse())
      .mockResolvedValueOnce(new Response(null, { status: 204 })))
    const user = userEvent.setup()
    renderApp()
    await user.click(await screen.findByRole('button', { name: 'Sign out' }))
    expect((await screen.findByRole('alert')).textContent).toContain('could not sign you out')
    expect(screen.getByRole('heading', { name: 'Sign in to your account' })).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'Sign out' }))
    expect(await screen.findByRole('heading', { name: 'Signed out' })).toBeTruthy()
  })

  it('shows the signed-out confirmation after leaving the protected profile', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string, options?: RequestInit) => {
      if (url === '/api/v1/auth/session') return new Response(null, { status: 204 })
      if (url === '/api/v1/customers/profile') return Response.json({
        firstName: 'Test', lastName: 'Customer', phoneNumber: '0123456789', email: 'test@example.test',
      })
      if (url === '/api/v1/auth/antiforgery') return csrfResponse()
      if (url === '/api/v1/auth/logout' && options?.method === 'POST') return new Response(null, { status: 204 })
      throw new Error(`Unexpected request: ${url}`)
    }))
    const user = userEvent.setup()
    const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })
    window.history.replaceState(null, '', '/account/profile')
    render(<StrictMode><QueryClientProvider client={client}><BrowserRouter><MarketplaceLocationProvider><App /></MarketplaceLocationProvider></BrowserRouter></QueryClientProvider></StrictMode>)
    expect(await screen.findByRole('heading', { name: 'Your details' })).toBeTruthy()
    await user.click(await screen.findByRole('button', { name: 'Sign out' }))
    await waitFor(() => expect(window.location.pathname).toBe('/signed-out'))
    expect(await screen.findByRole('heading', { name: 'Signed out' })).toBeTruthy()
    expect(screen.queryByRole('heading', { name: 'Sign in to your account' })).toBeNull()
    await act(async () => {
      window.history.pushState(null, '', '/account/profile')
      window.dispatchEvent(new PopStateEvent('popstate'))
    })
    expect(await screen.findByRole('heading', { name: 'Sign in to your account' })).toBeTruthy()
  })

  it('does not claim success if the antiforgery request fails', async () => {
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(new Response(null, { status: 204 }))
      .mockResolvedValueOnce(new Response(null, { status: 503 }))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderApp()
    await user.click(await screen.findByRole('button', { name: 'Sign out' }))
    expect((await screen.findByRole('alert')).textContent).toContain('could not sign you out')
    expect(screen.getByRole('button', { name: 'Sign out' })).toBeTruthy()
    expect(fetchMock).toHaveBeenCalledTimes(2)
  })

  it('does not show the confirmation on a direct visit', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(null, { status: 401 })))
    renderApp('/signed-out')
    expect(await screen.findByRole('heading', { name: 'Sign in to your account' })).toBeTruthy()
    expect(screen.queryByRole('heading', { name: 'Signed out' })).toBeNull()
  })

  it('updates the header after login even when an older session check completes late', async () => {
    let finishSession: (response: Response) => void = () => { throw new Error('Session check was not started') }
    const pending = new Promise<Response>((resolve) => { finishSession = resolve })
    vi.stubGlobal('fetch', vi.fn((url: string) => {
      if (url === '/api/v1/auth/session') return pending
      if (url === '/api/v1/auth/antiforgery') return Promise.resolve(csrfResponse())
      if (url === '/api/v1/auth/login') return Promise.resolve(new Response(null, { status: 204 }))
      if (url === '/health') return Promise.resolve(new Response(null, { status: 200 }))
      throw new Error(`Unexpected request: ${url}`)
    }))
    const user = userEvent.setup()
    const client = renderApp()
    await user.type(screen.getByLabelText('Email address'), 'sample@example.test')
    await user.type(screen.getByLabelText('Password'), 'Sample1!')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))
    expect(await screen.findByRole('button', { name: 'Sign out' })).toBeTruthy()
    await act(async () => { finishSession(new Response(null, { status: 401 })) })
    expect(client.getQueryData(customerSessionQueryKey)).toBe(true)
    expect(screen.getByRole('button', { name: 'Sign out' })).toBeTruthy()
  })

  it('ignores a session refresh that finishes after successful sign out', async () => {
    let finishSession: (response: Response) => void = () => { throw new Error('Refresh was not started') }
    let finishLogout: (response: Response) => void = () => { throw new Error('Logout was not started') }
    const refresh = new Promise<Response>((resolve) => { finishSession = resolve })
    const logout = new Promise<Response>((resolve) => { finishLogout = resolve })
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(new Response(null, { status: 204 }))
      .mockResolvedValueOnce(csrfResponse())
      .mockReturnValueOnce(logout)
      .mockReturnValueOnce(refresh)
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    const client = renderApp()
    await user.click(await screen.findByRole('button', { name: 'Sign out' }))
    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(3))
    void client.refetchQueries({ queryKey: customerSessionQueryKey })
    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(4))
    await act(async () => { finishLogout(new Response(null, { status: 204 })) })
    expect(await screen.findByRole('heading', { name: 'Signed out' })).toBeTruthy()
    await act(async () => { finishSession(new Response(null, { status: 204 })) })
    expect(client.getQueryData(customerSessionQueryKey)).toBe(false)
    expect(screen.queryByRole('button', { name: 'Sign out' })).toBeNull()
  })
})
