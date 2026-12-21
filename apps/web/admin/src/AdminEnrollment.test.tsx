import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { cleanup, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { MemoryRouter } from 'react-router-dom'
import { AdminEnrollment } from './AdminEnrollment'

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

describe('administrator invitation enrollment', () => {
  it('removes the token from the URL and requires the invitee to save recovery codes', async () => {
    window.history.replaceState(null, '', '/admin/enroll#token=invitation-token')
    const recoveryCodes = Array.from({ length: 10 }, (_, index) => `${'A'.repeat(25)}${'234567ABCD'[index]}`)
    const fetchMock = vi.fn(async (input: RequestInfo | URL, _options?: RequestInit) => {
      const url = String(input)
      if (url.endsWith('/antiforgery')) return Response.json({ token: 'csrf-token' })
      if (url.endsWith('/enrollment')) return Response.json({
        email: 'new-admin@example.test', role: 'Administrator', authenticatorKey: 'AUTHENTICATORKEY',
      })
      if (url.endsWith('/confirm')) return Response.json({ recoveryCodes })
      return new Response(null, { status: 404 })
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    const queryClient = new QueryClient()
    render(<QueryClientProvider client={queryClient}>
      <MemoryRouter><AdminEnrollment /></MemoryRouter>
    </QueryClientProvider>)

    expect(window.location.hash).toBe('')
    await user.type(screen.getByLabelText('First name'), 'New')
    await user.type(screen.getByLabelText('Surname'), 'Administrator')
    await user.type(screen.getByLabelText('Password'), 'NewAdminPassword1!')
    await user.type(screen.getByLabelText('Repeat password'), 'NewAdminPassword1!')
    await user.click(screen.getByRole('button', { name: 'Continue' }))
    expect(await screen.findByRole('heading', { name: 'Set up your authenticator' })).toBeTruthy()
    await user.type(screen.getByLabelText('6-digit authenticator code'), '123456')
    await user.click(screen.getByRole('button', { name: 'Verify and continue' }))
    expect(await screen.findByRole('heading', { name: 'Save your recovery codes' })).toBeTruthy()
    expect(screen.getByText('A'.repeat(26))).toBeTruthy()
    expect((screen.getByRole('button', { name: 'Finish setup' }) as HTMLButtonElement).disabled).toBe(true)
    await user.click(screen.getByLabelText('I saved these codes somewhere safe.'))
    expect((screen.getByRole('button', { name: 'Finish setup' }) as HTMLButtonElement).disabled).toBe(false)
    const enrollmentPost = fetchMock.mock.calls.find(([url]) => String(url).endsWith('/enrollment'))
    const body = enrollmentPost?.[1]?.body
    expect(typeof body).toBe('string')
    if (typeof body === 'string') expect(JSON.parse(body).token).toBe('invitation-token')
  })
})
