import { useEffect } from 'react'
import type { InputHTMLAttributes, ReactNode } from 'react'
import type { UseFormRegisterReturn } from 'react-hook-form'
import { Link } from 'react-router-dom'

type FieldProps = InputHTMLAttributes<HTMLInputElement> & {
  label: string
  registration: UseFormRegisterReturn
  error?: string
}

export function Field({ label, registration, error, id, 'aria-describedby': describedBy, ...input }: FieldProps) {
  const errorId = `${id}-error`
  const description = [describedBy, error ? errorId : undefined].filter(Boolean).join(' ') || undefined

  return (
    <label className={`field${error ? ' field-invalid' : ''}`} htmlFor={id}>
      <span>{label}</span>
      <input {...input} {...registration} id={id} aria-invalid={error ? true : undefined} aria-describedby={description} />
      {error && <span className="field-error" id={errorId}>{error}</span>}
    </label>
  )
}

export function Page({ title, pageTitle = title, children }: { title: string; pageTitle?: string; children: ReactNode }) {
  useEffect(() => {
    document.title = `ShopZA – ${pageTitle}`
  }, [pageTitle])

  return (
    <>
      <div className="breadcrumbs"><Link to="/">Home</Link> › {title}</div>
      <div className="auth-page">{children}</div>
    </>
  )
}
