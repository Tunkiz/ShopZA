import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { act, cleanup, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { EmailVerifiedPage, RegisterPage, RegistrationPendingPage, ResendVerificationPage, ResendVerificationSentPage, VerifyEmailPage } from './Registration'
import { LoginPage } from './Login'

function Location() {
  const { pathname } = useLocation()
  return <div data-testid="location">{pathname}</div>
}

function renderPage(path: string, state?: { resendAvailableAt: number }) {
  const client = new QueryClient({ defaultOptions: { mutations: { retry: false } } })
  return render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[{ pathname: path, state }]}>
        <Routes>
          <Route path="/" element={<h1>Home</h1>} />
          <Route path="/login" element={<LoginPage />} />
          <Route path="/register" element={<RegisterPage />} />
          <Route path="/registration-pending" element={<RegistrationPendingPage />} />
          <Route path="/verify-email" element={<VerifyEmailPage />} />
          <Route path="/resend-verification" element={<ResendVerificationPage />} />
          <Route path="/resend-verification-sent" element={<ResendVerificationSentPage />} />
          <Route path="/email-verified" element={<EmailVerifiedPage />} />
        </Routes>
        <Location />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

function csrfResponse() {
  return new Response(JSON.stringify({ token: 'test-csrf-token' }), {
    status: 200,
    headers: { 'Content-Type': 'application/json' },
  })
}

async function fillRegistration(user: ReturnType<typeof userEvent.setup>) {
  await user.type(screen.getByLabelText('First name'), 'Sample')
  await user.type(screen.getByLabelText('Last name'), 'Customer')
  await user.type(screen.getByLabelText('Email address'), 'sample@example.test')
  await user.type(screen.getByLabelText('Cellphone number'), '0123456789')
  await user.type(screen.getByLabelText('Password'), 'Sample1!')
  await user.type(screen.getByLabelText('Confirm password'), 'Sample1!')
}

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
  vi.useRealTimers()
  localStorage.clear()
})

describe('resend verification', () => {
  it('links from verification and rejects an invalid email before making a request', async () => {
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/verify-email')
    await user.click(screen.getByRole('link', { name: 'Resend verification code' }))
    await user.click(screen.getByRole('button', { name: 'Send verification code' }))
    expect(await screen.findByText('Enter a valid email address.')).toBeTruthy()
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('requests a code and displays the server cooldown without exposing the address', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce(csrfResponse()).mockResolvedValueOnce(
      new Response(null, { status: 202, headers: { 'Retry-After': '60' } }),
    )
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/resend-verification')
    await user.type(screen.getByLabelText('Email address'), 'sample@example.test')
    await user.click(screen.getByRole('button', { name: 'Send verification code' }))
    expect(await screen.findByText('If the email address is eligible, verification instructions will be sent.')).toBeTruthy()
    expect(screen.getByRole('timer').textContent).toContain('01:00')
    expect((screen.getByRole('button', { name: 'Resend verification code' }) as HTMLButtonElement).disabled).toBe(true)
    const [url, options] = fetchMock.mock.calls[1]
    expect(url).toBe('/api/v1/auth/resend-verification')
    expect(options.headers['X-CSRF-TOKEN']).toBe('test-csrf-token')
    expect(JSON.parse(options.body)).toEqual({ email: 'sample@example.test' })
    expect(screen.getByTestId('location').textContent).toBe('/resend-verification-sent')
    expect(JSON.stringify(localStorage)).not.toContain('sample@example.test')
  })

  it('counts down to the next permitted request using the stored deadline', () => {
    vi.useFakeTimers()
    vi.setSystemTime(new Date('2026-12-19T00:00:00Z'))
    renderPage('/resend-verification-sent', { resendAvailableAt: Date.now() + 3000 })
    expect(screen.getByRole('timer').textContent).toContain('00:03')
    act(() => { vi.advanceTimersByTime(2000) })
    expect(screen.getByRole('timer').textContent).toContain('00:01')
    act(() => { vi.advanceTimersByTime(1000) })
    expect(screen.getByRole('timer').textContent).toBe('You can request another code now.')
    expect(screen.getByRole('link', { name: 'Resend verification code' })).toBeTruthy()
  })

  it('keeps the email and displays the remaining server cooldown when throttled', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce(csrfResponse()).mockResolvedValueOnce(
      new Response(null, { status: 429, headers: { 'Retry-After': '12' } }),
    )
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/resend-verification')
    await user.type(screen.getByLabelText('Email address'), 'sample@example.test')
    await user.click(screen.getByRole('button', { name: 'Send verification code' }))
    expect((await screen.findByRole('alert')).textContent).toContain('Too many requests')
    expect((screen.getByLabelText('Email address') as HTMLInputElement).value).toBe('sample@example.test')
    expect(screen.getByRole('timer').textContent).toContain('00:12')
    expect((screen.getByRole('button', { name: 'Send verification code' }) as HTMLButtonElement).disabled).toBe(true)
  })

  it('reports throttling without inventing a countdown when the server omits it', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce(csrfResponse()).mockResolvedValueOnce(new Response(null, { status: 429 }))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/resend-verification')
    await user.type(screen.getByLabelText('Email address'), 'sample@example.test')
    await user.click(screen.getByRole('button', { name: 'Send verification code' }))
    expect((await screen.findByRole('alert')).textContent).toContain('Too many requests')
    expect(screen.queryByRole('timer')).toBeNull()
    expect((screen.getByRole('button', { name: 'Send verification code' }) as HTMLButtonElement).disabled).toBe(false)
  })

  it('keeps the form in place while the resend request is pending', async () => {
    let finishRequest: (response: Response) => void = () => { throw new Error('Request was not started') }
    const pending = new Promise<Response>((resolve) => { finishRequest = resolve })
    const fetchMock = vi.fn().mockResolvedValueOnce(csrfResponse()).mockReturnValueOnce(pending)
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/resend-verification')
    await user.type(screen.getByLabelText('Email address'), 'sample@example.test')
    await user.click(screen.getByRole('button', { name: 'Send verification code' }))
    expect((await screen.findByRole('status')).textContent).toContain('Sending your request')
    expect((screen.getByRole('button', { name: 'Sending request…' }) as HTMLButtonElement).disabled).toBe(true)
    finishRequest(new Response(null, { status: 503 }))
    expect((await screen.findByRole('alert')).textContent).toContain('could not confirm')
    expect((screen.getByLabelText('Email address') as HTMLInputElement).value).toBe('sample@example.test')
  })

  it('reports an invalid cooldown rather than inventing one', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce(csrfResponse()).mockResolvedValueOnce(
      new Response(null, { status: 202, headers: { 'Retry-After': 'invalid' } }),
    )
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/resend-verification')
    await user.type(screen.getByLabelText('Email address'), 'sample@example.test')
    await user.click(screen.getByRole('button', { name: 'Send verification code' }))
    expect((await screen.findByRole('alert')).textContent).toContain('could not confirm')
    expect(screen.queryByRole('timer')).toBeNull()
  })

  it('does not show a confirmation on a direct visit', async () => {
    renderPage('/resend-verification-sent')
    expect(await screen.findByRole('heading', { name: 'Resend verification code' })).toBeTruthy()
  })
})

describe('customer sign-in', () => {
  it('prevents invalid input from reaching the API', async () => {
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/login')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))
    expect(await screen.findByText('Enter a valid email address.')).toBeTruthy()
    expect(screen.getByText('Enter your password.')).toBeTruthy()
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('keeps entered values after failed credentials and signs in with a fresh CSRF token', async () => {
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(csrfResponse())
      .mockResolvedValueOnce(new Response(null, { status: 401 }))
      .mockResolvedValueOnce(csrfResponse())
      .mockResolvedValueOnce(new Response(null, { status: 204 }))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/login')
    await user.type(screen.getByLabelText('Email address'), 'sample@example.test')
    await user.type(screen.getByLabelText('Password'), 'Sample1!')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))
    expect((await screen.findByRole('alert')).textContent).toContain('We could not sign you in.')
    expect((screen.getByLabelText('Email address') as HTMLInputElement).value).toBe('sample@example.test')
    expect((screen.getByLabelText('Password') as HTMLInputElement).value).toBe('Sample1!')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))
    expect(await screen.findByRole('heading', { name: 'Home' })).toBeTruthy()
    expect(screen.getByTestId('location').textContent).toBe('/')
    expect(fetchMock).toHaveBeenCalledTimes(4)
    const [url, options] = fetchMock.mock.calls[3]
    expect(url).toBe('/api/v1/auth/login')
    expect(options.credentials).toBe('same-origin')
    expect(options.headers['X-CSRF-TOKEN']).toBe('test-csrf-token')
    expect(JSON.parse(options.body)).toEqual({ email: 'sample@example.test', password: 'Sample1!' })
    expect(JSON.stringify(localStorage)).not.toContain('Sample1!')
  })

  it('reports throttling without navigating away', async () => {
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(csrfResponse())
      .mockResolvedValueOnce(new Response(null, { status: 429 }))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/login')
    await user.type(screen.getByLabelText('Email address'), 'sample@example.test')
    await user.type(screen.getByLabelText('Password'), 'Sample1!')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))
    expect((await screen.findByRole('alert')).textContent).toContain('Too many requests')
    expect(screen.getByTestId('location').textContent).toBe('/login')
  })

  it('disables submission while signing in and reports a failed request', async () => {
    let finishRequest: (response: Response) => void = () => { throw new Error('Request was not started') }
    const pending = new Promise<Response>((resolve) => { finishRequest = resolve })
    const fetchMock = vi.fn().mockResolvedValueOnce(csrfResponse()).mockReturnValueOnce(pending)
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/login')
    await user.type(screen.getByLabelText('Email address'), 'sample@example.test')
    await user.type(screen.getByLabelText('Password'), 'Sample1!')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))
    expect((await screen.findByRole('status')).textContent).toContain('Signing you in')
    expect((screen.getByRole('button', { name: 'Signing in…' }) as HTMLButtonElement).disabled).toBe(true)
    finishRequest(new Response(null, { status: 503 }))
    expect((await screen.findByRole('alert')).textContent).toContain('We could not sign you in.')
    expect((screen.getByLabelText('Password') as HTMLInputElement).value).toBe('Sample1!')
  })
})

describe('customer registration', () => {
  it('prevents invalid input from reaching the API', async () => {
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/register')
    await user.click(screen.getByRole('button', { name: 'Create account' }))
    expect(await screen.findByText('Enter your first name.')).toBeTruthy()
    expect(screen.getByText('Confirm your password.')).toBeTruthy()
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('blocks mismatched passwords until confirmation is corrected', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce(csrfResponse()).mockResolvedValueOnce(new Response(null, { status: 202 }))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/register')
    await fillRegistration(user)
    const confirmation = screen.getByLabelText('Confirm password')
    await user.clear(confirmation)
    await user.type(confirmation, 'Wrong1!')
    await user.click(screen.getByRole('button', { name: 'Create account' }))
    expect(await screen.findByText('Passwords do not match.')).toBeTruthy()
    expect(fetchMock).not.toHaveBeenCalled()
    await user.clear(confirmation)
    await user.type(confirmation, 'Sample1!')
    await user.click(screen.getByRole('button', { name: 'Create account' }))
    expect(await screen.findByRole('heading', { name: 'Check your email' })).toBeTruthy()
  })

  it('detects a mismatch when the original password changes', async () => {
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/register')
    await fillRegistration(user)
    const password = screen.getByLabelText('Password')
    await user.clear(password)
    await user.type(password, 'Different1!')
    await user.click(screen.getByRole('button', { name: 'Create account' }))
    expect(await screen.findByText('Passwords do not match.')).toBeTruthy()
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('preserves input on a rate limit and registers with a fresh CSRF token on retry', async () => {
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(csrfResponse())
      .mockResolvedValueOnce(new Response(null, { status: 429 }))
      .mockResolvedValueOnce(csrfResponse())
      .mockResolvedValueOnce(new Response(null, { status: 202 }))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/register')
    await fillRegistration(user)
    await user.click(screen.getByRole('button', { name: 'Create account' }))
    expect((await screen.findByRole('alert')).textContent).toContain('Too many requests')
    expect((screen.getByLabelText('Email address') as HTMLInputElement).value).toBe('sample@example.test')
    expect((screen.getByLabelText('Password') as HTMLInputElement).value).toBe('Sample1!')
    await user.click(screen.getByRole('button', { name: 'Create account' }))
    expect(await screen.findByRole('heading', { name: 'Check your email' })).toBeTruthy()
    expect(screen.getByText('If registration can be completed, verification instructions will be sent.')).toBeTruthy()
    expect(screen.getByText('Use the verification code from the email to verify your address.')).toBeTruthy()
    expect(fetchMock).toHaveBeenCalledTimes(4)
    const [url, options] = fetchMock.mock.calls[3]
    expect(url).toBe('/api/v1/auth/register')
    expect(options.credentials).toBe('same-origin')
    expect(options.headers['X-CSRF-TOKEN']).toBe('test-csrf-token')
    expect(JSON.parse(options.body)).toMatchObject({ firstName: 'Sample', email: 'sample@example.test' })
    expect(JSON.parse(options.body)).not.toHaveProperty('confirmPassword')
    expect(screen.getByTestId('location').textContent).toBe('/registration-pending')
    expect(JSON.stringify(localStorage)).not.toContain('Sample1!')
  })
})

describe('email verification', () => {
  it('requires a verification code without asking for a user ID', async () => {
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/verify-email')
    expect(screen.queryByLabelText('User ID')).toBeNull()
    await user.click(screen.getByRole('button', { name: 'Verify email' }))
    expect(await screen.findByText('Enter the verification code from your email.', { selector: '.field-error' })).toBeTruthy()
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('keeps entered values after an invalid code and only shows success after verification', async () => {
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(csrfResponse())
      .mockResolvedValueOnce(new Response(null, { status: 400 }))
      .mockResolvedValueOnce(csrfResponse())
      .mockResolvedValueOnce(new Response(null, { status: 204 }))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/verify-email')
    expect(screen.queryByLabelText('User ID')).toBeNull()
    await user.type(screen.getByLabelText('Verification code'), '000001234567')
    await user.click(screen.getByRole('button', { name: 'Verify email' }))
    expect((await screen.findByRole('alert')).textContent).toContain('invalid or has expired')
    expect((screen.getByLabelText('Verification code') as HTMLInputElement).value).toBe('000001234567')
    await user.click(screen.getByRole('button', { name: 'Verify email' }))
    expect(await screen.findByRole('heading', { name: 'Email verified' })).toBeTruthy()
    expect(screen.getByTestId('location').textContent).toBe('/email-verified')
    expect(JSON.parse(fetchMock.mock.calls[3][1].body)).toEqual({ token: '000001234567' })
    expect(JSON.stringify(localStorage)).not.toContain('000001234567')
  })

  it.each(['12345678901', '1234567890123', '12345678901a'])('rejects malformed code %s before contacting the API', async (code) => {
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/verify-email')
    await user.type(screen.getByLabelText('Verification code'), code)
    await user.click(screen.getByRole('button', { name: 'Verify email' }))
    expect(await screen.findByText('Enter the 12-digit verification code from your email.', { selector: '.field-error' })).toBeTruthy()
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('accepts a pasted legacy verification code', async () => {
    const fetchMock = vi.fn().mockResolvedValueOnce(csrfResponse()).mockResolvedValueOnce(new Response(null, { status: 204 }))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage('/verify-email')
    const legacyCode = '0123456789abcdef0123456789abcdef.c2FtcGxl'
    await user.type(screen.getByLabelText('Verification code'), legacyCode)
    await user.click(screen.getByRole('button', { name: 'Verify email' }))
    expect(await screen.findByRole('heading', { name: 'Email verified' })).toBeTruthy()
    expect(JSON.parse(fetchMock.mock.calls[1][1].body)).toEqual({ token: legacyCode })
  })

  it('does not show verification success on a direct visit', async () => {
    renderPage('/email-verified')
    expect(await screen.findByRole('heading', { name: 'Verify your email' })).toBeTruthy()
    expect(screen.queryByRole('heading', { name: 'Email verified' })).toBeNull()
  })
})
