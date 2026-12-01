import { useEffect, useState, type FormEvent, type ReactNode } from 'react'
import { Button } from '../ui/Button'
import { ErrorState, LoadingState } from '../ui/DataState'
import { FormField } from '../ui/FormField'
import { describedBy, inputClass } from '../ui/formStyles'
import { Modal } from '../ui/Modal'
import { StatusBadge } from '../ui/StatusBadge'
import { useAuth } from '../../contexts/AuthContext'
import { useToast } from '../../contexts/ToastContext'
import { toApiError, type ApiErrorInfo } from '../../services/apiErrors'
import { ROLE_CODES, ROLE_LABELS, roleLabel, toRoleCode } from '../../services/auth/permissions'
import { getAccount, resetAccountPassword, updateAccountEmail, updateAccountRole } from '../../services/accounts/accountService'
import type { Account, RoleCode } from '../../types/employees'
import { PASSWORD_HINT, validateEmail, validatePassword, validatePasswordConfirmation } from '../employees/employeeValidation'

interface AccountModalProps {
  userId: string
  onClose: () => void
  /** Called after any successful account change so the list can reload. */
  onChanged: () => void
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="space-y-3 border-t border-slate-100 pt-4 first:border-t-0 first:pt-0">
      <h3 className="text-sm font-semibold text-slate-900">{title}</h3>
      {children}
    </section>
  )
}

function SectionError({ message }: { message: string }) {
  return message ? (
    <p role="alert" className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800">
      {message}
    </p>
  ) : null
}

/**
 * ADMIN-only account management: view, change email, change role and reset password.
 * Locking/unlocking is done from the account list (PATCH /accounts/{userId}/status).
 */
export function AccountModal({ userId, onClose, onChanged }: AccountModalProps) {
  const { user, refreshCurrentUser } = useAuth()
  const { showSuccess } = useToast()
  const [account, setAccount] = useState<Account | null>(null)
  const [loadError, setLoadError] = useState<ApiErrorInfo | null>(null)
  const [reloadToken, setReloadToken] = useState(0)
  const [pending, setPending] = useState<'email' | 'role' | 'password' | null>(null)

  const [email, setEmail] = useState('')
  const [emailError, setEmailError] = useState('')
  const [role, setRole] = useState<RoleCode>('CASHIER')
  const [roleError, setRoleError] = useState('')
  const [password, setPassword] = useState('')
  const [passwordConfirmation, setPasswordConfirmation] = useState('')
  const [passwordErrors, setPasswordErrors] = useState<{ password?: string; confirmation?: string; form?: string }>({})

  useEffect(() => {
    let isCurrent = true
    getAccount(userId).then(
      (loaded) => {
        if (!isCurrent) return
        setAccount(loaded)
        setLoadError(null)
        setEmail(loaded.email)
        setRole(toRoleCode(loaded.roleCode) ?? 'CASHIER')
      },
      (reason: unknown) => {
        if (isCurrent) setLoadError(toApiError(reason))
      },
    )
    return () => {
      isCurrent = false
    }
  }, [userId, reloadToken])

  const isSelf = Boolean(account && user && account.email.toLowerCase() === user.email.trim().toLowerCase())

  function applyUpdated(updated: Account) {
    setAccount(updated)
    setEmail(updated.email)
    setRole(toRoleCode(updated.roleCode) ?? 'CASHIER')
    onChanged()
  }

  async function submitEmail(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!account) return
    const validation = validateEmail(email)
    setEmailError(validation ?? '')
    if (validation) return
    setPending('email')
    try {
      applyUpdated(await updateAccountEmail(account.userId, email.trim()))
      showSuccess('Đã đổi email đăng nhập.')
      if (isSelf) refreshCurrentUser()
    } catch (reason) {
      setEmailError(toApiError(reason).message)
    } finally {
      setPending(null)
    }
  }

  async function submitRole(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!account) return
    setRoleError('')
    setPending('role')
    try {
      applyUpdated(await updateAccountRole(account.userId, role))
      showSuccess('Đã đổi vai trò tài khoản.')
      if (isSelf) refreshCurrentUser()
    } catch (reason) {
      setRoleError(toApiError(reason).message)
    } finally {
      setPending(null)
    }
  }

  async function submitPassword(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!account) return
    const passwordError = validatePassword(password)
    const confirmationError = passwordError ? undefined : validatePasswordConfirmation(password, passwordConfirmation)
    setPasswordErrors({ password: passwordError, confirmation: confirmationError })
    if (passwordError || confirmationError) return
    setPending('password')
    try {
      await resetAccountPassword(account.userId, password)
      setPassword('')
      setPasswordConfirmation('')
      showSuccess('Đã đặt lại mật khẩu. Hãy gửi mật khẩu mới cho nhân viên qua kênh an toàn.')
    } catch (reason) {
      const apiError = toApiError(reason)
      setPasswordErrors(apiError.field === 'password' ? { password: apiError.message } : { form: apiError.message })
    } finally {
      setPending(null)
    }
  }

  const isBusy = pending !== null
  const currentRole = account ? toRoleCode(account.roleCode) : null

  return (
    <Modal
      title="Tài khoản đăng nhập"
      description={account ? account.fullName ?? 'Nhân viên chưa có họ tên' : undefined}
      onClose={onClose}
      busy={isBusy}
      footer={
        <Button variant="secondary" onClick={onClose} disabled={isBusy}>
          Đóng
        </Button>
      }
    >
      {loadError ? (
        <ErrorState message={loadError.message} onRetry={loadError.status === 403 ? undefined : () => setReloadToken((token) => token + 1)} />
      ) : !account ? (
        <LoadingState label="Đang tải tài khoản..." />
      ) : (
        <div className="space-y-4">
          <Section title="Thông tin tài khoản">
            <dl className="grid grid-cols-3 gap-x-4 gap-y-2 text-sm">
              <dt className="text-slate-500">Email</dt>
              <dd className="col-span-2 break-all font-medium text-slate-900">{account.email}</dd>
              <dt className="text-slate-500">Vai trò</dt>
              <dd className="col-span-2 text-slate-900">{roleLabel(account.roleCode)}</dd>
              <dt className="text-slate-500">Trạng thái</dt>
              <dd className="col-span-2">
                <StatusBadge active={account.isActive} activeLabel="Đang hoạt động" inactiveLabel="Đã khóa" />
              </dd>
            </dl>
            {isSelf && <p className="text-xs text-slate-500">Đây là tài khoản bạn đang đăng nhập.</p>}
          </Section>

          <Section title="Đổi email đăng nhập">
            <form noValidate onSubmit={submitEmail} className="flex flex-wrap items-start gap-3">
              <div className="min-w-0 flex-1">
                <FormField id="account-email" label="Email mới" error={emailError}>
                  <input
                    id="account-email"
                    type="email"
                    inputMode="email"
                    autoComplete="off"
                    maxLength={254}
                    value={email}
                    onChange={(event) => {
                      setEmail(event.target.value)
                      setEmailError('')
                    }}
                    className={inputClass(Boolean(emailError))}
                    {...describedBy('account-email', emailError)}
                  />
                </FormField>
              </div>
              <Button type="submit" className="mt-7" disabled={isBusy || email.trim().toLowerCase() === account.email}>
                {pending === 'email' ? 'Đang lưu...' : 'Lưu email'}
              </Button>
            </form>
          </Section>

          <Section title="Đổi vai trò">
            <form noValidate onSubmit={submitRole} className="space-y-3">
              <div className="flex flex-wrap items-start gap-3">
                <div className="min-w-0 flex-1">
                  <FormField id="account-role" label="Vai trò">
                    <select
                      id="account-role"
                      value={role}
                      onChange={(event) => {
                        setRole(event.target.value as RoleCode)
                        setRoleError('')
                      }}
                      className={inputClass(Boolean(roleError))}
                    >
                      {ROLE_CODES.map((code) => (
                        <option key={code} value={code}>
                          {ROLE_LABELS[code]}
                        </option>
                      ))}
                    </select>
                  </FormField>
                </div>
                <Button type="submit" className="mt-7" disabled={isBusy || role === currentRole}>
                  {pending === 'role' ? 'Đang lưu...' : 'Lưu vai trò'}
                </Button>
              </div>
              {currentRole === 'ADMIN' && role !== 'ADMIN' && (
                <p className="text-xs text-amber-700">
                  Hệ thống không cho hạ quyền ADMIN cuối cùng đang hoạt động.
                  {isSelf && ' Bạn đang đổi vai trò của chính mình; quyền của bạn sẽ thay đổi ngay sau khi lưu.'}
                </p>
              )}
              <SectionError message={roleError} />
            </form>
          </Section>

          <Section title="Đặt lại mật khẩu">
            {isSelf ? (
              <p className="text-sm text-slate-500">Không thể tự đặt lại mật khẩu của chính mình tại đây.</p>
            ) : (
              <form noValidate onSubmit={submitPassword} className="space-y-3">
                <div className="grid gap-3 sm:grid-cols-2">
                  <FormField id="account-new-password" label="Mật khẩu mới" error={passwordErrors.password} hint={PASSWORD_HINT}>
                    <input
                      id="account-new-password"
                      type="password"
                      autoComplete="new-password"
                      maxLength={128}
                      value={password}
                      onChange={(event) => {
                        setPassword(event.target.value)
                        setPasswordErrors({})
                      }}
                      className={inputClass(Boolean(passwordErrors.password))}
                      {...describedBy('account-new-password', passwordErrors.password, PASSWORD_HINT)}
                    />
                  </FormField>
                  <FormField id="account-new-password-confirmation" label="Nhập lại mật khẩu mới" error={passwordErrors.confirmation}>
                    <input
                      id="account-new-password-confirmation"
                      type="password"
                      autoComplete="new-password"
                      maxLength={128}
                      value={passwordConfirmation}
                      onChange={(event) => {
                        setPasswordConfirmation(event.target.value)
                        setPasswordErrors({})
                      }}
                      className={inputClass(Boolean(passwordErrors.confirmation))}
                      {...describedBy('account-new-password-confirmation', passwordErrors.confirmation)}
                    />
                  </FormField>
                </div>
                <SectionError message={passwordErrors.form ?? ''} />
                <div className="flex justify-end">
                  <Button type="submit" variant="danger" disabled={isBusy}>
                    {pending === 'password' ? 'Đang đặt lại...' : 'Đặt lại mật khẩu'}
                  </Button>
                </div>
              </form>
            )}
          </Section>
        </div>
      )}
    </Modal>
  )
}
