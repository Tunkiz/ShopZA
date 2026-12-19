import { zodResolver } from '@hookform/resolvers/zod'
import type { UseMutationResult } from '@tanstack/react-query'
import { useEffect } from 'react'
import { useForm } from 'react-hook-form'
import { Link } from 'react-router-dom'
import { Field } from './AuthForm'
import { AccountNavigation } from './CustomerProfile'
import { ApiError, changePasswordSchema } from './identity-api'
import type { ChangePassword } from './identity-api'

export function CustomerSecurity({ change }: { change: UseMutationResult<void, Error, ChangePassword> }) {
  const form = useForm<ChangePassword>({ resolver: zodResolver(changePasswordSchema) })
  useEffect(() => { document.title = 'ShopZA - My account' }, [])
  return <>
    <div className="breadcrumbs"><Link to="/">Home</Link> › My account › Password and security</div>
    <section className="account-page">
      <h1>My account</h1>
      <AccountNavigation active="security" />
      <div className="panel account-panel">
        <h2>Change password</h2>
        <form onSubmit={form.handleSubmit((value) => change.mutate(value))} noValidate>
          <Field label="Current password" id="current-password" type="password" autoComplete="current-password"
            maxLength={128} registration={form.register('currentPassword')} error={form.formState.errors.currentPassword?.message} />
          <Field label="New password" id="new-password" type="password" autoComplete="new-password"
            maxLength={128} registration={form.register('newPassword')} error={form.formState.errors.newPassword?.message} />
          <p className="muted form-hint">Changing your password signs you out on all devices.</p>
          {change.isError && <p className="form-error" role="alert">{
            change.error instanceof ApiError && change.error.status === 400 ? 'Your current password is incorrect.' :
              change.error instanceof ApiError && change.error.status === 422 ? 'Your new password does not meet the requirements.' :
                change.error instanceof ApiError && change.error.status === 409 ? 'Your account changed. Please sign in again.' :
                change.error instanceof ApiError && change.error.status === 429 ? 'Too many requests. Please try again later.' :
                  'We could not change your password. Please try again.'
          }</p>}
          <button className="button" type="submit" disabled={change.isPending}>
            {change.isPending ? 'Changing password…' : 'Change password'}
          </button>
        </form>
      </div>
      <div className="panel account-panel">
        <h2>Where you are signed in</h2>
        <p className="muted">Session management is not available yet.</p>
        <button className="button ghost" type="button" disabled>Sign out everywhere</button>
      </div>
    </section>
  </>
}
