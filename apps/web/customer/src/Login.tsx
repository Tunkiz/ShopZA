import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useForm } from 'react-hook-form'
import { Link, useNavigate } from 'react-router-dom'
import { Field, Page } from './AuthForm'
import { ApiError, customerDevicesQueryKey, customerProfileQueryKey, customerSessionQueryKey, loginCustomer, loginSchema } from './identity-api'
import type { Login } from './identity-api'

export function LoginPage() {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const { register, handleSubmit, reset, formState: { errors } } = useForm<Login>({
    resolver: zodResolver(loginSchema),
  })
  const mutation = useMutation({ mutationFn: loginCustomer, retry: false, gcTime: 0 })

  function submit(values: Login) {
    mutation.mutate(values, {
      onSuccess: async () => {
        await queryClient.cancelQueries({ queryKey: customerSessionQueryKey })
        await queryClient.cancelQueries({ queryKey: customerProfileQueryKey })
        await queryClient.cancelQueries({ queryKey: customerDevicesQueryKey })
        queryClient.removeQueries({ queryKey: customerProfileQueryKey })
        queryClient.removeQueries({ queryKey: customerDevicesQueryKey })
        queryClient.setQueryData(customerSessionQueryKey, true)
        reset()
        mutation.reset()
        navigate('/', { replace: true })
      },
    })
  }

  return (
    <Page title="Sign in">
      <h1 tabIndex={-1} autoFocus>Sign in to your account</h1>
      <div className="panel">
        <p className="muted form-intro">Sign in to your ShopZA customer account.</p>
        <form onSubmit={handleSubmit(submit)} noValidate>
          <Field label="Email address" id="email" type="email" autoComplete="email" maxLength={256} required registration={register('email')} error={errors.email?.message} />
          <Field label="Password" id="password" type="password" autoComplete="current-password" maxLength={128} required registration={register('password')} error={errors.password?.message} />
          {mutation.isError && <p className="form-error" role="alert">{
            mutation.error instanceof ApiError && mutation.error.status === 429
              ? 'Too many requests. Please try again later.'
              : 'We could not sign you in. Check your details and try again.'
          }</p>}
          <button className="button block" type="submit" disabled={mutation.isPending}>
            {mutation.isPending ? 'Signing in…' : 'Sign in'}
          </button>
          {mutation.isPending && <p className="muted form-status" role="status">Signing you in…</p>}
        </form>
        <p className="muted resend-link"><Link to="/forgot-password">Forgot password?</Link></p>
        <p className="muted login-register">New to ShopZA? <Link to="/register">Create an account</Link></p>
      </div>
    </Page>
  )
}
