import { useState, type FormEvent } from 'react'
import { Button } from '../ui/Button'
import { FormField } from '../ui/FormField'
import { describedBy, inputClass, optionalText } from '../ui/formStyles'
import { Modal } from '../ui/Modal'
import { useToast } from '../../contexts/ToastContext'
import { toApiError } from '../../services/apiErrors'
import { createEmployee, updateEmployee } from '../../services/employees/employeeService'
import type { Employee } from '../../types/employees'
import { validateFullName, validatePhoneNumber } from './employeeValidation'

type Field = 'fullName' | 'phoneNumber'
type Errors = Partial<Record<Field, string>>

interface EmployeeFormModalProps {
  /** null to create a new employee profile. */
  employee: Employee | null
  onClose: () => void
  onSaved: (employee: Employee) => void
}

/**
 * Employee profile form (MANAGER): FullName and PhoneNumber only, for both POST /employees and
 * PUT /employees/{id}. Login accounts are created separately by an ADMIN.
 */
export function EmployeeFormModal({ employee, onClose, onSaved }: EmployeeFormModalProps) {
  const { showSuccess } = useToast()
  const isEdit = employee !== null
  const [values, setValues] = useState<Record<Field, string>>({
    fullName: employee?.fullName ?? '',
    phoneNumber: employee?.phoneNumber ?? '',
  })
  const [errors, setErrors] = useState<Errors>({})
  const [formError, setFormError] = useState('')
  const [isSaving, setIsSaving] = useState(false)

  function setValue(field: Field, value: string) {
    setValues((current) => ({ ...current, [field]: value }))
    setErrors((current) => {
      if (!current[field]) return current
      const next = { ...current }
      delete next[field]
      return next
    })
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const phoneNumber = optionalText(values.phoneNumber)
    const nextErrors: Errors = {}
    const fullNameError = validateFullName(values.fullName)
    const phoneError = validatePhoneNumber(phoneNumber)
    if (fullNameError) nextErrors.fullName = fullNameError
    if (phoneError) nextErrors.phoneNumber = phoneError
    setErrors(nextErrors)
    setFormError('')
    if (Object.keys(nextErrors).length > 0) return

    setIsSaving(true)
    try {
      const profile = { fullName: values.fullName.trim(), phoneNumber }
      const saved = isEdit ? await updateEmployee(employee.employeeId, profile) : await createEmployee(profile)
      showSuccess(isEdit ? 'Đã cập nhật hồ sơ nhân viên.' : 'Đã thêm hồ sơ nhân viên. Quản trị viên sẽ tạo tài khoản đăng nhập nếu cần.')
      onSaved(saved)
    } catch (error) {
      setFormError(toApiError(error).message)
    } finally {
      setIsSaving(false)
    }
  }

  return (
    <Modal
      title={isEdit ? 'Chỉnh sửa nhân viên' : 'Thêm nhân viên'}
      description="Chỉ quản lý hồ sơ nhân viên. Tài khoản đăng nhập do Quản trị viên tạo và quản lý riêng."
      onClose={onClose}
      busy={isSaving}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={isSaving}>
            Hủy
          </Button>
          <Button type="submit" form="employee-form" disabled={isSaving}>
            {isSaving ? 'Đang lưu...' : 'Lưu'}
          </Button>
        </>
      }
    >
      <form id="employee-form" noValidate onSubmit={handleSubmit} className="grid gap-4">
        <FormField id="employee-full-name" label="Họ tên" required error={errors.fullName}>
          <input
            id="employee-full-name"
            type="text"
            autoComplete="off"
            maxLength={150}
            value={values.fullName}
            onChange={(event) => setValue('fullName', event.target.value)}
            className={inputClass(Boolean(errors.fullName))}
            {...describedBy('employee-full-name', errors.fullName)}
          />
        </FormField>
        <FormField id="employee-phone" label="Số điện thoại" error={errors.phoneNumber}>
          <input
            id="employee-phone"
            type="tel"
            inputMode="tel"
            autoComplete="off"
            maxLength={20}
            value={values.phoneNumber}
            onChange={(event) => setValue('phoneNumber', event.target.value)}
            className={inputClass(Boolean(errors.phoneNumber))}
            {...describedBy('employee-phone', errors.phoneNumber)}
          />
        </FormField>
        {formError && (
          <p role="alert" className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800">
            {formError}
          </p>
        )}
      </form>
    </Modal>
  )
}
