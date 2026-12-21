import { cleanup, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from './App'

const options = {
  termsUrl: 'https://legal.example.test/terms', termsVersion: 'v1',
  privacyUrl: 'https://legal.example.test/privacy', privacyVersion: 'p1',
  consentText: 'Approved authority and terms wording', consentVersion: 'c1',
}

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  window.history.replaceState(null, '', '/')
})

describe('vendor registration', () => {
  it('uses the displayed policy versions and shows a generic confirmation', async () => {
    window.history.replaceState(null, '', '/register')
    const fetchMock = vi.fn(async (url: string, _request?: RequestInit) => {
      if (url.endsWith('/registration/options')) return Response.json(options)
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      if (url.endsWith('/registration')) return new Response(null, { status: 202 })
      throw new Error('Unexpected request')
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    render(<App />)
    await user.type(await screen.findByLabelText('First name'), 'Test')
    await user.type(screen.getByLabelText('Surname'), 'Seller')
    await user.type(screen.getByLabelText('Email address'), 'seller@example.test')
    await user.type(screen.getByLabelText('Cellphone'), '+27820000000')
    await user.type(screen.getByLabelText('Password'), 'ValidPass1!')
    expect(screen.getByRole('link', { name: 'Terms of use' }).getAttribute('href')).toBe(options.termsUrl)
    await user.click(screen.getByRole('checkbox', { name: options.consentText }))
    await user.click(screen.getByRole('button', { name: 'Create account' }))
    expect(await screen.findByRole('heading', { name: 'Check your email' })).toBeTruthy()
    const request = fetchMock.mock.calls.find(([url]) => url.endsWith('/registration'))
    expect(JSON.parse(String(request?.[1]?.body))).toEqual({
      firstName: 'Test', lastName: 'Seller', email: 'seller@example.test', phoneNumber: '+27820000000',
      password: 'ValidPass1!', accepted: true, ...options,
    })
    expect(new Headers(request?.[1]?.headers).get('X-CSRF-TOKEN')).toBe('csrf-token')
  })

  it('requires an explicit confirmation click and clears the link fragment', async () => {
    window.history.replaceState(null, '', '/register/verify#id=00000000000070008000000000000001&token=token_123')
    const fetchMock = vi.fn(async (url: string, _request?: RequestInit) => {
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      if (url.endsWith('/registration/verify')) return new Response(null, { status: 204 })
      throw new Error('Unexpected request')
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    render(<App />)
    await waitFor(() => expect(window.location.hash).toBe(''))
    expect(fetchMock).not.toHaveBeenCalled()
    await user.click(screen.getByRole('button', { name: 'Confirm email' }))
    expect(await screen.findByRole('heading', { name: 'Email confirmed' })).toBeTruthy()
    expect(screen.getByText(/cannot sell until your business is reviewed/)).toBeTruthy()
    const action = fetchMock.mock.calls.find(([url]) => url.endsWith('/registration/verify'))
    expect(JSON.parse(String(action?.[1]?.body))).toEqual({
      userId: '00000000000070008000000000000001', token: 'token_123',
    })
  })

  it('offers a generic resend request for an expired link', async () => {
    window.history.replaceState(null, '', '/register/resend')
    const fetchMock = vi.fn(async (url: string) => {
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      if (url.endsWith('/registration/resend')) return new Response(null, { status: 202 })
      throw new Error('Unexpected request')
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    render(<App />)
    await user.type(screen.getByLabelText('Email address'), 'seller@example.test')
    await user.click(screen.getByRole('button', { name: 'Send the link' }))
    expect(await screen.findByRole('heading', { name: 'Check your email' })).toBeTruthy()
  })

  it('does not present a registration form when policy is unavailable', async () => {
    window.history.replaceState(null, '', '/register')
    vi.stubGlobal('fetch', vi.fn(async () => new Response(null, { status: 503 })))
    render(<App />)
    expect((await screen.findByRole('alert')).textContent).toContain('Registration is unavailable.')
    expect(screen.queryByRole('button', { name: 'Create account' })).toBeNull()
  })
})
