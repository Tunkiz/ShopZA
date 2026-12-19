export class ApiError extends Error {
  readonly status: number

  constructor(status: number) {
    super(`Request failed with status ${status}`)
    this.status = status
  }
}

type Registration = {
  firstName: string; lastName: string; email: string; phoneNumber: string; password: string;
  accepted: boolean; termsUrl: string; termsVersion: string; privacyUrl: string; privacyVersion: string;
  consentText: string; consentVersion: string;
}
type RequestData = { email: string; password: string } | { email: string } |
  { userId: string; token: string; password: string } | { userId: string; token: string } | Registration |
  { code: string } | { password: string }

export async function post(path: string, data?: RequestData, expectedStatus: number | number[] = 204) {
  return write(`/api/v1/vendors/auth/${path}`, data, expectedStatus)
}

export async function postRegistration(path: string, data: RequestData, expectedStatus: number) {
  return write(`/api/v1/vendors/registration${path ? `/${path}` : ''}`, data, expectedStatus)
}

async function write(path: string, data: RequestData | undefined, expectedStatus: number | number[]) {
  const csrfResponse = await fetch('/api/v1/vendors/auth/antiforgery', { credentials: 'same-origin', cache: 'no-store' })
  if (!csrfResponse.ok) throw new ApiError(csrfResponse.status)
  const csrf: unknown = await csrfResponse.json()
  if (typeof csrf !== 'object' || csrf === null || !('token' in csrf) || typeof csrf.token !== 'string' || !csrf.token)
    throw new Error('Invalid antiforgery response')
  const response = await fetch(path, {
    method: 'POST',
    credentials: 'same-origin',
    headers: { ...(data ? { 'Content-Type': 'application/json' } : {}), 'X-CSRF-TOKEN': csrf.token },
    body: data ? JSON.stringify(data) : undefined,
  })
  if (!(Array.isArray(expectedStatus) ? expectedStatus : [expectedStatus]).includes(response.status))
    throw new ApiError(response.status)
  return response
}
