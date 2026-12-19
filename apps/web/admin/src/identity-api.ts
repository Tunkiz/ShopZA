import { z } from 'zod'

export const credentialsSchema = z.object({
  email: z.string().trim().email('Enter a valid email address.').max(256),
  password: z.string().min(1, 'Enter your password.').max(128),
})
export const codeSchema = z.object({
  code: z.string().regex(/^[0-9]{6}$/, 'Enter all 6 digits.'),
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

const csrfSchema = z.object({ token: z.string().min(1) })

async function write(path: string, method: 'POST' | 'PUT', data?: Credentials | Code | { reason: string; role?: AdminUser['role'] }): Promise<void> {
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
  if (response.status !== 204) throw new AdminApiError(response.status)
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
