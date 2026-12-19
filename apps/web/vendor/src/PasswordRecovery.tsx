import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { ApiError, post } from './identity-api'

export function PasswordRecovery({ reset }: { reset: boolean }) {
  const [fragment, setFragment] = useState(window.location.hash)
  const parameters = new URLSearchParams(fragment.slice(1))
  const userId = parameters.get('id')
  const token = parameters.get('token')
  const validLink = !!userId && /^[0-9a-f]{32}$/i.test(userId) &&
    !!token && /^[A-Za-z0-9_-]{1,2000}$/.test(token)
  const [state, setState] = useState<'form' | 'sent' | 'done' | 'expired'>(
    reset && !validLink ? 'expired' : 'form')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [confirm, setConfirm] = useState('')
  const [pending, setPending] = useState(false)
  const [error, setError] = useState('')

  useEffect(() => {
    document.title = `${reset ? 'Reset password' : 'Forgot password'} - ShopZA Vendor`
    if (window.location.hash)
      window.history.replaceState(window.history.state, '', window.location.pathname + window.location.search)
  }, [reset])

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError('')
    if (reset && password !== confirm) {
      setError('The passwords do not match.')
      return
    }
    setPending(true)
    try {
      if (reset && userId && token) {
        await post('reset-password', { userId, token, password })
        setFragment('')
        setPassword('')
        setConfirm('')
        setState('done')
      } else if (!reset) {
        await post('forgot-password', { email: email.trim() }, 202)
        setEmail('')
        setState('sent')
      }
    } catch (failure) {
      if (reset && failure instanceof ApiError && failure.status === 400) {
        setFragment('')
        setState('expired')
      } else {
        setError(failure instanceof ApiError && failure.status === 429 ? 'Too many requests. Please try again later.' :
          failure instanceof ApiError && failure.status === 503 ? 'Password recovery is unavailable. Please try again later.' :
            failure instanceof ApiError && failure.status === 422 ? 'Your password does not meet the requirements.' :
              'We could not complete your request. Please try again.')
      }
    } finally {
      setPending(false)
    }
  }

  return <div className="login"><div className="login-card">
    <div className="login-logo">Shop<b>ZA</b><span className="envtag">VENDOR</span></div>
    {state === 'sent' ? <>
      <h1>Check your email</h1>
      <p className="login-intro">If the account is eligible, we will send a link to choose a new password.</p>
      <p className="login-recovery"><a href="/forgot-password">Send again</a></p>
    </> : state === 'done' ? <>
      <h1>Password changed</h1>
      <p className="login-intro">You can sign in with your new password. Other sessions have been signed out.</p>
    </> : state === 'expired' ? <>
      <h1>This link no longer works</h1>
      <p className="login-intro">Reset links expire and can be used once. Ask for a new one.</p>
      <p className="login-recovery"><a href="/forgot-password">Send a new link</a></p>
    </> : <>
      <h1>{reset ? 'Choose a new password' : 'Forgot your password?'}</h1>
      {!reset && <p className="login-intro">Enter your email address and we will send you a reset link.</p>}
      <form onSubmit={submit}>
        {reset ? <>
          <label className="login-field" htmlFor="new-password"><span>New password</span>
            <input id="new-password" type="password" autoComplete="new-password" minLength={8} maxLength={128}
              required value={password} onChange={event => setPassword(event.target.value)} />
          </label>
          <label className="login-field" htmlFor="confirm-password"><span>Repeat the new password</span>
            <input id="confirm-password" type="password" autoComplete="new-password" minLength={8} maxLength={128}
              required value={confirm} onChange={event => setConfirm(event.target.value)} />
          </label>
        </> : <label className="login-field" htmlFor="reset-email"><span>Email</span>
          <input id="reset-email" type="email" autoComplete="email" maxLength={256} required
            value={email} onChange={event => setEmail(event.target.value)} />
        </label>}
        {error && <p className="login-error" role="alert">{error}</p>}
        <button className="login-button" disabled={pending}>
          {pending ? 'Please wait...' : reset ? 'Change password' : 'Send reset link'}
        </button>
      </form>
    </>}
    <p className="login-recovery"><a href="/">Back to sign in</a></p>
  </div></div>
}
