import { useState, type FormEvent } from 'react'
import { Button } from '../ui/Button'
import { FormField } from '../ui/FormField'
import { describedBy, inputClass, optionalText } from '../ui/formStyles'
import { Modal } from '../ui/Modal'
import { useToast } from '../../contexts/ToastContext'
import { toApiError } from '../../services/apiErrors'
import { createCategory, updateCategory } from '../../services/catalog/categoryService'
import type { Category } from '../../types/catalog'

type Field = 'name' | 'description' | 'requiresExpiryDate'
type Errors = Partial<Record<Field, string>>

interface CategoryFormModalProps {
  /** null to create a new category. */
  category: Category | null
  onClose: () => void
  onSaved: (category: Category) => void
}

export function CategoryFormModal({ category, onClose, onSaved }: CategoryFormModalProps) {
  const { showSuccess, showError } = useToast()
  const [name, setName] = useState(category?.name ?? '')
  const [description, setDescription] = useState(category?.description ?? '')
  const [requiresExpiryDate, setRequiresExpiryDate] = useState(category?.requiresExpiryDate ?? false)
  const [errors, setErrors] = useState<Errors>({})
  const [formError, setFormError] = useState('')
  const [isSaving, setIsSaving] = useState(false)
  const isEdit = category !== null

  function validate(): Errors {
    const next: Errors = {}
    if (!name.trim()) {
      next.name = 'Vui lòng nhập tên danh mục.'
    } else if (name.trim().length > 100) {
      next.name = 'Tên danh mục tối đa 100 ký tự.'
    }
    if (description.trim().length > 500) {
      next.description = 'Mô tả tối đa 500 ký tự.'
    }
    return next
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const nextErrors = validate()
    setErrors(nextErrors)
    setFormError('')
    if (Object.keys(nextErrors).length > 0) {
      return
    }

    const payload = { name: name.trim(), description: optionalText(description) }
    setIsSaving(true)
    try {
      if (isEdit) {
        const saved = await updateCategory(category.categoryId, { ...payload, requiresExpiryDate })
        showSuccess('Đã cập nhật danh mục.')
        onSaved(saved)
        return
      }

      // The create API always starts with RequiresExpiryDate = false; the flag can only be
      // set through update. A brand-new category has no stock, so the update is allowed.
      let saved = await createCategory(payload)
      if (requiresExpiryDate) {
        try {
          saved = await updateCategory(saved.categoryId, { ...payload, requiresExpiryDate: true })
        } catch (error) {
          showError(
            `Đã tạo danh mục nhưng chưa bật yêu cầu hạn sử dụng. ${toApiError(error).message}`,
          )
          onSaved(saved)
          return
        }
      }
      showSuccess('Đã thêm danh mục.')
      onSaved(saved)
    } catch (error) {
      const apiError = toApiError(error)
      if (apiError.field === 'name' || apiError.field === 'requiresExpiryDate') {
        setErrors({ [apiError.field]: apiError.message })
      } else {
        setFormError(apiError.message)
      }
    } finally {
      setIsSaving(false)
    }
  }

  return (
    <Modal
      title={isEdit ? 'Chỉnh sửa danh mục' : 'Thêm danh mục'}
      onClose={onClose}
      busy={isSaving}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={isSaving}>
            Hủy
          </Button>
          <Button type="submit" form="category-form" disabled={isSaving}>
            {isSaving ? 'Đang lưu...' : 'Lưu'}
          </Button>
        </>
      }
    >
      <form id="category-form" noValidate onSubmit={handleSubmit} className="space-y-4">
        <FormField id="category-name" label="Tên danh mục" required error={errors.name}>
          <input
            id="category-name"
            value={name}
            maxLength={100}
            onChange={(event) => setName(event.target.value)}
            className={inputClass(Boolean(errors.name))}
            {...describedBy('category-name', errors.name)}
          />
        </FormField>
        <FormField id="category-description" label="Mô tả" error={errors.description}>
          <textarea
            id="category-description"
            value={description}
            rows={3}
            maxLength={500}
            onChange={(event) => setDescription(event.target.value)}
            className={inputClass(Boolean(errors.description))}
            {...describedBy('category-description', errors.description)}
          />
        </FormField>
        <div>
          <label className="flex cursor-pointer items-start gap-3 rounded-xl border border-slate-200 p-3.5 transition-colors hover:bg-slate-50">
            <input
              type="checkbox"
              checked={requiresExpiryDate}
              onChange={(event) => setRequiresExpiryDate(event.target.checked)}
              className="mt-0.5 size-4 accent-emerald-700"
            />
            <span>
              <span className="block text-sm font-medium text-slate-800">Yêu cầu hạn sử dụng</span>
              <span className="mt-0.5 block text-xs text-slate-500">
                Khi nhập hàng, mọi lô thuộc danh mục này phải có hạn sử dụng. Lô hết hạn không được bán.
              </span>
            </span>
          </label>
          {errors.requiresExpiryDate && (
            <p role="alert" className="mt-1.5 text-sm text-rose-700">
              {errors.requiresExpiryDate}
            </p>
          )}
        </div>
        {formError && (
          <p role="alert" className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800">
            {formError}
          </p>
        )}
      </form>
    </Modal>
  )
}
