import { useState, type FormEvent } from 'react'
import { Button } from '../ui/Button'
import { FormField } from '../ui/FormField'
import { describedBy, inputClass, optionalText } from '../ui/formStyles'
import { Modal } from '../ui/Modal'
import { useToast } from '../../contexts/ToastContext'
import { toApiError } from '../../services/apiErrors'
import { createSupplier, updateSupplier } from '../../services/catalog/supplierService'
import type { Supplier, SupplierInput } from '../../types/catalog'

type Field = 'name' | 'contactName' | 'phoneNumber' | 'email' | 'address'
type Errors = Partial<Record<Field, string>>

interface SupplierFormModalProps {
  /** null to create a new supplier. */
  supplier: Supplier | null
  onClose: () => void
  onSaved: (supplier: Supplier) => void
}

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
const PHONE_PATTERN = /^[0-9+().\s-]{6,20}$/

export function SupplierFormModal({ supplier, onClose, onSaved }: SupplierFormModalProps) {
  const { showSuccess } = useToast()
  const [values, setValues] = useState<Record<Field, string>>({
    name: supplier?.name ?? '',
    contactName: supplier?.contactName ?? '',
    phoneNumber: supplier?.phoneNumber ?? '',
    email: supplier?.email ?? '',
    address: supplier?.address ?? '',
  })
  const [errors, setErrors] = useState<Errors>({})
  const [formError, setFormError] = useState('')
  const [isSaving, setIsSaving] = useState(false)
  const isEdit = supplier !== null

  function setValue(field: Field, value: string) {
    setValues((current) => ({ ...current, [field]: value }))
    setErrors((current) => {
      if (!current[field]) {
        return current
      }
      const next = { ...current }
      delete next[field]
      return next
    })
  }

  function validate(): { errors: Errors; input: SupplierInput } {
    const input: SupplierInput = {
      name: values.name.trim(),
      contactName: optionalText(values.contactName),
      phoneNumber: optionalText(values.phoneNumber),
      email: optionalText(values.email),
      address: optionalText(values.address),
    }
    const next: Errors = {}
    if (!input.name) next.name = 'Vui lòng nhập tên nhà cung cấp.'
    else if (input.name.length > 150) next.name = 'Tên nhà cung cấp tối đa 150 ký tự.'
    if (input.contactName && input.contactName.length > 150) next.contactName = 'Tên người liên hệ tối đa 150 ký tự.'
    if (input.phoneNumber && !PHONE_PATTERN.test(input.phoneNumber)) {
      next.phoneNumber = 'Số điện thoại gồm 6–20 ký tự: chữ số, khoảng trắng, + - ( ) .'
    }
    if (input.email && (input.email.length > 254 || !EMAIL_PATTERN.test(input.email))) {
      next.email = 'Email không hợp lệ.'
    }
    if (input.address && input.address.length > 300) next.address = 'Địa chỉ tối đa 300 ký tự.'
    return { errors: next, input }
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const { errors: nextErrors, input } = validate()
    setErrors(nextErrors)
    setFormError('')
    if (Object.keys(nextErrors).length > 0) {
      return
    }

    setIsSaving(true)
    try {
      const saved = isEdit ? await updateSupplier(supplier.supplierId, input) : await createSupplier(input)
      showSuccess(isEdit ? 'Đã cập nhật nhà cung cấp.' : 'Đã thêm nhà cung cấp.')
      onSaved(saved)
    } catch (error) {
      const apiError = toApiError(error)
      if (apiError.field === 'name') {
        setErrors({ name: apiError.message })
      } else {
        setFormError(apiError.message)
      }
    } finally {
      setIsSaving(false)
    }
  }

  function textInput(field: Field, id: string, maxLength: number, extra: { type?: string; inputMode?: 'tel' | 'email' } = {}) {
    return (
      <input
        id={id}
        type={extra.type ?? 'text'}
        inputMode={extra.inputMode}
        value={values[field]}
        maxLength={maxLength}
        onChange={(event) => setValue(field, event.target.value)}
        className={inputClass(Boolean(errors[field]))}
        {...describedBy(id, errors[field])}
      />
    )
  }

  return (
    <Modal
      title={isEdit ? 'Chỉnh sửa nhà cung cấp' : 'Thêm nhà cung cấp'}
      onClose={onClose}
      busy={isSaving}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={isSaving}>
            Hủy
          </Button>
          <Button type="submit" form="supplier-form" disabled={isSaving}>
            {isSaving ? 'Đang lưu...' : 'Lưu'}
          </Button>
        </>
      }
    >
      <form id="supplier-form" noValidate onSubmit={handleSubmit} className="grid gap-4 sm:grid-cols-2">
        <div className="sm:col-span-2">
          <FormField id="supplier-name" label="Tên nhà cung cấp" required error={errors.name}>
            {textInput('name', 'supplier-name', 150)}
          </FormField>
        </div>
        <FormField id="supplier-contact" label="Người liên hệ" error={errors.contactName}>
          {textInput('contactName', 'supplier-contact', 150)}
        </FormField>
        <FormField id="supplier-phone" label="Số điện thoại" error={errors.phoneNumber}>
          {textInput('phoneNumber', 'supplier-phone', 20, { type: 'tel', inputMode: 'tel' })}
        </FormField>
        <div className="sm:col-span-2">
          <FormField id="supplier-email" label="Email" error={errors.email}>
            {textInput('email', 'supplier-email', 254, { type: 'email', inputMode: 'email' })}
          </FormField>
        </div>
        <div className="sm:col-span-2">
          <FormField id="supplier-address" label="Địa chỉ" error={errors.address}>
            {textInput('address', 'supplier-address', 300)}
          </FormField>
        </div>
        {formError && (
          <p role="alert" className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800 sm:col-span-2">
            {formError}
          </p>
        )}
      </form>
    </Modal>
  )
}
