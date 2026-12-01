import { useEffect, useState, type FormEvent } from 'react'
import { Button } from '../ui/Button'
import { FormField } from '../ui/FormField'
import { describedBy, inputClass } from '../ui/formStyles'
import { Modal } from '../ui/Modal'
import { useToast } from '../../contexts/ToastContext'
import { toApiError } from '../../services/apiErrors'
import { AVAILABLE_EMPLOYEES_PAGE_SIZE, createAccount, listAvailableEmployees } from '../../services/accounts/accountService'
import { ROLE_CODES, ROLE_LABELS } from '../../services/auth/permissions'
import type { Account, AvailableEmployee, RoleCode } from '../../types/employees'
import { PASSWORD_HINT, validateEmail, validatePassword, validatePasswordConfirmation } from '../employees/employeeValidation'

type Field = 'employeeId' | 'email' | 'password' | 'passwordConfirmation' | 'roleCode'
type Errors = Partial<Record<Field, string>>

/** Employees for the picker: still loading, loaded, or failed with a message. */
type EmployeeOptions =
  | { status: 'loading' }
  | { status: 'loaded'; items: AvailableEmployee[]; totalItems: number }
  | { status: 'error'; message: string }

interface CreateAccountModalProps {
  onClose: () => void
  onCreated: (account: Account) => void
  /** Called when the Backend reports the employee already has an account, so the list refreshes. */
  onEmployeeConflict: () => void
}

function employeeOptionLabel(employee: AvailableEmployee): string {
  return `${employee.fullName ?? 'Chưa có họ tên'} — ${employee.phoneNumber ?? 'Chưa có số điện thoại'}`
}

/**
 * POST /accounts: creates a login account for an existing, active Employee without an account.
 * The Employee is picked from GET /accounts/available-employees (ADMIN only; the first 100 for the
 * MVP). The list is only a convenience: the Backend re-checks that the Employee exists, is active
 * and has no account, and a stale choice comes back as a field error and reloads the list.
 */
export function CreateAccountModal({ onClose, onCreated, onEmployeeConflict }: CreateAccountModalProps) {
  const { showSuccess } = useToast()
  const [values, setValues] = useState<Record<Field, string>>({
    employeeId: '',
    email: '',
    password: '',
    passwordConfirmation: '',
    roleCode: 'CASHIER',
  })
  const [errors, setErrors] = useState<Errors>({})
  const [formError, setFormError] = useState('')
  const [isSaving, setIsSaving] = useState(false)
  // Same approach as usePagedList: each reload token starts one request; loading is derived from
  // whether the latest request has completed, and superseded or post-close responses are ignored.
  const [reloadToken, setReloadToken] = useState(0)
  const [completed, setCompleted] = useState<{ token: number; options: Exclude<EmployeeOptions, { status: 'loading' }> } | null>(null)

  useEffect(() => {
    let isCurrent = true
    listAvailableEmployees({ page: 1, pageSize: AVAILABLE_EMPLOYEES_PAGE_SIZE }).then(
      (page) => {
        if (isCurrent) setCompleted({ token: reloadToken, options: { status: 'loaded', items: page.items, totalItems: page.totalItems } })
      },
      (reason: unknown) => {
        if (isCurrent) setCompleted({ token: reloadToken, options: { status: 'error', message: toApiError(reason).message } })
      },
    )
    return () => {
      isCurrent = false
    }
  }, [reloadToken])

  const options: EmployeeOptions = completed?.token === reloadToken ? completed.options : { status: 'loading' }

  /** Retry, or refresh after the Backend rejected the chosen employee. */
  function reloadEmployees() {
    setReloadToken((token) => token + 1)
  }

  function setValue(field: Field, value: string) {
    setValues((current) => ({ ...current, [field]: value }))
    setErrors((current) => {
      if (!current[field]) return current
      const next = { ...current }
      delete next[field]
      return next
    })
  }

  function validate(): Errors {
    const next: Errors = {}
    if (!values.employeeId) next.employeeId = 'Vui lòng chọn nhân viên.'
    const emailError = validateEmail(values.email)
    if (emailError) next.email = emailError
    const passwordError = validatePassword(values.password)
    if (passwordError) next.password = passwordError
    else {
      const confirmationError = validatePasswordConfirmation(values.password, values.passwordConfirmation)
      if (confirmationError) next.passwordConfirmation = confirmationError
    }
    if (!ROLE_CODES.includes(values.roleCode as RoleCode)) next.roleCode = 'Vui lòng chọn vai trò.'
    return next
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const nextErrors = validate()
    setErrors(nextErrors)
    setFormError('')
    if (Object.keys(nextErrors).length > 0) return

    setIsSaving(true)
    try {
      const created = await createAccount({
        employeeId: values.employeeId,
        email: values.email.trim(),
        password: values.password,
        roleCode: values.roleCode as RoleCode,
      })
      setValues((current) => ({ ...current, password: '', passwordConfirmation: '' }))
      showSuccess('Đã tạo tài khoản đăng nhập cho nhân viên.')
      onCreated(created)
    } catch (error) {
      const apiError = toApiError(error)
      if (apiError.field === 'employeeId') {
        // The chosen employee is no longer available (locked, linked meanwhile or removed):
        // clear the choice and offer the current list.
        setValues((current) => ({ ...current, employeeId: '' }))
        setErrors({ employeeId: apiError.message })
        reloadEmployees()
        if (apiError.status === 409) onEmployeeConflict()
      } else if (apiError.field === 'email' || apiError.field === 'password' || apiError.field === 'roleCode') {
        setErrors({ [apiError.field]: apiError.message })
      } else {
        setFormError(apiError.message)
      }
    } finally {
      setIsSaving(false)
    }
  }

  function textInput(field: Field, id: string, maxLength: number, extra: { type?: string; inputMode?: 'email'; autoComplete?: string; hint?: string } = {}) {
    return (
      <input
        id={id}
        type={extra.type ?? 'text'}
        inputMode={extra.inputMode}
        autoComplete={extra.autoComplete ?? 'off'}
        maxLength={maxLength}
        value={values[field]}
        onChange={(event) => setValue(field, event.target.value)}
        className={inputClass(Boolean(errors[field]))}
        {...describedBy(id, errors[field], extra.hint)}
      />
    )
  }

  const hasEmployees = options.status === 'loaded' && options.items.length > 0
  const employeeHint =
    options.status === 'loaded' && options.totalItems > options.items.length
      ? `Đang hiển thị ${options.items.length}/${options.totalItems} nhân viên đầu tiên theo họ tên.`
      : 'Chỉ gồm hồ sơ nhân viên đang hoạt động và chưa có tài khoản.'

  function employeePicker() {
    if (options.status === 'error') {
      return (
        <div role="alert" className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800">
          <span>Không tải được danh sách nhân viên. {options.message}</span>
          <Button variant="secondary" size="sm" onClick={reloadEmployees}>
            Thử lại
          </Button>
        </div>
      )
    }
    if (options.status === 'loaded' && options.items.length === 0) {
      return (
        <p role="status" className="rounded-xl border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-800">
          Không có nhân viên phù hợp. Tất cả hồ sơ đang hoạt động đã có tài khoản; Quản lý cần thêm hồ sơ nhân viên mới.
        </p>
      )
    }
    return (
      <select
        id="account-employee-id"
        value={values.employeeId}
        disabled={options.status === 'loading' || isSaving}
        onChange={(event) => setValue('employeeId', event.target.value)}
        className={inputClass(Boolean(errors.employeeId))}
        {...describedBy('account-employee-id', errors.employeeId, employeeHint)}
      >
        <option value="">{options.status === 'loading' ? 'Đang tải danh sách nhân viên...' : 'Chọn nhân viên'}</option>
        {options.status === 'loaded' &&
          options.items.map((employee) => (
            <option key={employee.employeeId} value={employee.employeeId}>
              {employeeOptionLabel(employee)}
            </option>
          ))}
      </select>
    )
  }

  return (
    <Modal
      title="Tạo tài khoản"
      description="Tài khoản luôn gắn với một hồ sơ nhân viên đang hoạt động và chưa có tài khoản."
      onClose={onClose}
      busy={isSaving}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={isSaving}>
            Hủy
          </Button>
          <Button type="submit" form="create-account-form" disabled={isSaving || !hasEmployees}>
            {isSaving ? 'Đang tạo...' : 'Tạo tài khoản'}
          </Button>
        </>
      }
    >
      <form id="create-account-form" noValidate onSubmit={handleSubmit} className="grid gap-4 sm:grid-cols-2">
        <div className="sm:col-span-2">
          <FormField
            id="account-employee-id"
            label="Nhân viên"
            required
            error={errors.employeeId}
            hint={options.status === 'error' || (options.status === 'loaded' && !hasEmployees) ? undefined : employeeHint}
          >
            {employeePicker()}
          </FormField>
        </div>
        <div className="sm:col-span-2">
          <FormField id="account-create-email" label="Email đăng nhập" required error={errors.email}>
            {textInput('email', 'account-create-email', 254, { type: 'email', inputMode: 'email' })}
          </FormField>
        </div>
        <FormField id="account-create-password" label="Mật khẩu" required error={errors.password} hint={PASSWORD_HINT}>
          {textInput('password', 'account-create-password', 128, { type: 'password', autoComplete: 'new-password', hint: PASSWORD_HINT })}
        </FormField>
        <FormField id="account-create-password-confirmation" label="Nhập lại mật khẩu" required error={errors.passwordConfirmation}>
          {textInput('passwordConfirmation', 'account-create-password-confirmation', 128, { type: 'password', autoComplete: 'new-password' })}
        </FormField>
        <FormField id="account-create-role" label="Vai trò" required error={errors.roleCode}>
          <select
            id="account-create-role"
            value={values.roleCode}
            onChange={(event) => setValue('roleCode', event.target.value)}
            className={inputClass(Boolean(errors.roleCode))}
            {...describedBy('account-create-role', errors.roleCode)}
          >
            {ROLE_CODES.map((role) => (
              <option key={role} value={role}>
                {ROLE_LABELS[role]}
              </option>
            ))}
          </select>
        </FormField>
        {formError && (
          <p role="alert" className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800 sm:col-span-2">
            {formError}
          </p>
        )}
      </form>
    </Modal>
  )
}
