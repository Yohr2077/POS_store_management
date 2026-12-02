import { useState, type FormEvent } from 'react'
import { Button } from '../ui/Button'
import { FormField } from '../ui/FormField'
import { describedBy, inputClass, optionalText } from '../ui/formStyles'
import { Modal } from '../ui/Modal'
import { useToast } from '../../contexts/ToastContext'
import { toApiError } from '../../services/apiErrors'
import { createProduct, updateProduct } from '../../services/catalog/productService'
import type { Category, Product, ProductInput } from '../../types/catalog'
import { parsePrice } from '../../utils/format'

type Field = 'sku' | 'barcode' | 'name' | 'description' | 'unitName' | 'categoryId' | 'sellingPrice'
type Errors = Partial<Record<Field, string>>

interface ProductFormModalProps {
  /** null to create a new product. */
  product: Product | null
  /** Categories for the selector; undefined while loading, null when they could not be loaded. */
  categories: Category[] | null | undefined
  onClose: () => void
  onSaved: (product: Product) => void
}

const FIELDS: Field[] = ['sku', 'barcode', 'name', 'description', 'unitName', 'categoryId', 'sellingPrice']

export function ProductFormModal({ product, categories, onClose, onSaved }: ProductFormModalProps) {
  const { showSuccess } = useToast()
  const [values, setValues] = useState({
    sku: product?.sku ?? '',
    barcode: product?.barcode ?? '',
    name: product?.name ?? '',
    description: product?.description ?? '',
    unitName: product?.unitName ?? '',
    categoryId: product?.categoryId ?? '',
    sellingPrice: product ? String(product.sellingPrice) : '',
  })
  const [errors, setErrors] = useState<Errors>({})
  const [formError, setFormError] = useState('')
  const [isSaving, setIsSaving] = useState(false)
  const isEdit = product !== null

  // A new assignment needs an active category; the current (possibly inactive) category
  // stays selectable when editing so other fields can still be changed.
  const selectableCategories = (categories ?? []).filter(
    (category) => category.isActive || category.categoryId === product?.categoryId,
  )
  const selectedCategory = categories?.find((category) => category.categoryId === values.categoryId)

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

  function validate(): { errors: Errors; input: ProductInput | null } {
    const next: Errors = {}
    const sku = values.sku.trim()
    const barcode = optionalText(values.barcode)
    const name = values.name.trim()
    const unitName = values.unitName.trim()
    const price = parsePrice(values.sellingPrice)

    if (!sku) next.sku = 'Vui lòng nhập SKU.'
    else if (sku.length > 50) next.sku = 'SKU tối đa 50 ký tự.'
    if (barcode && barcode.length > 100) next.barcode = 'Mã vạch tối đa 100 ký tự.'
    if (!name) next.name = 'Vui lòng nhập tên sản phẩm.'
    else if (name.length > 200) next.name = 'Tên sản phẩm tối đa 200 ký tự.'
    if (values.description.trim().length > 500) next.description = 'Mô tả tối đa 500 ký tự.'
    if (!unitName) next.unitName = 'Vui lòng nhập đơn vị tính.'
    else if (unitName.length > 50) next.unitName = 'Đơn vị tính tối đa 50 ký tự.'
    if (!values.categoryId) next.categoryId = 'Vui lòng chọn danh mục.'
    if (!values.sellingPrice.trim()) next.sellingPrice = 'Vui lòng nhập giá bán.'
    else if (price === null) next.sellingPrice = 'Giá bán phải là số không âm, tối đa 2 chữ số thập phân.'

    if (Object.keys(next).length > 0 || price === null) {
      return { errors: next, input: null }
    }
    return {
      errors: next,
      input: {
        sku,
        barcode,
        name,
        description: optionalText(values.description),
        unitName,
        categoryId: values.categoryId,
        sellingPrice: price,
      },
    }
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const { errors: nextErrors, input } = validate()
    setErrors(nextErrors)
    setFormError('')
    if (!input) {
      return
    }

    setIsSaving(true)
    try {
      const saved = isEdit ? await updateProduct(product.productId, input) : await createProduct(input)
      showSuccess(isEdit ? 'Đã cập nhật sản phẩm.' : 'Đã thêm sản phẩm.')
      onSaved(saved)
    } catch (error) {
      const apiError = toApiError(error)
      if (apiError.field && FIELDS.includes(apiError.field as Field)) {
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
      title={isEdit ? 'Chỉnh sửa sản phẩm' : 'Thêm sản phẩm'}
      onClose={onClose}
      busy={isSaving}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={isSaving}>
            Hủy
          </Button>
          <Button type="submit" form="product-form" disabled={isSaving || !categories}>
            {isSaving ? 'Đang lưu...' : 'Lưu'}
          </Button>
        </>
      }
    >
      <form id="product-form" noValidate onSubmit={handleSubmit} className="grid gap-4 sm:grid-cols-2">
        <FormField id="product-sku" label="SKU" required error={errors.sku}>
          <input
            id="product-sku"
            value={values.sku}
            maxLength={50}
            placeholder="Ví dụ: NUOC-SUOI-500ML"
            onChange={(event) => setValue('sku', event.target.value)}
            className={inputClass(Boolean(errors.sku))}
            {...describedBy('product-sku', errors.sku)}
          />
        </FormField>
        <FormField id="product-barcode" label="Mã vạch" error={errors.barcode}>
          <input
            id="product-barcode"
            value={values.barcode}
            maxLength={100}
            placeholder="Ví dụ: 8934588012345"
            onChange={(event) => setValue('barcode', event.target.value)}
            className={inputClass(Boolean(errors.barcode))}
            {...describedBy('product-barcode', errors.barcode)}
          />
        </FormField>
        <div className="sm:col-span-2">
          <FormField id="product-name" label="Tên sản phẩm" required error={errors.name}>
            <input
              id="product-name"
              value={values.name}
              maxLength={200}
              placeholder="Ví dụ: Nước suối Aquafina 500ml"
              onChange={(event) => setValue('name', event.target.value)}
              className={inputClass(Boolean(errors.name))}
              {...describedBy('product-name', errors.name)}
            />
          </FormField>
        </div>
        <div className="sm:col-span-2">
          <FormField
            id="product-category"
            label="Danh mục"
            required
            error={errors.categoryId ?? (categories === null ? 'Không tải được danh sách danh mục. Bạn cần quyền quản lý sản phẩm.' : undefined)}
            hint={
              selectedCategory?.requiresExpiryDate
                ? 'Danh mục này yêu cầu hạn sử dụng: mỗi lô nhập phải có hạn sử dụng.'
                : undefined
            }
          >
            <select
              id="product-category"
              value={values.categoryId}
              disabled={!categories}
              onChange={(event) => setValue('categoryId', event.target.value)}
              className={inputClass(Boolean(errors.categoryId))}
              {...describedBy(
                'product-category',
                errors.categoryId,
                selectedCategory?.requiresExpiryDate ? 'hint' : undefined,
              )}
            >
              <option value="">{categories === undefined ? 'Đang tải danh mục...' : 'Chọn danh mục'}</option>
              {selectableCategories.map((category) => (
                <option key={category.categoryId} value={category.categoryId}>
                  {category.name}
                  {category.isActive ? '' : ' (ngừng hoạt động)'}
                </option>
              ))}
            </select>
          </FormField>
        </div>
        <FormField id="product-unit" label="Đơn vị tính" required error={errors.unitName}>
          <input
            id="product-unit"
            value={values.unitName}
            maxLength={50}
            placeholder="Ví dụ: chai, hộp, kg"
            onChange={(event) => setValue('unitName', event.target.value)}
            className={inputClass(Boolean(errors.unitName))}
            {...describedBy('product-unit', errors.unitName)}
          />
        </FormField>
        <FormField
          id="product-price"
          label="Giá bán (VND)"
          required
          error={errors.sellingPrice}
          hint="Nhập số, không dùng dấu phân cách hàng nghìn. Ví dụ: 25000"
        >
          <input
            id="product-price"
            inputMode="decimal"
            placeholder="Ví dụ: 25000"
            value={values.sellingPrice}
            onChange={(event) => setValue('sellingPrice', event.target.value)}
            className={`${inputClass(Boolean(errors.sellingPrice))} text-right tabular-nums`}
            {...describedBy('product-price', errors.sellingPrice, 'hint')}
          />
        </FormField>
        <div className="sm:col-span-2">
          <FormField id="product-description" label="Mô tả" error={errors.description}>
            <textarea
              id="product-description"
              value={values.description}
              rows={2}
              maxLength={500}
              placeholder="Ví dụ: Chai nhựa 500ml, thùng 24 chai"
              onChange={(event) => setValue('description', event.target.value)}
              className={inputClass(Boolean(errors.description))}
              {...describedBy('product-description', errors.description)}
            />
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
