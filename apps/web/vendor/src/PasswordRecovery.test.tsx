import { cleanup, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from './App'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  window.history.replaceState(null, '', '/')
})

describe('vendor password recovery', () => {
  it('submits a private reset request using antiforgery', async () => {
    window.history.replaceState(null, '', '/forgot-password')
    const fetchMock = vi.fn(async (url: string) => {
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      if (url.endsWith('/forgot-password')) return new Response(null, { status: 202 })
      throw new Error('Unexpected request')
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    render(<App />)
    await user.type(screen.getByLabelText('Email'), 'vendor@example.test')
    await user.click(screen.getByRole('button', { name: 'Send reset link' }))
    expect(await screen.findByRole('heading', { name: 'Check your email' })).toBeTruthy()
    const action = fetchMock.mock.calls.find(([url]) => url.endsWith('/forgot-password'))
    expect(action?.[0]).toBe('/api/v1/vendors/auth/forgot-password')
  })

  it('removes the reset secret from the address and submits the new password', async () => {
    window.history.replaceState(null, '', '/reset-password#id=00000000000070008000000000000001&token=token_123')
    const fetchMock = vi.fn(async (url: string, _options?: RequestInit) => {
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      if (url.endsWith('/reset-password')) return new Response(null, { status: 204 })
      throw new Error('Unexpected request')
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    render(<App />)
    await waitFor(() => expect(window.location.hash).toBe(''))
    await user.type(screen.getByLabelText('New password'), 'ChangedPass1!')
    await user.type(screen.getByLabelText('Repeat the new password'), 'ChangedPass1!')
    await user.click(screen.getByRole('button', { name: 'Change password' }))
    expect(await screen.findByRole('heading', { name: 'Password changed' })).toBeTruthy()
    const action = fetchMock.mock.calls.find(([url]) => url.endsWith('/reset-password'))
    expect(action?.[1]?.body).toBe(JSON.stringify({
      userId: '00000000000070008000000000000001', token: 'token_123', password: 'ChangedPass1!',
    }))
    expect(new Headers(action?.[1]?.headers).get('X-CSRF-TOKEN')).toBe('csrf-token')
  })

  it('handles invalid and expired links without sending a password', async () => {
    window.history.replaceState(null, '', '/reset-password#id=bad&token=bad')
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)
    render(<App />)
    expect(screen.getByRole('heading', { name: 'This link no longer works' })).toBeTruthy()
    expect(fetchMock).not.toHaveBeenCalled()
    expect(window.location.hash).toBe('')
  })

  it('reports disabled recovery without claiming an email was sent', async () => {
    window.history.replaceState(null, '', '/forgot-password')
    vi.stubGlobal('fetch', vi.fn(async (url: string) => url.endsWith('/antiforgery')
      ? Response.json({ token: 'csrf-token' }) : new Response(null, { status: 503 })))
    const user = userEvent.setup()
    render(<App />)
    await user.type(screen.getByLabelText('Email'), 'vendor@example.test')
    await user.click(screen.getByRole('button', { name: 'Send reset link' }))
    expect((await screen.findByRole('alert')).textContent).toContain('Password recovery is unavailable.')
    expect(screen.queryByRole('heading', { name: 'Check your email' })).toBeNull()
  })
})
