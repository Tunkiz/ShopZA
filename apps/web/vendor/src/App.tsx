import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { ApiError, post } from './identity-api'
import { PasswordRecovery } from './PasswordRecovery'
import { VendorRegistration } from './VendorRegistration'
import { VendorMfaSetup } from './VendorMfaSetup'
import { VendorOnboarding } from './VendorOnboarding'
import { VendorCatalogue } from './VendorCatalogue'
import { VendorOrders } from './VendorOrders'

function App() {
  if (window.location.pathname === '/forgot-password' || window.location.pathname === '/reset-password')
    return <PasswordRecovery reset={window.location.pathname === '/reset-password'} />
  if (['/register', '/register/verify', '/register/resend'].includes(window.location.pathname))
    return <VendorRegistration verify={window.location.pathname === '/register/verify'} resendOnly={window.location.pathname === '/register/resend'} />
  return <VendorApp />
}

function VendorApp() {
  const [session, setSession] = useState<'loading' | 'signed-out' | 'signed-in' | 'error'>('loading')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [pending, setPending] = useState(false)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)
  const [challenge, setChallenge] = useState(false)
  const [code, setCode] = useState('')
  const [setup, setSetup] = useState(false)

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
      const response = await post('login', { email: email.trim(), password }, [202, 204])
      setPassword('')
      if (response.status === 202) setChallenge(true)
      else setSession('signed-in')
    } catch (failure) {
      setError(failure instanceof ApiError && failure.status === 401 ? 'Invalid email or password.' :
        failure instanceof ApiError && failure.status === 429 ? 'Too many requests. Please try again later.' :
          failure instanceof ApiError && failure.status === 503 ? 'Vendor sign-in is unavailable. Please try again later.' :
            'We could not sign you in. Please try again.')
    } finally {
      setPending(false)
    }
  }

  async function verify(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setPending(true)
    setError('')
    try {
      await post('mfa/verify', { code: code.trim() })
      setCode('')
      setChallenge(false)
      setSession('signed-in')
    } catch (failure) {
      setError(failure instanceof ApiError && failure.status === 429
        ? 'Too many requests. Please try again later.' : 'Invalid or expired verification. Please try again.')
    } finally { setPending(false) }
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
  if (session === 'signed-out' && challenge) return <div className="login"><div className="login-card">
    <h1>Two-step verification</h1>
    <p>Enter your authenticator code or an unused recovery code.</p>
    <form onSubmit={verify}>
      <label className="login-field" htmlFor="mfa-code"><span>Verification code</span>
        <input id="mfa-code" autoComplete="one-time-code" maxLength={26} required value={code}
          onChange={event => setCode(event.target.value)} />
      </label>
      {error && <p className="login-error" role="alert">{error}</p>}
      <button className="login-button" disabled={pending}>{pending ? 'Verifying...' : 'Verify'}</button>
    </form>
    <button type="button" disabled={pending} onClick={() => { setChallenge(false); setCode(''); setError('') }}>Back to sign-in</button>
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
    <p className="login-recovery"><a href="/forgot-password">Forgot password?</a></p>
    <p className="login-recovery">New to ShopZA? <a href="/register">Create a seller account</a></p>
  </div></div>

  if (setup) return <VendorMfaSetup onCancel={() => setSetup(false)} onComplete={() => {
    setSetup(false); setSession('signed-out'); setError('')
  }} />

  return <div className="portal-shell">
    <aside>
      <a className="logo" href="/">Shop<b>ZA</b></a>
      <nav aria-label="Vendor navigation">
        <a className={window.location.pathname === '/' ? 'active' : ''} href="/">Application and stores</a>
        <a className={window.location.pathname === '/products' ? 'active' : ''} href="/products">Products and inventory</a>
        <a className={window.location.pathname.startsWith('/orders') ? 'active' : ''} href="/orders">Orders</a>
      </nav>
    </aside>
    <main>
      {window.location.pathname === '/orders' || /^\/orders\/[^/]+$/.test(window.location.pathname)
        ? <VendorOrders orderId={window.location.pathname === '/orders' ? undefined :
          decodeURIComponent(window.location.pathname.slice('/orders/'.length))}
          onSignOut={() => { void signOut() }} onMfaSetup={() => setSetup(true)}
          pending={pending} signOutError={error} />
        : window.location.pathname === '/products'
        ? <VendorCatalogue onSignOut={() => { void signOut() }} onMfaSetup={() => setSetup(true)}
          pending={pending} signOutError={error} />
        : <VendorOnboarding onSignOut={() => { void signOut() }} onMfaSetup={() => setSetup(true)}
          pending={pending} signOutError={error} />}
      {setup && <VendorMfaSetup onCancel={() => setSetup(false)} onComplete={() => {
        setSetup(false); setSession('signed-out'); setError('')
      }} />}
    </main>
  </div>
}

export default App
