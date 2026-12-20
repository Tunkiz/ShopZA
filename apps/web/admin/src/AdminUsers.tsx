import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { AdminApiError, adminUsersQueryKey, changeAdminAccess, changeAdminRole, createAdminInvitation, getAdminUsers, requestAdminMfaRecovery } from './identity-api'
import type { AdminUser } from './identity-api'

const reasonSchema = z.object({ reason: z.string().trim().min(10, 'Enter at least 10 characters.').max(1000) })
const invitationSchema = z.object({
  email: z.string().trim().email('Enter a valid email address.').max(256),
  role: z.enum(['Administrator', 'SuperAdministrator']),
  reason: z.string().trim().min(10, 'Enter at least 10 characters.').max(1000),
})
type Reason = z.infer<typeof reasonSchema>

function ChangeAdminDialog({ user, action, onClose }: { user: AdminUser; action: 'access' | 'role' | 'mfa'; onClose: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const queryClient = useQueryClient()
  const form = useForm<Reason>({ resolver: zodResolver(reasonSchema) })
  const disable = user.status === 'Active'
  const newRole = user.role === 'Administrator' ? 'SuperAdministrator' : 'Administrator'
  const title = action === 'role' ? `Change ${user.firstName} ${user.lastName}'s role?`
    : action === 'mfa' ? `Reset ${user.firstName} ${user.lastName}'s two-step sign-in?`
      : `${disable ? 'Disable' : 'Enable'} ${user.firstName} ${user.lastName}?`
  const change = action === 'mfa' ? 'recovery' : action
  const mutation = useMutation({
    mutationFn: ({ reason }: Reason) => action === 'role'
      ? changeAdminRole(user.id, newRole, reason)
      : action === 'mfa' ? requestAdminMfaRecovery(user.id, reason)
        : changeAdminAccess(user.id, disable, reason),
    retry: false,
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: adminUsersQueryKey })
      onClose()
    },
  })
  useEffect(() => {
    const element = dialog.current
    element?.showModal()
    return () => { if (element?.open) element.close() }
  }, [])

  return <dialog ref={dialog} className="admin-dialog" aria-labelledby="access-dialog-title"
    onCancel={(event) => { event.preventDefault(); if (!mutation.isPending) { dialog.current?.close(); onClose() } }}>
    <h2 id="access-dialog-title">{title}</h2>
    {action === 'role' && <p>Change role from {user.role} to {newRole}. This signs them out of the admin portal.</p>}
    {action === 'mfa' && <p>This disables their admin access and invalidates their current sessions. They must use the emailed recovery link, their current password, and a new authenticator code to regain access.</p>}
    <form onSubmit={form.handleSubmit((value) => mutation.mutate(value))} noValidate>
      <label className="login-field" htmlFor="reason"><span>Reason</span>
        <textarea id="reason" autoFocus maxLength={1000} aria-invalid={!!form.formState.errors.reason}
          aria-describedby={form.formState.errors.reason ? 'reason-error' : undefined} {...form.register('reason')} />
        {form.formState.errors.reason && <em id="reason-error">{form.formState.errors.reason.message}</em>}
      </label>
      {mutation.isError && <p className="login-error" role="alert">{
        mutation.error instanceof AdminApiError && mutation.error.status === 409
          ? `${change === 'role' ? 'Role' : change === 'recovery' ? 'Recovery' : 'Access'} could not be changed. Refresh the list and try again.`
          : `We could not change ${change}. Please try again.`
      }</p>}
      <div className="dialog-actions">
        <button type="button" className="admin-button ghost" onClick={() => { dialog.current?.close(); onClose() }} disabled={mutation.isPending}>Cancel</button>
        <button type="submit" className={`admin-button${action === 'access' && disable ? ' dark' : ''}`} disabled={mutation.isPending}>
          {mutation.isPending ? 'Saving…' : action === 'role' ? 'Change role' : action === 'mfa' ? 'Send recovery link' : disable ? 'Disable admin' : 'Enable admin'}
        </button>
      </div>
    </form>
  </dialog>
}

function InviteAdminDialog({ onClose }: { onClose: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null)
  const queryClient = useQueryClient()
  const form = useForm<z.infer<typeof invitationSchema>>({
    resolver: zodResolver(invitationSchema), defaultValues: { role: 'Administrator' },
  })
  const mutation = useMutation({
    mutationFn: (value: z.infer<typeof invitationSchema>) => createAdminInvitation(value.email, value.role, value.reason),
    retry: false,
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: adminUsersQueryKey })
      onClose()
    },
  })
  useEffect(() => {
    const element = dialog.current
    element?.showModal()
    return () => { if (element?.open) element.close() }
  }, [])
  return <dialog ref={dialog} className="admin-dialog" aria-labelledby="invite-admin-title"
    onCancel={event => { event.preventDefault(); if (!mutation.isPending) onClose() }}>
    <h2 id="invite-admin-title">Invite an administrator</h2>
    <p>They choose their own password and must finish authenticator setup before an admin role is granted.</p>
    <form onSubmit={form.handleSubmit(value => mutation.mutate(value))} noValidate>
      <label className="login-field" htmlFor="invite-email"><span>Email</span>
        <input id="invite-email" type="email" autoComplete="email" maxLength={256} {...form.register('email')} />
        {form.formState.errors.email && <em>{form.formState.errors.email.message}</em>}
      </label>
      <label className="login-field" htmlFor="invite-role"><span>Role</span>
        <select id="invite-role" {...form.register('role')}><option>Administrator</option><option>SuperAdministrator</option></select>
      </label>
      <label className="login-field" htmlFor="invite-reason"><span>Reason for invitation</span>
        <textarea id="invite-reason" maxLength={1000} {...form.register('reason')} />
        {form.formState.errors.reason && <em>{form.formState.errors.reason.message}</em>}
      </label>
      {mutation.isError && <p className="login-error" role="alert">{
        mutation.error instanceof AdminApiError && mutation.error.status === 409
          ? 'An account or active invitation already uses this email.'
          : mutation.error instanceof AdminApiError && mutation.error.status === 503
            ? 'Administrator invitations are not enabled.'
            : 'We could not send the invitation. Please try again.'
      }</p>}
      <div className="dialog-actions">
        <button type="button" className="admin-button ghost" onClick={onClose} disabled={mutation.isPending}>Cancel</button>
        <button type="submit" className="admin-button" disabled={mutation.isPending}>{mutation.isPending ? 'Sending…' : 'Send invitation'}</button>
      </div>
    </form>
  </dialog>
}

export function AdminUsers() {
  const [page, setPage] = useState(1)
  const [selected, setSelected] = useState<{ user: AdminUser; action: 'access' | 'role' | 'mfa' } | null>(null)
  const [inviteOpen, setInviteOpen] = useState(false)
  const users = useQuery({
    queryKey: [...adminUsersQueryKey, page],
    queryFn: ({ signal }) => getAdminUsers(page, signal),
    retry: false,
  })
  useEffect(() => { document.title = 'Settings · ShopZA Admin' }, [])

  return <section className="settings-content">
    <div className="settings-tabs" aria-label="Settings sections">
      <span aria-current="page">Admin users</span>
      <span aria-disabled="true" title="Coming soon">Roles and permissions</span>
      <span aria-disabled="true" title="Coming soon">Security</span>
      <span aria-disabled="true" title="Coming soon">Audit log</span>
    </div>
    <div className="admin-table">
      <div className="admin-table-tools"><b>Admin users</b>
        {users.data?.canManage
          ? <button className="admin-button small" onClick={() => setInviteOpen(true)}>Invite admin</button>
          : users.data && <span className="admin-muted">SuperAdministrator only</span>}
      </div>
      {users.isPending && <p className="admin-message" role="status">Loading admin users…</p>}
      {users.isError && <div className="admin-message">
        <p className="login-error" role="alert">We could not load admin users. Please try again.</p>
        <button className="admin-button ghost" onClick={() => { void users.refetch() }} disabled={users.isFetching}>Retry</button>
      </div>}
      {users.data && <>
        {users.data.users.length === 0 ? <p className="admin-message">No admin users found.</p> :
          <div className="admin-table-scroll"><table>
            <thead><tr><th>Name</th><th>Role</th><th>Two-step sign-in</th><th>Last sign-in</th><th>Status</th><th><span className="sr-only">Action</span></th></tr></thead>
            <tbody>{users.data.users.map((user) => <tr key={user.id}>
              <td><b>{user.firstName} {user.lastName}</b><small>{user.email ?? 'Email unavailable'}</small></td>
              <td>{user.role}</td><td>{user.twoFactorEnabled ? 'Enabled' : 'Disabled'}</td>
              <td>{user.lastSignIn ? new Date(user.lastSignIn).toLocaleString('en-ZA') : 'Never'}</td><td>{user.status}</td>
              <td>{user.isCurrentUser ? 'You' : !users.data.canManage ? <span className="admin-muted">SuperAdministrator only</span>
                : <>{user.canChangeAccess
                  ? <><button className="admin-button ghost small" onClick={() => setSelected({ user, action: 'access' })}>{user.status === 'Active' ? 'Disable' : 'Enable'}</button>{' '}
                    <button className="admin-button ghost small" aria-label={`Change role for ${user.firstName} ${user.lastName}`} onClick={() => setSelected({ user, action: 'role' })}>Change role</button></>
                  : <span className="admin-muted">Account inactive</span>}
                  {user.canChangeAccess && user.twoFactorEnabled
                    ? <button className="admin-button ghost small" onClick={() => setSelected({ user, action: 'mfa' })}>Reset MFA</button>
                    : user.canChangeAccess && !user.twoFactorEnabled && user.status === 'Disabled' &&
                      <button className="admin-button ghost small" onClick={() => setSelected({ user, action: 'mfa' })}>Resend recovery</button>}</>}</td>
            </tr>)}</tbody>
          </table></div>}
        <div className="admin-pagination">
          <button className="admin-button ghost small" onClick={() => setPage((value) => value - 1)} disabled={page === 1}>Previous</button>
          <span>Page {page}</span>
          <button className="admin-button ghost small" onClick={() => setPage((value) => value + 1)} disabled={!users.data.hasMore}>Next</button>
        </div>
      </>}
    </div>
    {users.data?.canManage && <div className="admin-table" style={{ marginTop: 16 }}>
      <div className="admin-table-tools"><b>Pending invitations</b></div>
      {users.data.invitations.length === 0 ? <p className="admin-message">No pending invitations.</p> :
        <div className="admin-table-scroll"><table>
          <thead><tr><th>Email</th><th>Role</th><th>Expires</th></tr></thead>
          <tbody>{users.data.invitations.map(invitation => <tr key={invitation.id}>
            <td>{invitation.email}</td><td>{invitation.role}</td>
            <td>{new Date(invitation.expiresAt).toLocaleString('en-ZA')}</td>
          </tr>)}</tbody>
        </table></div>}
    </div>}
    <p className="admin-muted">There is no default administrator. The first SuperAdministrator is created once, during setup, with a strong password and two-step sign-in. Nobody can be given a password by someone else.</p>
    {selected && <ChangeAdminDialog user={selected.user} action={selected.action} onClose={() => setSelected(null)} />}
    {inviteOpen && <InviteAdminDialog onClose={() => setInviteOpen(false)} />}
  </section>
}
