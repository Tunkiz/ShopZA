import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { ApiError, postRegistration } from './identity-api'

type Options = {
  termsUrl: string; termsVersion: string; privacyUrl: string; privacyVersion: string;
  consentText: string; consentVersion: string
}

function parseOptions(value: unknown): Options {
  if (typeof value !== 'object' || value === null ||
      !('termsUrl' in value) || typeof value.termsUrl !== 'string' ||
      !('termsVersion' in value) || typeof value.termsVersion !== 'string' ||
      !('privacyUrl' in value) || typeof value.privacyUrl !== 'string' ||
      !('privacyVersion' in value) || typeof value.privacyVersion !== 'string' ||
      !('consentText' in value) || typeof value.consentText !== 'string' ||
      !('consentVersion' in value) || typeof value.consentVersion !== 'string' ||
      new URL(value.termsUrl).protocol !== 'https:' || new URL(value.privacyUrl).protocol !== 'https:')
    throw new Error('Invalid registration options')
  return {
    termsUrl: value.termsUrl, termsVersion: value.termsVersion, privacyUrl: value.privacyUrl,
    privacyVersion: value.privacyVersion, consentText: value.consentText, consentVersion: value.consentVersion,
  }
}

export function VendorRegistration({ verify, resendOnly }: { verify: boolean; resendOnly: boolean }) {
  const [fragment, setFragment] = useState(window.location.hash)
  const parameters = new URLSearchParams(fragment.slice(1))
  const userId = parameters.get('id')
  const token = parameters.get('token')
  const validLink = !!userId && /^[0-9a-f]{32}$/i.test(userId) && !!token && /^[A-Za-z0-9_-]{1,2000}$/.test(token)
  const [state, setState] = useState<'loading' | 'form' | 'confirm' | 'resend' | 'sent' | 'verified' | 'expired' | 'error'>(
    verify ? validLink ? 'confirm' : 'expired' : resendOnly ? 'resend' : 'loading')
  const [options, setOptions] = useState<Options | null>(null)
  const [firstName, setFirstName] = useState('')
  const [lastName, setLastName] = useState('')
  const [email, setEmail] = useState('')
  const [phoneNumber, setPhoneNumber] = useState('')
  const [password, setPassword] = useState('')
  const [accepted, setAccepted] = useState(false)
  const [pending, setPending] = useState(false)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    document.title = 'Create a seller account - ShopZA Vendor'
    if (window.location.hash)
      window.history.replaceState(window.history.state, '', window.location.pathname + window.location.search)
  }, [])

  useEffect(() => {
    if (verify || resendOnly) return
    const controller = new AbortController()
    fetch('/api/v1/vendors/registration/options', { credentials: 'same-origin', cache: 'no-store', signal: controller.signal })
      .then(async response => {
        if (!response.ok) throw new ApiError(response.status)
        const value: unknown = await response.json()
        setOptions(parseOptions(value))
        setState('form')
      })
      .catch(() => { if (!controller.signal.aborted) setState('error') })
    return () => controller.abort()
  }, [verify, resendOnly, attempt])

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!options) return
    setPending(true)
    setError('')
    try {
      await postRegistration('', { firstName: firstName.trim(), lastName: lastName.trim(), email: email.trim(),
        phoneNumber: phoneNumber.trim(), password, accepted, termsUrl: options.termsUrl, termsVersion: options.termsVersion,
        privacyUrl: options.privacyUrl, privacyVersion: options.privacyVersion,
        consentText: options.consentText, consentVersion: options.consentVersion }, 202)
      setPassword('')
      setState('sent')
    } catch (failure) {
      setError(failure instanceof ApiError && failure.status === 409
        ? 'The registration terms changed. Reload this page and review them again.'
        : failure instanceof ApiError && failure.status === 429 ? 'Too many requests. Please try again later.'
          : failure instanceof ApiError && failure.status === 400 ? 'Check your details and password, then try again.'
            : 'We could not submit your registration. Please try again.')
    } finally { setPending(false) }
  }

  async function resend() {
    setPending(true)
    setError('')
    try {
      await postRegistration('resend', { email: email.trim() }, 202)
      setState('sent')
    } catch (failure) {
      setError(failure instanceof ApiError && failure.status === 429 ? 'Too many requests. Please try again later.'
        : 'We could not submit your request. Please try again.')
    } finally { setPending(false) }
  }

  async function confirm() {
    if (!userId || !token) return
    setPending(true)
    setError('')
    try {
      await postRegistration('verify', { userId, token }, 204)
      setFragment('')
      setState('verified')
    } catch (failure) {
      if (failure instanceof ApiError && failure.status === 400) {
        setFragment('')
        setState('expired')
      } else {
        setError(failure instanceof ApiError && failure.status === 429 ? 'Too many requests. Please try again later.'
          : 'We could not confirm your email. Please try again.')
      }
    } finally { setPending(false) }
  }

  return <div className="login"><div className="login-card">
    <div className="login-logo">Shop<b>ZA</b><span className="envtag">VENDOR</span></div>
    {state === 'loading' ? <p role="status">Loading registration...</p> :
      state === 'error' ? <><p className="login-error" role="alert">Registration is unavailable. Please try again later.</p>
        <button className="login-button" onClick={() => { setState('loading'); setAttempt(value => value + 1) }}>Retry</button></> :
        state === 'sent' ? <><h1>Check your email</h1>
          <p className="login-intro">If this email address can be used, we will send a link to confirm it. The link works for a limited time and only once.</p>
          <button type="button" className="login-button" disabled={pending} onClick={() => { void resend() }}>Send the link again</button>
          <p className="login-recovery">Already have an account? Sign in to your customer account to request vendor access.</p></> :
          state === 'verified' ? <><h1>Email confirmed</h1>
            <p className="login-intro">Your vendor account request has been recorded. You cannot sell until your business is reviewed.</p></> :
            state === 'expired' ? <><h1>This link no longer works</h1>
              <p className="login-intro">Confirmation links expire and can be used once. Request a new link.</p>
              <p className="login-recovery"><a href="/register/resend">Send a new link</a></p></> :
              state === 'confirm' ? <><h1>Confirm your email</h1>
                <p className="login-intro">Confirm your email to submit your vendor account request.</p>
                <button className="login-button" disabled={pending} onClick={() => { void confirm() }}>Confirm email</button></> :
                state === 'resend' ? <><h1>Send a new confirmation link</h1>
                  <p className="login-intro">Enter the email address used for your seller account request.</p>
                  <form onSubmit={event => { event.preventDefault(); void resend() }}>
                    <label className="login-field" htmlFor="resend-email"><span>Email address</span><input id="resend-email" type="email" autoComplete="email" maxLength={256} required value={email} onChange={event => setEmail(event.target.value)} /></label>
                    <button className="login-button" disabled={pending}>{pending ? 'Please wait...' : 'Send the link'}</button>
                  </form></> :
                <><h1>Sell on ShopZA</h1>
                  <p className="login-intro">Create your seller account first. Business details and documents are reviewed later.</p>
                  <form onSubmit={submit}>
                    <label className="login-field" htmlFor="first-name"><span>First name</span><input id="first-name" autoComplete="given-name" maxLength={100} required value={firstName} onChange={event => setFirstName(event.target.value)} /></label>
                    <label className="login-field" htmlFor="last-name"><span>Surname</span><input id="last-name" autoComplete="family-name" maxLength={100} required value={lastName} onChange={event => setLastName(event.target.value)} /></label>
                    <label className="login-field" htmlFor="registration-email"><span>Email address</span><input id="registration-email" type="email" autoComplete="email" maxLength={256} required value={email} onChange={event => setEmail(event.target.value)} /></label>
                    <label className="login-field" htmlFor="phone"><span>Cellphone</span><input id="phone" type="tel" autoComplete="tel" maxLength={40} required value={phoneNumber} onChange={event => setPhoneNumber(event.target.value)} /></label>
                    <label className="login-field" htmlFor="registration-password"><span>Password</span><input id="registration-password" type="password" autoComplete="new-password" minLength={8} maxLength={128} required value={password} onChange={event => setPassword(event.target.value)} /></label>
                    <p className="login-intro">Use at least 8 characters, including an uppercase letter, a lowercase letter, a number and a symbol.</p>
                    {options && <><label className="login-consent"><input type="checkbox" required checked={accepted} onChange={event => setAccepted(event.target.checked)} /> {options.consentText}</label>
                      <p className="login-recovery"><a href={options.termsUrl} target="_blank" rel="noopener noreferrer">Terms of use</a> · <a href={options.privacyUrl} target="_blank" rel="noopener noreferrer">Privacy notice</a></p></>}
                    <button className="login-button" disabled={pending}>{pending ? 'Please wait...' : 'Create account'}</button>
                  </form></>}
    {error && <p className="login-error" role="alert">{error}</p>}
    <p className="login-recovery"><a href="/">Back to sign in</a></p>
  </div></div>
}
