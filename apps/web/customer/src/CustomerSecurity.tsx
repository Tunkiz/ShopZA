import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { UseMutationResult } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link } from 'react-router-dom'
import { Field } from './AuthForm'
import { AccountNavigation } from './CustomerProfile'
import { ApiError, changeCustomerPassword, changePasswordSchema, customerDevicesQueryKey, getCustomerDevices, revokeCustomerDevice } from './identity-api'
import type { ChangePassword } from './identity-api'

export function CustomerSecurity({ signOutEverywhere }: { signOutEverywhere: UseMutationResult<void, Error, void> }) {
  const form = useForm<ChangePassword>({ resolver: zodResolver(changePasswordSchema) })
  const [changed, setChanged] = useState(false)
  const dialog = useRef<HTMLDialogElement>(null)
  const queryClient = useQueryClient()
  const change = useMutation({ mutationFn: changeCustomerPassword, retry: false, gcTime: 0 })
  const devices = useQuery({ queryKey: customerDevicesQueryKey, queryFn: ({ signal }) => getCustomerDevices(signal), retry: false, gcTime: 0 })
  const revoke = useMutation({ mutationFn: revokeCustomerDevice, retry: false,
    onSuccess: async () => { await queryClient.invalidateQueries({ queryKey: customerDevicesQueryKey }) } })
  useEffect(() => { document.title = 'ShopZA - My account' }, [])
  return <>
    <div className="breadcrumbs"><Link to="/">Home</Link> › My account › Password and security</div>
    <section className="account-page">
      <h1>My account</h1>
      <AccountNavigation active="security" />
      <div className="panel account-panel">
        <h2>Change password</h2>
        <form onSubmit={form.handleSubmit((value) => {
          setChanged(false)
          change.mutate(value, { onSuccess: () => { form.reset(); change.reset(); setChanged(true); void queryClient.invalidateQueries({ queryKey: customerDevicesQueryKey }) } })
        })} noValidate>
          <Field label="Current password" id="current-password" type="password" autoComplete="current-password"
            maxLength={128} registration={form.register('currentPassword')} error={form.formState.errors.currentPassword?.message} />
          <Field label="New password" id="new-password" type="password" autoComplete="new-password"
            maxLength={128} registration={form.register('newPassword')} error={form.formState.errors.newPassword?.message} />
          <p className="muted form-hint">Changing your password signs out other devices.</p>
          {changed && <p role="status">Password changed. Other devices were signed out.</p>}
          {change.isError && <p className="form-error" role="alert">{
            change.error instanceof ApiError && change.error.status === 400 ? 'Your current password is incorrect.' :
              change.error instanceof ApiError && change.error.status === 422 ? 'Your new password does not meet the requirements.' :
                change.error instanceof ApiError && change.error.status === 409 ? 'Your account changed. Please sign in again.' :
                change.error instanceof ApiError && change.error.status === 429 ? 'Too many requests. Please try again later.' :
                  'We could not change your password. Please try again.'
          }</p>}
          <button className="button" type="submit" disabled={change.isPending || signOutEverywhere.isPending}>
            {change.isPending ? 'Changing password…' : 'Change password'}
          </button>
        </form>
      </div>
      <div className="panel account-panel">
        <h2>Where you are signed in</h2>
        {devices.isPending && <p role="status">Loading sessions…</p>}
        {devices.isError && <><p className="form-error" role="alert">{
          devices.error instanceof ApiError && devices.error.status === 503
            ? 'Sessions may be updating or temporarily unavailable. Please retry.'
            : 'We could not load your sessions. Please try again.'
        }</p>
          <button className="button ghost" type="button" onClick={() => { void devices.refetch() }}>Retry</button></>}
        {devices.data?.incomplete && <p className="form-error" role="alert">Some sessions could not be identified. Sign out everywhere to protect your account.</p>}
        {devices.data?.sessions.map(device => <div key={device.id}>
          <p id={`session-${device.id}`}>{device.current ? 'This device' : device.device ?? 'Other device'} <span className="muted">
            {device.current ? '· Current' : device.issuedAt ? `· Signed in ${new Date(device.issuedAt).toLocaleString()}` : '· Sign-in date unavailable'}
          </span></p>
          {device.current && device.device && <p className="muted">{device.device}</p>}
          {!device.current && <button className="button ghost" type="button" aria-describedby={`session-${device.id}`} disabled={revoke.isPending || signOutEverywhere.isPending}
            onClick={() => revoke.mutate(device.id)}>Sign out this device</button>}
        </div>)}
        {revoke.isError && <p className="form-error" role="alert">We could not sign out that device. Please try again.</p>}
        <button className="button ghost" type="button" disabled={change.isPending} onClick={() => dialog.current?.showModal()}>Sign out everywhere</button>
      </div>
      <dialog ref={dialog} className="account-dialog" aria-labelledby="sign-out-everywhere-title"
        onCancel={(event) => { if (signOutEverywhere.isPending) event.preventDefault() }}
        onClick={(event) => { if (event.target === event.currentTarget && !signOutEverywhere.isPending) dialog.current?.close() }}
        onClose={() => { if (!signOutEverywhere.isSuccess) signOutEverywhere.reset() }}>
        <div className="account-dialog-header">
          <h2 id="sign-out-everywhere-title">Sign out everywhere?</h2>
          <button type="button" className="account-dialog-close" aria-label="Close" disabled={signOutEverywhere.isPending}
            onClick={() => dialog.current?.close()}>×</button>
        </div>
        <p>You will be signed out on every device, including this one.</p>
        {signOutEverywhere.isError && <p className="form-error" role="alert">We could not sign you out everywhere. Please try again.</p>}
        <div className="account-dialog-actions">
          <button className="button ghost" type="button" autoFocus disabled={signOutEverywhere.isPending} onClick={() => dialog.current?.close()}>Cancel</button>
          <button className="button dark" type="button" disabled={signOutEverywhere.isPending} onClick={() => signOutEverywhere.mutate()}>
            {signOutEverywhere.isPending ? 'Signing out…' : 'Sign out everywhere'}
          </button>
        </div>
      </dialog>
    </section>
  </>
}
