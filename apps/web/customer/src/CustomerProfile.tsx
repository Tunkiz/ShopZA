import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import { useForm } from 'react-hook-form'
import { Link } from 'react-router-dom'
import { Field } from './AuthForm'
import { customerProfileQueryKey, customerProfileSchema, getCustomerProfile, updateCustomerProfile } from './identity-api'
import type { CustomerProfileUpdate } from './identity-api'

export function AccountNavigation({ active }: { active: 'profile' | 'security' }) {
  return <nav className="account-tabs" aria-label="Account sections">
    {active === 'profile' ? <span aria-current="page">Profile</span> : <Link to="/account/profile">Profile</Link>}
    {active === 'security' ? <span aria-current="page">Password and security</span> : <Link to="/account/security">Password and security</Link>}
    <span aria-disabled="true">Addresses</span>
    <span aria-disabled="true">Notifications</span>
    <span aria-disabled="true">Delete account</span>
  </nav>
}

export function CustomerProfile() {
  const queryClient = useQueryClient()
  const profile = useQuery({
    queryKey: customerProfileQueryKey, queryFn: ({ signal }) => getCustomerProfile(signal), retry: false,
    refetchOnWindowFocus: false,
  })
  const form = useForm<CustomerProfileUpdate>({ resolver: zodResolver(customerProfileSchema) })
  const { reset } = form
  const update = useMutation({
    mutationFn: updateCustomerProfile, retry: false,
    onSuccess: async () => { await queryClient.invalidateQueries({ queryKey: customerProfileQueryKey }) },
  })
  useEffect(() => { document.title = 'ShopZA – My account' }, [])
  useEffect(() => {
    if (profile.data) reset({
      firstName: profile.data.firstName, lastName: profile.data.lastName, phoneNumber: profile.data.phoneNumber ?? '',
    })
  }, [profile.data, reset])

  return <>
    <div className="breadcrumbs"><Link to="/">Home</Link> › My account › Profile</div>
    <section className="account-page">
      <h1>My account</h1>
      <AccountNavigation active="profile" />
      <div className="panel account-panel">
        <h2>Your details</h2>
        {profile.isPending && <p role="status">Loading your details…</p>}
        {profile.isError && <><p className="form-error" role="alert">We could not load your details. Please try again.</p>
          <button type="button" className="button ghost" onClick={() => { void profile.refetch() }}>Retry</button></>}
        {profile.data && <form onSubmit={form.handleSubmit((value) => update.mutate(value))} noValidate>
          <div className="field-row">
            <Field label="First name" id="profile-first-name" autoComplete="given-name" maxLength={100}
              registration={form.register('firstName')} error={form.formState.errors.firstName?.message} />
            <Field label="Surname" id="profile-last-name" autoComplete="family-name" maxLength={100}
              registration={form.register('lastName')} error={form.formState.errors.lastName?.message} />
          </div>
          <Field label="Cellphone" id="profile-phone" type="tel" autoComplete="tel" maxLength={40}
            registration={form.register('phoneNumber')} error={form.formState.errors.phoneNumber?.message} />
          <p className="muted form-hint">Used only for delivery updates.</p>
          <label className="field" htmlFor="profile-email"><span>Email address</span>
            <input id="profile-email" value={profile.data.email} disabled />
          </label>
          <p className="muted form-hint">Verified. Changing email is not available yet.</p>
          {update.isError && <p className="form-error" role="alert">We could not save your details. Please try again.</p>}
          {update.isSuccess && <p role="status">Your details have been saved.</p>}
          <button className="button" type="submit" disabled={update.isPending}>{update.isPending ? 'Saving…' : 'Save changes'}</button>
        </form>}
      </div>
    </section>
  </>
}
