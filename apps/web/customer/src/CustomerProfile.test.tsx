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

function renderProfile() {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(<QueryClientProvider client={client}><MemoryRouter initialEntries={['/account/profile']}><App /></MemoryRouter></QueryClientProvider>)
}

describe('customer profile', () => {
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
