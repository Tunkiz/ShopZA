import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useForm } from 'react-hook-form'
import { useNavigate } from 'react-router-dom'
import { z } from 'zod'
import { AdminApiError, beginAdminInvitationEnrollment, confirmAdminInvitationEnrollment } from './identity-api'

const enrollmentSchema = z.object({
  firstName: z.string().trim().min(1, 'Enter your first name.').max(100),
  lastName: z.string().trim().min(1, 'Enter your surname.').max(100),
  password: z.string().min(12, 'Use at least 12 characters.').max(128),
  confirmPassword: z.string(),
}).refine(value => value.password === value.confirmPassword, {
  path: ['confirmPassword'], message: 'The passwords do not match.',
})
type Enrollment = z.infer<typeof enrollmentSchema>

const confirmationSchema = z.object({ code: z.string().regex(/^[0-9]{6}$/, 'Enter all 6 digits.') })
type Confirmation = z.infer<typeof confirmationSchema>

function consumeToken(): string {
  const token = new URLSearchParams(window.location.hash.slice(1)).get('token') ?? ''
  window.history.replaceState(null, '', `${window.location.pathname}${window.location.search}`)
  return token
}

export function AdminEnrollment() {
  const navigate = useNavigate()
  const [token] = useState(consumeToken)
  const [account, setAccount] = useState<{ email: string; role: string; authenticatorKey: string } | null>(null)
  const [recoveryCodes, setRecoveryCodes] = useState<string[]>([])
  const [saved, setSaved] = useState(false)
  const [copyError, setCopyError] = useState('')
  const enrollment = useForm<Enrollment>({ resolver: zodResolver(enrollmentSchema) })
  const confirmation = useForm<Confirmation>({ resolver: zodResolver(confirmationSchema) })
  const begin = useMutation({
    mutationFn: (values: Enrollment) => beginAdminInvitationEnrollment({
      token, firstName: values.firstName, lastName: values.lastName, password: values.password,
    }),
    retry: false, gcTime: 0,
    onSuccess: result => {
      enrollment.reset()
      setAccount(result)
    },
  })
  const confirm = useMutation({
    mutationFn: (values: Confirmation) => confirmAdminInvitationEnrollment({ token, code: values.code }),
    retry: false, gcTime: 0,
    onSuccess: result => {
      confirmation.reset()
      setRecoveryCodes(result.recoveryCodes)
    },
  })

  useEffect(() => { document.title = 'Set up administrator access · ShopZA Admin' }, [])

  async function copyCodes() {
    try {
      await navigator.clipboard.writeText(recoveryCodes.join('\n'))
      setCopyError('')
    } catch {
      setCopyError('Copy was unavailable. Select and copy the codes manually.')
    }
  }

  function downloadCodes() {
    const url = URL.createObjectURL(new Blob([recoveryCodes.join('\n')], { type: 'text/plain' }))
    const link = document.createElement('a')
    link.href = url
    link.download = 'shopza-admin-recovery-codes.txt'
    link.click()
    URL.revokeObjectURL(url)
  }

  function errorMessage(error: Error) {
    if (error instanceof AdminApiError && error.status === 429) return 'Too many requests. Please try again later.'
    if (error instanceof AdminApiError && error.status === 503) return 'Administrator invitations are unavailable.'
    return error instanceof AdminApiError && error.status === 400
      ? 'The invitation is invalid or expired, or the password is incorrect or does not meet the administrator password policy.'
      : 'We could not complete setup. Please try again.'
  }

  return <div className="login"><div className="login-card" style={{ width: 'min(540px, 100%)' }}>
    <div className="login-logo">Shop<b>ZA</b><span className="envtag">ADMIN</span></div>
    {!token ? <>
      <h1>Invitation link unavailable</h1>
      <p className="login-intro">This invitation link is missing or invalid. Ask a SuperAdministrator to send a new one.</p>
    </> : recoveryCodes.length > 0 ? <>
      <h1>Save your recovery codes</h1>
      <p className="login-intro">Each code works once if you lose access to your authenticator. Save them securely; they are shown only during setup.</p>
      <ul aria-label="Administrator recovery codes">{recoveryCodes.map(code => <li key={code}><code>{code}</code></li>)}</ul>
      <div style={{ display: 'flex', gap: 8, marginBottom: 14 }}>
        <button type="button" className="admin-button ghost small" onClick={() => { void copyCodes() }}>Copy codes</button>
        <button type="button" className="admin-button ghost small" onClick={downloadCodes}>Download text file</button>
      </div>
      {copyError && <p className="login-error" role="alert">{copyError}</p>}
      <label className="login-field">
        <input type="checkbox" checked={saved} onChange={event => setSaved(event.target.checked)} />
        <span>I saved these codes somewhere safe.</span>
      </label>
      <button className="login-button" disabled={!saved} onClick={() => { navigate('/admin/sign-in', { replace: true }) }}>
        Finish setup
      </button>
    </> : account ? <>
      <h1>Set up your authenticator</h1>
      <p className="login-intro">You are enrolling as {account.role}. Add this key to your authenticator app, then enter its six-digit code.</p>
      <label className="login-field"><span>Account</span><input value={account.email} readOnly /></label>
      <label className="login-field"><span>Authenticator setup key</span><input value={account.authenticatorKey} readOnly /></label>
      <form onSubmit={confirmation.handleSubmit(values => confirm.mutate(values))} noValidate>
        <label className="login-field" htmlFor="enrollment-code"><span>6-digit authenticator code</span>
          <input id="enrollment-code" autoComplete="one-time-code" inputMode="numeric" maxLength={6}
            aria-invalid={!!confirmation.formState.errors.code}
            aria-describedby={confirmation.formState.errors.code ? 'enrollment-code-error' : undefined}
            {...confirmation.register('code')} />
          {confirmation.formState.errors.code && <em id="enrollment-code-error">{confirmation.formState.errors.code.message}</em>}
        </label>
        {confirm.isError && <p className="login-error" role="alert">{errorMessage(confirm.error)}</p>}
        <button className="login-button" disabled={confirm.isPending}>{confirm.isPending ? 'Verifying…' : 'Verify and continue'}</button>
      </form>
    </> : <>
      <h1>Welcome to ShopZA administration</h1>
      <p className="login-intro">For an invitation, choose a password. For account recovery, enter your current password. You will set up two-step sign-in before administrator access is granted.</p>
      <form onSubmit={enrollment.handleSubmit(values => begin.mutate(values))} noValidate>
        <label className="login-field" htmlFor="first-name"><span>First name</span>
          <input id="first-name" autoComplete="given-name" maxLength={100} {...enrollment.register('firstName')} />
          {enrollment.formState.errors.firstName && <em>{enrollment.formState.errors.firstName.message}</em>}
        </label>
        <label className="login-field" htmlFor="last-name"><span>Surname</span>
          <input id="last-name" autoComplete="family-name" maxLength={100} {...enrollment.register('lastName')} />
          {enrollment.formState.errors.lastName && <em>{enrollment.formState.errors.lastName.message}</em>}
        </label>
        <label className="login-field" htmlFor="account-password"><span>Password</span>
          <input id="account-password" type="password" autoComplete="current-password" maxLength={128} {...enrollment.register('password')} />
          {enrollment.formState.errors.password && <em>{enrollment.formState.errors.password.message}</em>}
        </label>
        <label className="login-field" htmlFor="confirm-password"><span>Repeat password</span>
          <input id="confirm-password" type="password" autoComplete="new-password" maxLength={128} {...enrollment.register('confirmPassword')} />
          {enrollment.formState.errors.confirmPassword && <em>{enrollment.formState.errors.confirmPassword.message}</em>}
        </label>
        {begin.isError && <p className="login-error" role="alert">{errorMessage(begin.error)}</p>}
        <button className="login-button" disabled={begin.isPending}>{begin.isPending ? 'Starting setup…' : 'Continue'}</button>
      </form>
    </>}
  </div></div>
}
