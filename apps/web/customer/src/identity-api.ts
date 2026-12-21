import { z } from 'zod'

export const loginSchema = z.object({
  email: z.string().trim().email('Enter a valid email address.').max(256),
  password: z.string().min(1, 'Enter your password.').max(128),
})

export const registrationSchema = z.object({
  firstName: z.string().trim().min(1, 'Enter your first name.').max(100),
  lastName: z.string().trim().min(1, 'Enter your last name.').max(100),
  email: z.string().trim().email('Enter a valid email address.').max(256),
  phoneNumber: z.string().trim().min(1, 'Enter your cellphone number.').max(40),
  password: z.string()
    .min(8, 'Use at least 8 characters.')
    .max(128)
    .regex(/[a-z]/, 'Include a lowercase letter.')
    .regex(/[A-Z]/, 'Include an uppercase letter.')
    .regex(/[0-9]/, 'Include a number.')
    .regex(/[^a-zA-Z0-9]/, 'Include a symbol.'),
  confirmPassword: z.string().min(1, 'Confirm your password.').max(128),
}).superRefine(({ password, confirmPassword }, context) => {
  if (confirmPassword && password !== confirmPassword) {
    context.addIssue({ code: 'custom', path: ['confirmPassword'], message: 'Passwords do not match.' })
  }
})

export const verificationSchema = z.object({
  token: z.string().trim().min(1, 'Enter the verification code from your email.').max(2048).refine(
    (code) => /^[0-9]{12}$/.test(code) || /^[0-9a-f]{32}\.[A-Za-z0-9_-]+$/i.test(code),
    'Enter the 12-digit verification code from your email.',
  ),
})

export const resendVerificationSchema = z.object({
  email: z.string().trim().email('Enter a valid email address.').max(256),
})

export const resetPasswordSchema = z.object({
  password: registrationSchema.shape.password,
  confirmPassword: z.string().min(1, 'Confirm your password.').max(128),
}).superRefine(({ password, confirmPassword }, context) => {
  if (confirmPassword && password !== confirmPassword) {
    context.addIssue({ code: 'custom', path: ['confirmPassword'], message: 'Passwords do not match.' })
  }
})

export type Registration = z.infer<typeof registrationSchema>
export type Verification = z.infer<typeof verificationSchema>
export type Login = z.infer<typeof loginSchema>
export type ResendVerification = z.infer<typeof resendVerificationSchema>
export type ResetPassword = z.infer<typeof resetPasswordSchema>
export const changePasswordSchema = z.object({
  currentPassword: z.string().min(1, 'Enter your current password.').max(128),
  newPassword: registrationSchema.shape.password,
})
export type ChangePassword = z.infer<typeof changePasswordSchema>
export const customerSessionQueryKey = ['customer-session'] as const
export const customerDevicesQueryKey = ['customer-devices'] as const
export const customerProfileQueryKey = ['customer-profile'] as const

export const customerProfileSchema = z.object({
  firstName: registrationSchema.shape.firstName,
  lastName: registrationSchema.shape.lastName,
  phoneNumber: registrationSchema.shape.phoneNumber,
})
export type CustomerProfileUpdate = z.infer<typeof customerProfileSchema>
const profileResponseSchema = z.object({
  firstName: z.string(), lastName: z.string(), email: z.string().email(), phoneNumber: z.string().nullable(),
})

export class ApiError extends Error {
  readonly status: number
  readonly validationMessages: string[]
  readonly retryAfterSeconds?: number

  constructor(status: number, validationMessages: string[] = [], retryAfterSeconds?: number) {
    super(`Request failed with status ${status}`)
    this.status = status
    this.validationMessages = validationMessages
    this.retryAfterSeconds = retryAfterSeconds
  }
}

const csrfSchema = z.object({ token: z.string().min(1) })
const customerDevicesSchema = z.object({
  sessions: z.array(z.object({
    id: z.string().regex(/^[A-F0-9]{64}$/),
    issuedAt: z.string().refine(value => !Number.isNaN(Date.parse(value))).nullable(),
    current: z.boolean(),
    device: z.string().nullable(),
  })),
  incomplete: z.boolean(),
})
const validationProblemSchema = z.object({
  errors: z.record(z.string(), z.array(z.string())),
})

function retryAfterSeconds(response: Response): number | undefined {
  const header = response.headers.get('Retry-After')
  if (!header || !/^[0-9]+$/.test(header)) return undefined
  const seconds = Number(header)
  return Number.isSafeInteger(seconds) && seconds > 0 && seconds <= (Number.MAX_SAFE_INTEGER - Date.now()) / 1000
    ? seconds
    : undefined
}

async function csrfToken(): Promise<string> {
  const csrfResponse = await fetch('/api/v1/auth/antiforgery', {
    credentials: 'same-origin',
    cache: 'no-store',
  })
  if (!csrfResponse.ok) throw new ApiError(csrfResponse.status)
  const csrf = csrfSchema.parse(await csrfResponse.json())
  return csrf.token
}

async function post(path: string, data: Omit<Registration, 'confirmPassword'> | Verification | Login | ResendVerification | ChangePassword | { userId: string; token: string; password: string } | undefined, expectedStatus: number): Promise<Response> {
  const token = await csrfToken()
  const response = await fetch(`/api/v1/auth/${path}`, {
    method: 'POST',
    credentials: 'same-origin',
    headers: {
      ...(data === undefined ? {} : { 'Content-Type': 'application/json' }),
      'X-CSRF-TOKEN': token,
    },
    body: data === undefined ? undefined : JSON.stringify(data),
  })
  if (response.status === expectedStatus) return response

  let messages: string[] = []
  if (response.status === 400 && response.headers.get('content-type')?.includes('json')) {
    const body: unknown = await response.json()
    const problem = validationProblemSchema.safeParse(body)
    if (problem.success) messages = Object.values(problem.data.errors).flat()
  }
  throw new ApiError(response.status, messages, retryAfterSeconds(response))
}

export async function getCustomerProfile(signal?: AbortSignal) {
  const response = await fetch('/api/v1/customers/profile', { credentials: 'same-origin', cache: 'no-store', signal })
  if (!response.ok) throw new ApiError(response.status)
  return profileResponseSchema.parse(await response.json())
}

export async function updateCustomerProfile(data: CustomerProfileUpdate): Promise<void> {
  const token = await csrfToken()
  const response = await fetch('/api/v1/customers/profile', {
    method: 'PUT', credentials: 'same-origin',
    headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
    body: JSON.stringify(data),
  })
  if (response.status !== 204) throw new ApiError(response.status)
}

export async function loginCustomer(data: Login): Promise<void> {
  await post('login', data, 204)
}

export async function getCustomerSession(signal?: AbortSignal): Promise<boolean> {
  const response = await fetch('/api/v1/auth/session', {
    credentials: 'same-origin',
    cache: 'no-store',
    signal,
  })
  if (response.status === 204) return true
  if (response.status === 401) return false
  throw new ApiError(response.status)
}

export async function logoutCustomer(): Promise<void> {
  await post('logout', undefined, 204)
}

export async function logoutCustomerEverywhere(): Promise<void> {
  await post('logout-everywhere', undefined, 204)
}

export async function getCustomerDevices(signal?: AbortSignal) {
  const response = await fetch('/api/v1/auth/sessions', { credentials: 'same-origin', cache: 'no-store', signal })
  if (!response.ok) throw new ApiError(response.status)
  return customerDevicesSchema.parse(await response.json())
}

export async function revokeCustomerDevice(id: string): Promise<void> {
  if (!/^[A-F0-9]{64}$/.test(id)) throw new Error('Invalid session ID')
  await post(`sessions/${id}/revoke`, undefined, 204)
}

export async function changeCustomerPassword(data: ChangePassword): Promise<void> {
  await post('change-password', data, 204)
}

export async function requestPasswordReset(data: ResendVerification): Promise<void> {
  await post('forgot-password', data, 202)
}

export async function resetCustomerPassword(userId: string, token: string, password: string): Promise<void> {
  await post('reset-password', { userId, token, password }, 204)
}

export async function registerCustomer(data: Registration): Promise<void> {
  const { firstName, lastName, email, phoneNumber, password } = data
  await post('register', { firstName, lastName, email, phoneNumber, password }, 202)
}

export async function verifyEmail(data: Verification): Promise<void> {
  await post('verify-email', data, 204)
}

export async function resendVerification(data: ResendVerification): Promise<number> {
  const response = await post('resend-verification', data, 202)
  const seconds = retryAfterSeconds(response)
  if (seconds === undefined) throw new Error('The resend response did not include a valid cooldown.')
  return seconds
}
