import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { useForm } from 'react-hook-form'
import { AdminApiError, adminSessionQueryKey, adminUsersQueryKey, beginAdminSignIn, codeSchema, credentialsSchema, verifyAdminSignIn } from './identity-api'
import type { Code, Credentials } from './identity-api'

function message(error: Error, twoStep: boolean): string {
  if (error instanceof AdminApiError && error.status === 429) return 'Too many requests. Please try again later.'
  if (error instanceof AdminApiError && error.status === 503) return 'Administrator sign-in is unavailable. Please try again later.'
  if (error instanceof AdminApiError && error.status === 401) {
    return twoStep ? 'The code is invalid or expired. Please try again.' : 'Invalid email or password.'
  }
  return 'We could not sign you in. Please try again.'
}

export function SignIn() {
  const [twoStep, setTwoStep] = useState(false)
  const heading = useRef<HTMLHeadingElement>(null)
  const queryClient = useQueryClient()
  const credentials = useForm<Credentials>({ resolver: zodResolver(credentialsSchema) })
  const code = useForm<Code>({ resolver: zodResolver(codeSchema) })
  const login = useMutation({ mutationFn: beginAdminSignIn, retry: false, gcTime: 0 })
  const verify = useMutation({ mutationFn: verifyAdminSignIn, retry: false, gcTime: 0 })

  useEffect(() => { document.title = 'Sign in · ShopZA Admin' }, [])
  useEffect(() => { heading.current?.focus() }, [twoStep])

  function submitCredentials(values: Credentials) {
    login.mutate(values, {
      onSuccess: () => { credentials.reset(); login.reset(); setTwoStep(true) },
    })
  }

  function submitCode(values: Code) {
    verify.mutate(values, {
      onSuccess: async () => {
        await queryClient.cancelQueries({ queryKey: adminSessionQueryKey })
        await queryClient.cancelQueries({ queryKey: adminUsersQueryKey })
        await queryClient.cancelQueries({ queryKey: ['admin-orders'] })
        await queryClient.cancelQueries({ queryKey: ['admin-order'] })
        queryClient.removeQueries({ queryKey: adminUsersQueryKey })
        queryClient.removeQueries({ queryKey: ['admin-orders'] })
        queryClient.removeQueries({ queryKey: ['admin-order'] })
        queryClient.setQueryData(adminSessionQueryKey, true)
        code.reset()
        verify.reset()
      },
    })
  }

  return (
    <div className="login">
      <div className="login-card">
        <div className="login-logo">Shop<b>ZA</b><span className="envtag">ADMIN</span></div>
        {twoStep ? <>
          <h1 ref={heading} tabIndex={-1}>Two-step sign-in</h1>
          <p className="login-intro">Enter a 6-digit authenticator code or an unused recovery code.</p>
          <form key="mfa" onSubmit={code.handleSubmit(submitCode)} noValidate>
            <label className="login-field" htmlFor="code"><span>Authenticator or recovery code</span>
              <input id="code" className="login-code" autoComplete="one-time-code" maxLength={26} placeholder="6-digit code or recovery code"
                aria-invalid={!!code.formState.errors.code} aria-describedby={code.formState.errors.code ? 'code-error' : undefined} {...code.register('code')} />
              {code.formState.errors.code && <em id="code-error">{code.formState.errors.code.message}</em>}
            </label>
            {verify.isError && <p className="login-error" role="alert">{message(verify.error, true)}</p>}
            <button className="login-button" disabled={verify.isPending}>{verify.isPending ? 'Verifying…' : 'Verify and sign in'}</button>
          </form>
          <p className="login-back"><button type="button" onClick={() => { code.reset(); verify.reset(); setTwoStep(false) }} disabled={verify.isPending}>Back</button></p>
        </> : <>
          <h1 ref={heading} tabIndex={-1}>Admin sign-in</h1>
          <p className="login-intro">For ShopZA staff only. All activity is logged.</p>
          <form key="credentials" onSubmit={credentials.handleSubmit(submitCredentials)} noValidate>
            <label className="login-field" htmlFor="email"><span>Email</span>
              <input id="email" type="email" autoComplete="username" placeholder="you@shopza.example" maxLength={256}
                aria-invalid={!!credentials.formState.errors.email} aria-describedby={credentials.formState.errors.email ? 'email-error' : undefined} {...credentials.register('email')} />
              {credentials.formState.errors.email && <em id="email-error">{credentials.formState.errors.email.message}</em>}
            </label>
            <label className="login-field" htmlFor="password"><span>Password</span>
              <input id="password" type="password" autoComplete="current-password" placeholder="Password" maxLength={128}
                aria-invalid={!!credentials.formState.errors.password} aria-describedby={credentials.formState.errors.password ? 'password-error' : undefined} {...credentials.register('password')} />
              {credentials.formState.errors.password && <em id="password-error">{credentials.formState.errors.password.message}</em>}
            </label>
            {login.isError && <p className="login-error" role="alert">{message(login.error, false)}</p>}
            <button className="login-button" disabled={login.isPending}>{login.isPending ? 'Signing in…' : 'Continue'}</button>
          </form>
          <p className="login-recovery">Password recovery is not available yet.</p>
        </>}
      </div>
    </div>
  )
}
