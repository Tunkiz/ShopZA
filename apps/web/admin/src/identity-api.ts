import { z } from 'zod'

export const credentialsSchema = z.object({
  email: z.string().trim().email('Enter a valid email address.').max(256),
  password: z.string().min(1, 'Enter your password.').max(128),
})
export const codeSchema = z.object({
  code: z.string().regex(/^(?:[0-9]{6}|[A-Za-z2-7]{26})$/, 'Enter a 6-digit authenticator code or an unused recovery code.')
    .transform(value => value.toUpperCase()),
})
export type Credentials = z.infer<typeof credentialsSchema>
export type Code = z.infer<typeof codeSchema>
export const adminSessionQueryKey = ['admin-session'] as const

export class AdminApiError extends Error {
  readonly status: number

  constructor(status: number) {
    super(`Request failed with status ${status}`)
    this.status = status
  }
}

export function createAdminInvitation(email: string, role: AdminUser['role'], reason: string) {
  return write('/api/v1/admin/users/invitations', 'POST', { email, role, reason }, 202)
}

export function requestAdminMfaRecovery(id: string, reason: string) {
  return write(`/api/v1/admin/users/${encodeURIComponent(id)}/mfa-recovery`, 'POST', { reason }, 202)
}

const enrollmentSchema = z.object({ email: z.string().email(), role: z.enum(['Administrator', 'SuperAdministrator']), authenticatorKey: z.string().min(1) })
const recoveryCodesSchema = z.object({ recoveryCodes: z.array(z.string().length(26)).length(10) })

export async function beginAdminInvitationEnrollment(data: { token: string; firstName: string; lastName: string; password: string }) {
  const response = await write('/api/v1/admin/auth/invitation/enrollment', 'POST', data, 200)
  return enrollmentSchema.parse(await response.json())
}

export async function confirmAdminInvitationEnrollment(data: { token: string; code: string }) {
  const response = await write('/api/v1/admin/auth/invitation/confirm', 'POST', data, 200)
  return recoveryCodesSchema.parse(await response.json())
}

const csrfSchema = z.object({ token: z.string().min(1) })

type AdminWriteData = Credentials | Code | { reason: string; role?: AdminUser['role'] } |
  { email: string; role: AdminUser['role']; reason: string } |
  { token: string; firstName: string; lastName: string; password: string } |
  { token: string; code: string }

async function write(path: string, method: 'POST' | 'PUT', data?: AdminWriteData, expectedStatus = 204): Promise<Response> {
  const csrfResponse = await fetch('/api/v1/admin/auth/antiforgery', { credentials: 'same-origin', cache: 'no-store' })
  if (!csrfResponse.ok) throw new AdminApiError(csrfResponse.status)
  const csrf = csrfSchema.parse(await csrfResponse.json())
  const response = await fetch(path, {
    method,
    credentials: 'same-origin',
    headers: {
      ...(data ? { 'Content-Type': 'application/json' } : {}),
      'X-CSRF-TOKEN': csrf.token,
    },
    body: data ? JSON.stringify(data) : undefined,
  })
  if (response.status !== expectedStatus) throw new AdminApiError(response.status)
  return response
}

export const beginAdminSignIn = (data: Credentials) => write('/api/v1/admin/auth/login', 'POST', data)
export const verifyAdminSignIn = (data: Code) => write('/api/v1/admin/auth/verify', 'POST', data)
export const signOutAdmin = () => write('/api/v1/admin/auth/logout', 'POST')

const adminUsersSchema = z.object({
  users: z.array(z.object({
    id: z.string().uuid(),
    firstName: z.string(),
    lastName: z.string(),
    email: z.string().nullable(),
    role: z.enum(['Administrator', 'SuperAdministrator']),
    twoFactorEnabled: z.boolean(),
    status: z.string(),
    lastSignIn: z.string().nullable(),
    isCurrentUser: z.boolean(),
    canChangeAccess: z.boolean(),
  })),
  page: z.number().int().positive(),
  hasMore: z.boolean(),
  canManage: z.boolean(),
  invitations: z.array(z.object({
    id: z.string().uuid(), email: z.string(), role: z.enum(['Administrator', 'SuperAdministrator']),
    expiresAt: z.string(),
  })).default([]),
})
export type AdminUser = z.infer<typeof adminUsersSchema>['users'][number]
export const adminUsersQueryKey = ['admin-users'] as const

export async function getAdminUsers(page: number, signal?: AbortSignal) {
  const response = await fetch(`/api/v1/admin/users?page=${page}`, {
    credentials: 'same-origin', cache: 'no-store', signal,
  })
  if (!response.ok) throw new AdminApiError(response.status)
  return adminUsersSchema.parse(await response.json())
}

export function changeAdminAccess(id: string, disabled: boolean, reason: string) {
  return write(`/api/v1/admin/users/${encodeURIComponent(id)}/${disabled ? 'disable' : 'enable'}`, 'POST', { reason })
}

export function changeAdminRole(id: string, role: AdminUser['role'], reason: string) {
  return write(`/api/v1/admin/users/${encodeURIComponent(id)}/role`, 'PUT', { role, reason })
}

export async function getAdminSession(signal?: AbortSignal): Promise<boolean> {
  const response = await fetch('/api/v1/admin/auth/session', {
    credentials: 'same-origin', cache: 'no-store', signal,
  })
  if (response.status === 204) return true
  if (response.status === 401) return false
  throw new AdminApiError(response.status)
}
