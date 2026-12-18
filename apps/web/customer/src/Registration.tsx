import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom'
import { Field, Page } from './AuthForm'
import {
  ApiError,
  registerCustomer,
  registrationSchema,
  resendVerification,
  resendVerificationSchema,
  verificationSchema,
  verifyEmail,
} from './identity-api'
import type { Registration, ResendVerification, Verification } from './identity-api'

function useCountdown(initialDeadline: number | null) {
  const [clock, setClock] = useState(() => ({ deadline: initialDeadline, now: Date.now() }))
  const { deadline, now } = clock

  useEffect(() => {
    if (deadline === null) return
    const timer = window.setInterval(() => {
      const currentTime = Date.now()
      setClock((current) => ({ ...current, now: currentTime }))
      if (currentTime >= deadline) window.clearInterval(timer)
    }, 1000)
    return () => window.clearInterval(timer)
  }, [deadline])

  return {
    seconds: deadline === null ? 0 : Math.max(0, Math.ceil((deadline - now) / 1000)),
    start: (nextDeadline: number) => setClock({ deadline: nextDeadline, now: Date.now() }),
  }
}

function countdownText(seconds: number) {
  if (seconds === 0) return 'You can request another code now.'
  const minutes = Math.floor(seconds / 60).toString().padStart(2, '0')
  const remainder = (seconds % 60).toString().padStart(2, '0')
  return `You can request another code in ${minutes}:${remainder}.`
}

function errorMessage(error: unknown, type: 'registration' | 'verification'): string {
  if (error instanceof ApiError) {
    if (error.status === 429) return 'Too many requests. Please try again later.'
    if (type === 'registration' && error.validationMessages.length > 0) {
      return error.validationMessages.join(' ')
    }
    if (type === 'verification' && error.status === 400) {
      return 'This verification is invalid or has expired. Check your details; if it has expired, new instructions are needed.'
    }
  }
  return type === 'registration'
    ? 'We could not submit your registration. Please try again.'
    : 'We could not verify your email. Please try again.'
}

export function RegisterPage() {
  const navigate = useNavigate()
  const { register, handleSubmit, reset, formState: { errors } } = useForm<Registration>({
    resolver: zodResolver(registrationSchema),
  })
  const mutation = useMutation({ mutationFn: registerCustomer, retry: false, gcTime: 0 })

  function submit(values: Registration) {
    mutation.mutate(values, {
      onSuccess: () => {
        reset()
        mutation.reset()
        navigate('/registration-pending')
      },
    })
  }

  return (
    <Page title="Create account">
      <h1 tabIndex={-1} autoFocus>Create your account</h1>
      <div className="panel">
        <p className="muted form-intro">Create a customer account to shop on ShopZA. All fields are required.</p>
        <form onSubmit={handleSubmit(submit)} noValidate>
          <div className="field-row">
            <Field label="First name" id="first-name" autoComplete="given-name" maxLength={100} required registration={register('firstName')} error={errors.firstName?.message} />
            <Field label="Last name" id="last-name" autoComplete="family-name" maxLength={100} required registration={register('lastName')} error={errors.lastName?.message} />
          </div>
          <Field label="Email address" id="email" type="email" autoComplete="email" maxLength={256} required registration={register('email')} error={errors.email?.message} />
          <Field label="Cellphone number" id="phone-number" type="tel" autoComplete="tel" maxLength={40} required registration={register('phoneNumber')} error={errors.phoneNumber?.message} />
          <Field label="Password" id="password" type="password" autoComplete="new-password" maxLength={128} required aria-describedby="password-hint" registration={register('password', { deps: 'confirmPassword' })} error={errors.password?.message} />
          <p id="password-hint" className="muted form-hint">At least 8 characters, including an uppercase letter, a lowercase letter, a number and a symbol.</p>
          <Field label="Confirm password" id="confirm-password" type="password" autoComplete="new-password" maxLength={128} required registration={register('confirmPassword')} error={errors.confirmPassword?.message} />
          {mutation.isError && <p className="form-error" role="alert">{errorMessage(mutation.error, 'registration')}</p>}
          <button className="button block" type="submit" disabled={mutation.isPending}>
            {mutation.isPending ? 'Creating account…' : 'Create account'}
          </button>
          {mutation.isPending && <p className="muted form-status" role="status">Submitting your registration…</p>}
        </form>
      </div>
    </Page>
  )
}

export function RegistrationPendingPage() {
  return (
    <Page title="Create account" pageTitle="Check your email">
      <h1 tabIndex={-1} autoFocus>Check your email</h1>
      <div className="panel">
        <p>If registration can be completed, verification instructions will be sent.</p>
        <p className="muted pending-help">Use the verification code from the email to verify your address.</p>
        <Link className="button block pending-action" to="/verify-email">Verify email</Link>
      </div>
    </Page>
  )
}

export function VerifyEmailPage() {
  const navigate = useNavigate()
  const { register, handleSubmit, reset, formState: { errors } } = useForm<Verification>({
    resolver: zodResolver(verificationSchema),
  })
  const mutation = useMutation({ mutationFn: verifyEmail, retry: false, gcTime: 0 })

  function submit(values: Verification) {
    mutation.mutate(values, {
      onSuccess: () => {
        reset()
        mutation.reset()
        navigate('/email-verified', { replace: true, state: { verificationComplete: true } })
      },
    })
  }

  return (
    <Page title="Verify email">
      <h1 tabIndex={-1} autoFocus>Verify your email</h1>
      <div className="panel">
        <p className="muted form-intro">Enter the 12-digit verification code from your email.</p>
        <form onSubmit={handleSubmit(submit)} noValidate>
          <Field label="Verification code" id="verification-code" inputMode="numeric" autoComplete="one-time-code" maxLength={2048} required registration={register('token')} error={errors.token?.message} />
          {mutation.isError && <p className="form-error" role="alert">{errorMessage(mutation.error, 'verification')}</p>}
          <button className="button block" type="submit" disabled={mutation.isPending}>
            {mutation.isPending ? 'Verifying…' : 'Verify email'}
          </button>
          {mutation.isPending && <p className="muted form-status" role="status">Verifying your email…</p>}
        </form>
        <p className="muted resend-link">Need a new code? <Link to="/resend-verification">Resend verification code</Link></p>
      </div>
    </Page>
  )
}

export function ResendVerificationPage() {
  const navigate = useNavigate()
  const { seconds, start: startCountdown } = useCountdown(null)
  const { register, handleSubmit, formState: { errors } } = useForm<ResendVerification>({
    resolver: zodResolver(resendVerificationSchema),
  })
  const mutation = useMutation({ mutationFn: resendVerification, retry: false, gcTime: 0 })

  function submit(values: ResendVerification) {
    mutation.mutate(values, {
      onSuccess: (retryAfter) => {
        mutation.reset()
        navigate('/resend-verification-sent', {
          replace: true,
          state: { resendAvailableAt: Date.now() + retryAfter * 1000 },
        })
      },
      onError: (error) => {
        if (error instanceof ApiError && error.status === 429 && error.retryAfterSeconds !== undefined) {
          startCountdown(Date.now() + error.retryAfterSeconds * 1000)
        }
      },
    })
  }

  return (
    <Page title="Verify email" pageTitle="Resend verification code">
      <h1 tabIndex={-1} autoFocus>Resend verification code</h1>
      <div className="panel">
        <p className="muted form-intro">Enter the email address you used to create your account.</p>
        <form onSubmit={handleSubmit(submit)} noValidate>
          <Field label="Email address" id="resend-email" type="email" autoComplete="email" maxLength={256} required registration={register('email')} error={errors.email?.message} />
          {mutation.isError && <p className="form-error" role="alert">
            {mutation.error instanceof ApiError && mutation.error.status === 429
              ? 'Too many requests. Please try again later.'
              : 'We could not confirm your request. Please try again.'}
          </p>}
          {seconds > 0 && <p className="muted form-error-timer" role="timer">{countdownText(seconds)}</p>}
          <button className="button block" type="submit" disabled={mutation.isPending || seconds > 0}>
            {mutation.isPending ? 'Sending request…' : 'Send verification code'}
          </button>
          {mutation.isPending && <p className="muted form-status" role="status">Sending your request…</p>}
        </form>
        <p className="muted resend-link"><Link to="/verify-email">Back to verify email</Link></p>
      </div>
    </Page>
  )
}

export function ResendVerificationSentPage() {
  const state: unknown = useLocation().state
  const deadline = state && typeof state === 'object' && 'resendAvailableAt' in state &&
    typeof state.resendAvailableAt === 'number' && Number.isFinite(state.resendAvailableAt)
    ? state.resendAvailableAt
    : null
  const { seconds } = useCountdown(deadline)
  if (deadline === null) return <Navigate to="/resend-verification" replace />

  return (
    <Page title="Verify email" pageTitle="Check your email">
      <h1 tabIndex={-1} autoFocus>Check your email</h1>
      <div className="panel">
        <p>If the email address is eligible, verification instructions will be sent.</p>
        <p className="muted pending-help">Check your inbox and spam folder for the verification code.</p>
        <Link className="button block pending-action" to="/verify-email">Verify email</Link>
        <p className="muted resend-link" role="timer">{countdownText(seconds)}</p>
        {seconds > 0
          ? <button className="button ghost block resend-action" type="button" disabled>Resend verification code</button>
          : <Link className="button ghost block resend-action" to="/resend-verification">Resend verification code</Link>}
      </div>
    </Page>
  )
}

export function EmailVerifiedPage() {
  const state: unknown = useLocation().state
  if (!state || typeof state !== 'object' || !('verificationComplete' in state) || state.verificationComplete !== true) {
    return <Navigate to="/verify-email" replace />
  }
  return (
    <Page title="Verify email" pageTitle="Email verified">
      <div className="panel">
        <div className="confirmation">
          <div className="confirmation-icon" aria-hidden="true">✓</div>
          <h1 tabIndex={-1} autoFocus>Email verified</h1>
          <p className="muted confirmation-copy">Your email address has been verified.</p>
          <Link className="button confirmation-action" to="/">Back to home</Link>
        </div>
      </div>
    </Page>
  )
}
