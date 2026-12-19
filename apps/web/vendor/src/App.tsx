import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'

class ApiError extends Error {
  readonly status: number

  constructor(status: number) {
    super(`Request failed with status ${status}`)
    this.status = status
  }
}

async function post(path: string, data?: { email: string; password: string }) {
  const csrfResponse = await fetch('/api/v1/vendors/auth/antiforgery', { credentials: 'same-origin', cache: 'no-store' })
  if (!csrfResponse.ok) throw new ApiError(csrfResponse.status)
  const csrf: unknown = await csrfResponse.json()
  if (typeof csrf !== 'object' || csrf === null || !('token' in csrf) || typeof csrf.token !== 'string' || !csrf.token)
    throw new Error('Invalid antiforgery response')
  const response = await fetch(`/api/v1/vendors/auth/${path}`, {
    method: 'POST',
    credentials: 'same-origin',
    headers: { ...(data ? { 'Content-Type': 'application/json' } : {}), 'X-CSRF-TOKEN': csrf.token },
    body: data ? JSON.stringify(data) : undefined,
  })
  if (response.status !== 204) throw new ApiError(response.status)
}

function App() {
  const [session, setSession] = useState<'loading' | 'signed-out' | 'signed-in' | 'error'>('loading')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [pending, setPending] = useState(false)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    document.title = session === 'signed-in' ? 'Dashboard - ShopZA Vendor' : 'Sign in - ShopZA Vendor'
  }, [session])

  useEffect(() => {
    const controller = new AbortController()
    fetch('/api/v1/vendors/auth/session', { credentials: 'same-origin', cache: 'no-store', signal: controller.signal })
      .then(response => {
        if (response.status === 204) setSession('signed-in')
        else if (response.status === 401) setSession('signed-out')
        else setSession('error')
      })
      .catch(() => { if (!controller.signal.aborted) setSession('error') })
    return () => controller.abort()
  }, [attempt])

  async function signIn(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setPending(true)
    setError('')
    try {
      await post('login', { email: email.trim(), password })
      setPassword('')
      setSession('signed-in')
    } catch (failure) {
      setError(failure instanceof ApiError && failure.status === 401 ? 'Invalid email or password.' :
        failure instanceof ApiError && failure.status === 429 ? 'Too many requests. Please try again later.' :
          failure instanceof ApiError && failure.status === 503 ? 'Vendor sign-in is unavailable. Please try again later.' :
            'We could not sign you in. Please try again.')
    } finally {
      setPending(false)
    }
  }

  async function signOut() {
    setPending(true)
    setError('')
    try {
      await post('logout')
      setSession('signed-out')
    } catch {
      setError('We could not sign you out. Please try again.')
    } finally {
      setPending(false)
    }
  }

  if (session === 'loading') return <div className="login"><p className="login-status" role="status">Checking your session...</p></div>
  if (session === 'error') return <div className="login"><div className="login-card">
    <p className="login-error" role="alert">We could not check your session. Please try again.</p>
    <button className="login-button" onClick={() => { setSession('loading'); setAttempt(value => value + 1) }}>Retry</button>
  </div></div>
  if (session === 'signed-out') return <div className="login"><div className="login-card">
    <div className="login-logo">Shop<b>ZA</b><span className="envtag">VENDOR</span></div>
    <h1>Vendor sign-in</h1>
    <p className="login-intro">Manage your shops, products and orders.</p>
    <form onSubmit={signIn}>
      <label className="login-field" htmlFor="email"><span>Email</span>
        <input id="email" type="email" autoComplete="username" placeholder="you@yourshop.example" maxLength={256}
          required value={email} onChange={event => setEmail(event.target.value)} />
      </label>
      <label className="login-field" htmlFor="password"><span>Password</span>
        <input id="password" type="password" autoComplete="current-password" placeholder="Password" maxLength={128}
          required value={password} onChange={event => setPassword(event.target.value)} />
      </label>
      {error && <p className="login-error" role="alert">{error}</p>}
      <button className="login-button" disabled={pending}>{pending ? 'Signing in...' : 'Continue'}</button>
    </form>
    <p className="login-recovery">Password recovery and seller registration are not available yet.</p>
  </div></div>

  return (
    <div className="portal-shell">
      <aside>
        <a className="logo" href="/">Shop<b>ZA</b></a>
        <nav aria-label="Vendor navigation">
          <a className="active" href="/">Dashboard</a>
          <span aria-disabled="true" title="Coming soon">Stores</span>
          <span aria-disabled="true" title="Coming soon">Products</span>
          <span aria-disabled="true" title="Coming soon">Orders</span>
        </nav>
      </aside>
      <main>
        <header><div><p>Vendor portal</p><h1>Dashboard</h1></div>
          <button type="button" disabled={pending} onClick={() => { void signOut() }}>{pending ? 'Signing out...' : 'Sign out'}</button>
        </header>
        {error && <p className="login-error" role="alert">{error}</p>}
        <section className="content">
          <article><span>Orders</span><strong>--</strong></article>
          <article><span>Products</span><strong>--</strong></article>
          <article><span>Stores</span><strong>--</strong></article>
        </section>
      </main>
    </div>
  )
}

export default App
