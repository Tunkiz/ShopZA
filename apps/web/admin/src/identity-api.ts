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

async function post(path: string, data?: Credentials | Code): Promise<void> {
  const csrfResponse = await fetch('/api/v1/admin/auth/antiforgery', { credentials: 'same-origin', cache: 'no-store' })
  if (!csrfResponse.ok) throw new AdminApiError(csrfResponse.status)
  const csrf = csrfSchema.parse(await csrfResponse.json())
  const response = await fetch(`/api/v1/admin/auth/${path}`, {
    method: 'POST',
    credentials: 'same-origin',
    headers: {
      ...(data ? { 'Content-Type': 'application/json' } : {}),
      'X-CSRF-TOKEN': csrf.token,
    },
    body: data ? JSON.stringify(data) : undefined,
  })
  if (response.status !== 204) throw new AdminApiError(response.status)
}

export const beginAdminSignIn = (data: Credentials) => post('login', data)
export const verifyAdminSignIn = (data: Code) => post('verify', data)
export const signOutAdmin = () => post('logout')

export async function getAdminSession(signal?: AbortSignal): Promise<boolean> {
  const response = await fetch('/api/v1/admin/auth/session', {
    credentials: 'same-origin', cache: 'no-store', signal,
  })
  if (response.status === 204) return true
  if (response.status === 401) return false
  throw new AdminApiError(response.status)
}
