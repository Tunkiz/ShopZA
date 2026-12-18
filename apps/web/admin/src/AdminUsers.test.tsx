import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from './App'

const id = '00000000-0000-7000-8000-000000000001'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  Reflect.deleteProperty(HTMLDialogElement.prototype, 'showModal')
  Reflect.deleteProperty(HTMLDialogElement.prototype, 'close')
})

function renderSettings() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(<QueryClientProvider client={client}><MemoryRouter initialEntries={['/admin/settings']}><App /></MemoryRouter></QueryClientProvider>)
}

function enableDialog() {
  Object.defineProperty(HTMLDialogElement.prototype, 'showModal', {
    configurable: true, value() { this.setAttribute('open', '') },
  })
  Object.defineProperty(HTMLDialogElement.prototype, 'close', {
    configurable: true, value() { this.removeAttribute('open') },
  })
}

function result(canManage: boolean, disabled: boolean) {
  return {
    users: [{
      id, firstName: 'Test', lastName: 'Admin', email: 'admin@example.test', role: 'Administrator',
      twoFactorEnabled: true, status: disabled ? 'Disabled' : 'Active', lastSignIn: null,
      isCurrentUser: false, canChangeAccess: true,
    }],
    page: 1, hasMore: false, canManage,
  }
}

describe('admin user management', () => {
  it('only shows access actions to a SuperAdministrator', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) => {
      if (url.endsWith('/session')) return new Response(null, { status: 204 })
      if (url.includes('/admin/users')) return Response.json(result(false, false))
      throw new Error('Unexpected request')
    }))
    renderSettings()
    expect(await screen.findByText('admin@example.test')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Disable' })).toBeNull()
    expect(screen.getAllByText('SuperAdministrator only').length).toBeGreaterThan(0)
  })

  it('requires an audit reason and refreshes access after a change', async () => {
    enableDialog()
    let disabled = false
    const fetchMock = vi.fn(async (url: string, options?: RequestInit) => {
      if (url.endsWith('/session')) return new Response(null, { status: 204 })
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      if (url.endsWith('/disable') && options?.method === 'POST') {
        disabled = true
        return new Response(null, { status: 204 })
      }
      if (url.includes('/admin/users')) return Response.json(result(true, disabled))
      throw new Error('Unexpected request')
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderSettings()
    await user.click(await screen.findByRole('button', { name: 'Disable' }))
    await user.click(screen.getByRole('button', { name: 'Disable admin' }))
    expect(await screen.findByText('Enter at least 10 characters.')).toBeTruthy()
    await user.type(screen.getByRole('textbox', { name: /Reason/ }), 'Security review completed')
    await user.click(screen.getByRole('button', { name: 'Disable admin' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(await screen.findByRole('button', { name: 'Enable' })).toBeTruthy()
    const action = fetchMock.mock.calls.find(([url]) => url.endsWith('/disable'))
    expect(action?.[1]?.body).toBe(JSON.stringify({ reason: 'Security review completed' }))
    expect(new Headers(action?.[1]?.headers).get('X-CSRF-TOKEN')).toBe('csrf-token')
  })

  it('keeps the dialog open when the access change conflicts', async () => {
    enableDialog()
    vi.stubGlobal('fetch', vi.fn(async (url: string, options?: RequestInit) => {
      if (url.endsWith('/session')) return new Response(null, { status: 204 })
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      if (options?.method === 'POST') return new Response(null, { status: 409 })
      if (url.includes('/admin/users')) return Response.json(result(true, false))
      throw new Error('Unexpected request')
    }))
    const user = userEvent.setup()
    renderSettings()
    await user.click(await screen.findByRole('button', { name: 'Disable' }))
    await user.type(screen.getByRole('textbox', { name: /Reason/ }), 'Security review completed')
    await user.click(screen.getByRole('button', { name: 'Disable admin' }))
    expect((await screen.findByRole('alert')).textContent).toContain('Access could not be changed.')
    expect(screen.getByRole('dialog')).toBeTruthy()
  })
})
