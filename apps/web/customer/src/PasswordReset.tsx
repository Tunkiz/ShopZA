import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom'
import { Field, Page } from './AuthForm'
import { ApiError, customerSessionQueryKey, requestPasswordReset, resendVerificationSchema, resetCustomerPassword, resetPasswordSchema } from './identity-api'
import type { ResendVerification, ResetPassword } from './identity-api'

export function ForgotPasswordPage() {
  const navigate = useNavigate()
  const { register, handleSubmit, formState: { errors } } = useForm<ResendVerification>({
    resolver: zodResolver(resendVerificationSchema),
  })
  const mutation = useMutation({ mutationFn: requestPasswordReset, retry: false, gcTime: 0 })

  function submit(values: ResendVerification) {
    mutation.mutate(values, {
      onSuccess: () => navigate('/forgot-password/sent', { replace: true, state: { requested: true } }),
    })
  }

  return <Page title="Forgot password">
    <div className="panel">
      <h1 tabIndex={-1} autoFocus>Forgot your password?</h1>
      <p className="muted form-intro">Enter your email address and we will send you a link to choose a new password.</p>
      <form onSubmit={handleSubmit(submit)} noValidate>
        <Field label="Email address" id="reset-email" type="email" autoComplete="email" maxLength={256} required registration={register('email')} error={errors.email?.message} />
        {mutation.isError && <p className="form-error" role="alert">
          {mutation.error instanceof ApiError && mutation.error.status === 429
            ? 'Too many requests. Please try again later.'
            : 'We could not submit your request. Please try again.'}
        </p>}
        <button className="button block" type="submit" disabled={mutation.isPending}>
          {mutation.isPending ? 'Sending request…' : 'Send reset link'}
        </button>
        {mutation.isPending && <p className="muted form-status" role="status">Sending your request…</p>}
      </form>
      <p className="muted resend-link"><Link to="/login">Back to sign in</Link></p>
    </div>
  </Page>
}

export function PasswordResetSentPage() {
  const state: unknown = useLocation().state
  if (!state || typeof state !== 'object' || !('requested' in state) || state.requested !== true)
    return <Navigate to="/forgot-password" replace />
  return <Page title="Forgot password" pageTitle="Check your email">
    <div className="panel"><div className="confirmation">
      <h1 tabIndex={-1} autoFocus>Check your email</h1>
      <p className="muted confirmation-copy">If there is a ShopZA account for that address, we will send a link to choose a new password. The link works for a limited time and only once.</p>
      <p className="muted confirmation-copy">Nothing in your inbox? Check your spam folder.</p>
      <Link className="button ghost confirmation-action" to="/forgot-password">Send again</Link>
    </div></div>
  </Page>
}

export function PasswordResetPage() {
  const location = useLocation()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [initialHash] = useState(location.hash)
  const parameters = new URLSearchParams(initialHash.slice(1))
  const userId = parameters.get('id')
  const token = parameters.get('token')
  const { register, handleSubmit, reset, formState: { errors } } = useForm<ResetPassword>({
    resolver: zodResolver(resetPasswordSchema),
  })
  const mutation = useMutation({
    mutationFn: (values: ResetPassword) => {
      if (!userId || !token) throw new Error('Password reset link is missing.')
      return resetCustomerPassword(userId, token, values.password)
    },
    retry: false,
    gcTime: 0,
  })

  useEffect(() => {
    if (location.hash) navigate({ pathname: location.pathname, search: location.search, hash: '' }, { replace: true })
  }, [location.hash, location.pathname, location.search, navigate])

  if (!userId || !/^[0-9a-f]{32}$/i.test(userId) || !token || !/^[A-Za-z0-9_-]{1,2000}$/.test(token))
    return <Navigate to="/reset-password/expired" replace />

  function submit(values: ResetPassword) {
    mutation.mutate(values, {
      onSuccess: async () => {
        reset()
        mutation.reset()
        await queryClient.invalidateQueries({ queryKey: customerSessionQueryKey })
        navigate('/reset-password/done', { replace: true, state: { changed: true } })
      },
      onError: (error) => {
        if (error instanceof ApiError && error.status === 400)
          navigate('/reset-password/expired', { replace: true })
      },
    })
  }

  return <Page title="Reset password" pageTitle="Choose a new password">
    <div className="panel">
      <h1 tabIndex={-1} autoFocus>Choose a new password</h1>
      <form onSubmit={handleSubmit(submit)} noValidate>
        <Field label="New password" id="new-password" type="password" autoComplete="new-password" maxLength={128} required aria-describedby="reset-password-hint" registration={register('password', { deps: 'confirmPassword' })} error={errors.password?.message} />
        <p id="reset-password-hint" className="muted form-hint">At least 8 characters, including an uppercase letter, a lowercase letter, a number and a symbol.</p>
        <Field label="Repeat the new password" id="repeat-password" type="password" autoComplete="new-password" maxLength={128} required registration={register('confirmPassword')} error={errors.confirmPassword?.message} />
        {mutation.isError && <p className="form-error" role="alert">
          {mutation.error instanceof ApiError && mutation.error.status === 429
            ? 'Too many requests. Please try again later.'
            : mutation.error instanceof ApiError && mutation.error.status === 422
              ? 'Your password does not meet the requirements.'
            : 'We could not change your password. Please try again.'}
        </p>}
        <button className="button block" type="submit" disabled={mutation.isPending}>
          {mutation.isPending ? 'Changing password…' : 'Change password'}
        </button>
        {mutation.isPending && <p className="muted form-status" role="status">Changing your password…</p>}
      </form>
    </div>
  </Page>
}

export function PasswordResetDonePage() {
  const state: unknown = useLocation().state
  if (!state || typeof state !== 'object' || !('changed' in state) || state.changed !== true)
    return <Navigate to="/forgot-password" replace />
  return <Page title="Reset password" pageTitle="Password changed">
    <div className="panel"><div className="confirmation">
      <h1 tabIndex={-1} autoFocus>Password changed</h1>
      <p className="muted confirmation-copy">You can now sign in with your new password. For your safety we signed you out on all other devices.</p>
      <Link className="button block confirmation-action" to="/login">Sign in</Link>
    </div></div>
  </Page>
}

export function PasswordResetExpiredPage() {
  return <Page title="Reset password" pageTitle="Link expired">
    <div className="panel"><div className="confirmation">
      <h1 tabIndex={-1} autoFocus>This link no longer works</h1>
      <p className="muted confirmation-copy">Reset links expire and can be used once. Ask for a new one.</p>
      <Link className="button block confirmation-action" to="/forgot-password">Send a new link</Link>
    </div></div>
  </Page>
}
