import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from './App'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

function renderApp() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(<QueryClientProvider client={client}><MemoryRouter><App /></MemoryRouter></QueryClientProvider>)
}

describe('administrator sign-in', () => {
  it('requires both steps and signs out', async () => {
    const fetchMock = vi.fn(async (url: string, _options?: RequestInit) => {
      if (url.endsWith('/session')) return new Response(null, { status: 401 })
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      return new Response(null, { status: 204 })
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderApp()

    await user.type(await screen.findByLabelText('Email'), 'admin@example.test')
    await user.type(screen.getByLabelText('Password'), 'Password1!')
    await user.click(screen.getByRole('button', { name: 'Continue' }))
    expect(await screen.findByRole('heading', { name: 'Two-step sign-in' })).toBeTruthy()
    expect(screen.queryByRole('heading', { name: 'Dashboard' })).toBeNull()
    await user.type(screen.getByLabelText('Authenticator or recovery code'), '123456')
    expect((screen.getByLabelText('Authenticator or recovery code') as HTMLInputElement).value).toBe('123456')
    await user.click(screen.getByRole('button', { name: 'Verify and sign in' }))
    expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeTruthy()
    await user.click(screen.getByRole('button', { name: 'Sign out' }))
    expect(await screen.findByRole('heading', { name: 'Admin sign-in' })).toBeTruthy()

    const posted = fetchMock.mock.calls.filter(([, options]) => options?.method === 'POST')
    expect(posted.map(([url]) => url)).toEqual([
      '/api/v1/admin/auth/login', '/api/v1/admin/auth/verify', '/api/v1/admin/auth/logout',
    ])
    expect(posted.every(([, options]) => new Headers(options?.headers).get('X-CSRF-TOKEN') === 'csrf-token')).toBe(true)
  })

  it('shows a rejected login without displaying the dashboard', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) => {
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      return new Response(null, { status: 401 })
    }))
    const user = userEvent.setup()
    renderApp()
    await user.type(await screen.findByLabelText('Email'), 'admin@example.test')
    await user.type(screen.getByLabelText('Password'), 'WrongPassword1!')
    await user.click(screen.getByRole('button', { name: 'Continue' }))
    await waitFor(() => expect(screen.getByRole('alert').textContent).toContain('Invalid email or password.'))
    expect(screen.queryByRole('heading', { name: 'Dashboard' })).toBeNull()
  })
})
