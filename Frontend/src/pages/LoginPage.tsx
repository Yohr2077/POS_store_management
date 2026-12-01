import { useState, type FormEvent } from 'react'
import { Navigate, useNavigate } from 'react-router-dom'
import { useAuth } from '../contexts/AuthContext'

type LoginField = 'email' | 'password'
type LoginErrors = Partial<Record<LoginField, string>>

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value)
}

function getErrorResponse(
  error: unknown,
): { status: number; data: unknown } | null {
  if (
    !isRecord(error) ||
    !isRecord(error.response) ||
    typeof error.response.status !== 'number'
  ) {
    return null
  }

  return {
    status: error.response.status,
    data: error.response.data,
  }
}

function getValidationErrors(data: unknown): LoginErrors {
  if (!isRecord(data) || !isRecord(data.errors)) {
    return {}
  }

  const errors: LoginErrors = {}
  for (const [fieldName, messages] of Object.entries(data.errors)) {
    const field = fieldName.toLowerCase()
    if (field !== 'email' && field !== 'password') {
      continue
    }

    const message = Array.isArray(messages)
      ? messages.find((value): value is string => typeof value === 'string')
      : typeof messages === 'string'
        ? messages
        : undefined
    if (message) {
      errors[field] = message
    }
  }

  return errors
}

function BrandMark() {
  return (
    <span className="flex size-11 items-center justify-center rounded-2xl bg-emerald-400 text-emerald-950 shadow-lg shadow-emerald-950/15">
      <svg aria-hidden="true" viewBox="0 0 32 32" className="size-6 fill-none">
        <path
          d="M7.5 12.5h17l-1.4 14h-14l-1.6-14Z"
          stroke="currentColor"
          strokeLinecap="round"
          strokeLinejoin="round"
          strokeWidth="2"
        />
        <path
          d="M12 13V9a4 4 0 0 1 8 0v4"
          stroke="currentColor"
          strokeLinecap="round"
          strokeWidth="2"
        />
        <path
          d="m12.5 20 2.2 2.2 4.8-5"
          stroke="currentColor"
          strokeLinecap="round"
          strokeLinejoin="round"
          strokeWidth="2"
        />
      </svg>
    </span>
  )
}

function LoginPage() {
  const navigate = useNavigate()
  const { isAuthenticated, isLoading, login } = useAuth()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [showPassword, setShowPassword] = useState(false)
  const [errors, setErrors] = useState<LoginErrors>({})
  const [formError, setFormError] = useState('')

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    const nextErrors: LoginErrors = {}
    if (!email.trim()) {
      nextErrors.email = 'Vui lòng nhập email.'
    } else if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim())) {
      nextErrors.email = 'Vui lòng nhập email hợp lệ.'
    }
    if (!password) {
      nextErrors.password = 'Vui lòng nhập mật khẩu.'
    }

    setErrors(nextErrors)
    setFormError('')
    if (Object.keys(nextErrors).length > 0) {
      return
    }

    try {
      await login(email, password)
      navigate('/dashboard', { replace: true })
    } catch (error) {
      const response = getErrorResponse(error)
      if (response?.status === 401) {
        setFormError('Email hoặc mật khẩu không chính xác.')
      } else if (response?.status === 400) {
        const validationErrors = getValidationErrors(response.data)
        setErrors(validationErrors)
        if (Object.keys(validationErrors).length === 0) {
          setFormError('Vui lòng kiểm tra lại thông tin đăng nhập.')
        }
      } else {
        setFormError('Không thể đăng nhập lúc này. Vui lòng thử lại sau.')
      }
    }
  }

  function clearFieldError(field: LoginField) {
    setErrors((currentErrors) => {
      if (!currentErrors[field]) {
        return currentErrors
      }

      const nextErrors = { ...currentErrors }
      delete nextErrors[field]
      return nextErrors
    })
    setFormError('')
  }

  if (isAuthenticated) {
    return <Navigate to="/dashboard" replace />
  }

  return (
    <main className="min-h-screen bg-slate-50 text-slate-900">
      <div className="grid min-h-screen md:grid-cols-[0.9fr_1.1fr] lg:grid-cols-2">
        <section className="relative hidden overflow-hidden bg-[#123b2d] px-10 py-10 text-white md:flex md:flex-col md:justify-between lg:px-14 lg:py-12">
          <div
            aria-hidden="true"
            className="absolute -left-32 -top-32 size-96 rounded-full bg-emerald-400/10 blur-3xl"
          />
          <div
            aria-hidden="true"
            className="absolute -bottom-40 -right-36 size-[28rem] rounded-full bg-lime-300/10 blur-3xl"
          />

          <div className="relative z-10 flex items-center gap-3">
            <BrandMark />
            <span className="text-xl font-bold tracking-tight">BaoMart</span>
          </div>

          <div className="relative z-10 mx-auto w-full max-w-xl py-14">
            <p className="mb-5 text-sm font-semibold uppercase tracking-[0.18em] text-emerald-300">
              Quản lý cửa hàng
            </p>
            <h1 className="max-w-lg text-4xl font-semibold leading-tight tracking-tight lg:text-5xl">
              Vận hành cửa hàng, nhẹ nhàng hơn mỗi ngày.
            </h1>
            <p className="mt-6 max-w-md text-base leading-7 text-emerald-50/75">
              Một không gian quản lý bán hàng và tồn kho dành riêng cho cửa hàng
              của bạn.
            </p>

            <div
              aria-hidden="true"
              className="relative mt-12 h-44 max-w-md rounded-3xl border border-white/10 bg-white/[0.06] p-5 shadow-2xl shadow-black/10"
            >
              <div className="flex h-full items-center gap-5 rounded-2xl border border-white/10 bg-[#0e3025]/70 px-5">
                <div className="flex size-16 shrink-0 items-center justify-center rounded-2xl bg-emerald-300/10 text-emerald-300">
                  <svg viewBox="0 0 48 48" className="size-9 fill-none">
                    <rect
                      x="7"
                      y="9"
                      width="34"
                      height="25"
                      rx="4"
                      stroke="currentColor"
                      strokeWidth="2"
                    />
                    <path
                      d="M17 40h14M24 34v6M13 16h22M13 22h14M13 28h8"
                      stroke="currentColor"
                      strokeLinecap="round"
                      strokeWidth="2"
                    />
                  </svg>
                </div>
                <div className="flex-1 space-y-3">
                  <div className="h-2 w-28 rounded-full bg-white/20" />
                  <div className="h-2 w-full rounded-full bg-white/10" />
                  <div className="h-2 w-4/5 rounded-full bg-white/10" />
                  <div className="h-2 w-2/3 rounded-full bg-emerald-300/35" />
                </div>
              </div>
              <span className="absolute -right-3 -top-3 size-6 rounded-lg border border-emerald-200/20 bg-emerald-300/20" />
            </div>
          </div>

          <p className="relative z-10 text-sm text-emerald-50/50">
            BaoMart · Hệ thống quản lý bán hàng
          </p>
        </section>

        <section className="flex min-h-screen flex-col justify-center px-5 py-10 sm:px-8 md:px-10 lg:px-16">
          <div className="mx-auto w-full max-w-md">
            <div className="mb-10 flex items-center gap-3 md:hidden">
              <BrandMark />
              <span className="text-xl font-bold tracking-tight text-slate-900">
                BaoMart
              </span>
            </div>

            <div className="mb-8">
              <p className="mb-3 text-sm font-semibold text-emerald-700">
                Chào mừng bạn quay lại
              </p>
              <h2 className="text-3xl font-semibold tracking-tight text-slate-950 sm:text-4xl">
                Đăng nhập
              </h2>
              <p className="mt-3 text-sm leading-6 text-slate-500">
                Nhập thông tin tài khoản để tiếp tục sử dụng BaoMart.
              </p>
            </div>

            <form
              noValidate
              onSubmit={handleSubmit}
              className="space-y-5"
              aria-busy={isLoading}
            >
              <div>
                <label
                  htmlFor="email"
                  className="mb-2 block text-sm font-medium text-slate-700"
                >
                  Email
                </label>
                <input
                  id="email"
                  name="email"
                  type="email"
                  autoComplete="email"
                  required
                  value={email}
                  onChange={(event) => {
                    setEmail(event.target.value)
                    clearFieldError('email')
                  }}
                  aria-invalid={Boolean(errors.email)}
                  aria-describedby={errors.email ? 'email-error' : undefined}
                  className={`h-12 w-full rounded-xl border bg-white px-4 text-sm text-slate-900 outline-none transition placeholder:text-slate-400 focus:ring-4 ${
                    errors.email
                      ? 'border-rose-400 focus:border-rose-500 focus:ring-rose-100'
                      : 'border-slate-200 focus:border-emerald-600 focus:ring-emerald-100'
                  }`}
                  placeholder="Nhập email"
                />
                {errors.email && (
                  <p
                    id="email-error"
                    role="alert"
                    className="mt-2 text-sm text-rose-700"
                  >
                    {errors.email}
                  </p>
                )}
              </div>

              <div>
                <label
                  htmlFor="password"
                  className="mb-2 block text-sm font-medium text-slate-700"
                >
                  Mật khẩu
                </label>
                <div className="relative">
                  <input
                    id="password"
                    name="password"
                    type={showPassword ? 'text' : 'password'}
                    autoComplete="current-password"
                    required
                    value={password}
                    onChange={(event) => {
                      setPassword(event.target.value)
                      clearFieldError('password')
                    }}
                    aria-invalid={Boolean(errors.password)}
                    aria-describedby={
                      errors.password ? 'password-error' : undefined
                    }
                    className={`h-12 w-full rounded-xl border bg-white py-3 pl-4 pr-12 text-sm text-slate-900 outline-none transition placeholder:text-slate-400 focus:ring-4 ${
                      errors.password
                        ? 'border-rose-400 focus:border-rose-500 focus:ring-rose-100'
                        : 'border-slate-200 focus:border-emerald-600 focus:ring-emerald-100'
                    }`}
                    placeholder="Nhập mật khẩu"
                  />
                  <button
                    type="button"
                    onClick={() => setShowPassword((isVisible) => !isVisible)}
                    aria-label={showPassword ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}
                    aria-pressed={showPassword}
                    className="absolute inset-y-0 right-0 flex w-12 items-center justify-center rounded-r-xl text-slate-500 transition hover:text-slate-800 focus-visible:outline-2 focus-visible:outline-offset-[-4px] focus-visible:outline-emerald-700"
                  >
                    {showPassword ? (
                      <svg
                        aria-hidden="true"
                        viewBox="0 0 24 24"
                        className="size-5 fill-none"
                      >
                        <path
                          d="m3 3 18 18M10.6 10.6a2 2 0 0 0 2.8 2.8M9.9 5.2A10.8 10.8 0 0 1 12 5c5.5 0 9 7 9 7a15 15 0 0 1-3.1 3.8M6.2 6.2C3.9 7.8 3 12 3 12s3.5 7 9 7c1.2 0 2.3-.3 3.3-.8"
                          stroke="currentColor"
                          strokeLinecap="round"
                          strokeLinejoin="round"
                          strokeWidth="1.7"
                        />
                      </svg>
                    ) : (
                      <svg
                        aria-hidden="true"
                        viewBox="0 0 24 24"
                        className="size-5 fill-none"
                      >
                        <path
                          d="M3 12s3.3-7 9-7 9 7 9 7-3.3 7-9 7-9-7-9-7Z"
                          stroke="currentColor"
                          strokeLinejoin="round"
                          strokeWidth="1.7"
                        />
                        <circle
                          cx="12"
                          cy="12"
                          r="2.5"
                          stroke="currentColor"
                          strokeWidth="1.7"
                        />
                      </svg>
                    )}
                  </button>
                </div>
                {errors.password && (
                  <p
                    id="password-error"
                    role="alert"
                    className="mt-2 text-sm text-rose-700"
                  >
                    {errors.password}
                  </p>
                )}
              </div>

              <button
                type="submit"
                disabled={isLoading}
                className="flex h-12 w-full items-center justify-center rounded-xl bg-emerald-700 px-4 text-sm font-semibold text-white shadow-sm transition hover:bg-emerald-800 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-emerald-700 active:bg-emerald-900 disabled:cursor-not-allowed disabled:opacity-60"
              >
                {isLoading ? 'Đang đăng nhập...' : 'Đăng nhập'}
              </button>

              {formError && (
                <p
                  role="alert"
                  className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm leading-5 text-rose-800"
                >
                  {formError}
                </p>
              )}
            </form>

            <p className="mt-6 text-center text-xs leading-5 text-slate-400">
              Đăng nhập dành cho nhân viên BaoMart.
            </p>
          </div>

          <p className="mt-12 text-center text-xs text-slate-400">
            © BaoMart
          </p>
        </section>
      </div>
    </main>
  )
}

export default LoginPage
