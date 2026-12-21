import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { post } from './identity-api'

export function VendorMfaSetup({ onCancel, onComplete }: { onCancel: () => void; onComplete: () => void }) {
  const [status, setStatus] = useState<'loading' | 'unavailable' | 'ready' | 'error'>('loading')
  const [enrolled, setEnrolled] = useState(false)
  const [password, setPassword] = useState('')
  const [secret, setSecret] = useState('')
  const [code, setCode] = useState('')
  const [recoveryCodes, setRecoveryCodes] = useState<string[]>([])
  const [pending, setPending] = useState(false)
  const [error, setError] = useState('')

  useEffect(() => {
    const controller = new AbortController()
    fetch('/api/v1/vendors/auth/mfa', { credentials: 'same-origin', cache: 'no-store', signal: controller.signal })
      .then(async response => {
        if (!response.ok) throw new Error('Unable to load settings')
        const data: unknown = await response.json()
        if (typeof data !== 'object' || data === null || !('enabled' in data) || typeof data.enabled !== 'boolean' ||
          !('enrolled' in data) || typeof data.enrolled !== 'boolean') throw new Error('Invalid settings')
        setEnrolled(data.enrolled)
        setStatus(data.enabled ? 'ready' : 'unavailable')
      }).catch(() => { if (!controller.signal.aborted) setStatus('error') })
    return () => controller.abort()
  }, [])

  async function begin(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setPending(true); setError('')
    try {
      const response = await post('mfa/enrollment', { password }, 200)
      const data: unknown = await response.json()
      if (typeof data !== 'object' || data === null || !('secret' in data) || typeof data.secret !== 'string')
        throw new Error('Invalid enrollment response')
      setPassword(''); setSecret(data.secret)
    } catch { setError('Unable to start setup. Check your password and try again later.') }
    finally { setPending(false) }
  }

  async function confirm(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setPending(true); setError('')
    try {
      const response = await post('mfa/enrollment/confirm', { code: code.trim() }, 200)
      const data: unknown = await response.json()
      if (typeof data !== 'object' || data === null || !('recoveryCodes' in data) ||
        !Array.isArray(data.recoveryCodes) || !data.recoveryCodes.every(item => typeof item === 'string'))
        throw new Error('Invalid recovery codes response')
      setSecret(''); setCode(''); setRecoveryCodes(data.recoveryCodes)
    } catch { setError('Unable to confirm setup. Check the code and try again.') }
    finally { setPending(false) }
  }

  return <div className="login"><div className="login-card">
    <h1>Two-step verification</h1>
    {status === 'loading' && <p role="status">Loading settings...</p>}
    {status === 'unavailable' && <p>Two-step verification is currently unavailable.</p>}
    {status === 'error' && <p role="alert">Unable to load security settings.</p>}
    {status === 'ready' && recoveryCodes.length > 0 ? <>
      <p>Save these single-use recovery codes somewhere safe. They will not be shown again.</p>
      <ul>{recoveryCodes.map(value => <li key={value}><code>{value}</code></li>)}</ul>
      <button className="login-button" type="button" onClick={onComplete}>I saved my codes; sign in</button>
    </> : status === 'ready' && !secret ? <>
      <p>{enrolled ? 'Replace your authenticator and recovery codes.' : 'Set up an authenticator app.'}</p>
      <form onSubmit={begin}>
        <label className="login-field" htmlFor="mfa-password"><span>Current password</span>
          <input id="mfa-password" type="password" autoComplete="current-password" maxLength={128}
            required value={password} onChange={event => setPassword(event.target.value)} />
        </label>
        <button className="login-button" disabled={pending}>Start setup</button>
      </form>
    </> : status === 'ready' && secret ? <>
      <p>Enter this setup key in your authenticator app: <code>{secret}</code></p>
      <form onSubmit={confirm}>
        <label className="login-field" htmlFor="setup-code"><span>Authenticator code</span>
          <input id="setup-code" autoComplete="one-time-code" maxLength={6} required value={code}
            onChange={event => setCode(event.target.value)} />
        </label>
        <button className="login-button" disabled={pending}>Confirm setup</button>
      </form>
    </> : null}
    {error && <p className="login-error" role="alert">{error}</p>}
    {recoveryCodes.length === 0 && <button type="button" disabled={pending} onClick={onCancel}>Back to dashboard</button>}
  </div></div>
}
