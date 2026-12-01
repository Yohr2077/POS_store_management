import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { ProductPicker } from '../../components/purchasing/ProductPicker'
import { Button } from '../../components/ui/Button'
import { EmptyState, ErrorState, LoadingState } from '../../components/ui/DataState'
import { FormField } from '../../components/ui/FormField'
import { PageHeader, Panel } from '../../components/ui/PageHeader'
import { describedBy, inputClass } from '../../components/ui/formStyles'
import { useToast } from '../../contexts/ToastContext'
import { toApiError, type ApiErrorInfo } from '../../services/apiErrors'
import { listSuppliers } from '../../services/catalog/supplierService'
import { createPurchase, getPurchase, updatePurchase } from '../../services/purchasing/purchaseService'
import type { Product, Supplier } from '../../types/catalog'
import type { Purchase } from '../../types/purchasing'
import { formatCurrency, parsePrice } from '../../utils/format'
import { lineTotal, parseQuantity, shortCode, sumAmounts } from '../../utils/inventoryFormat'

interface DraftLine {
  key: string
  productId: string
  sku: string
  name: string
  unitName: string | null
  quantity: string
  unitCost: string
}

type LineErrors = Record<string, { quantity?: string; unitCost?: string }>

const MAX_LINES = 200
let lineKeySeed = 0
function nextLineKey(): string {
  lineKeySeed += 1
  return `line-${lineKeySeed}`
}

function PurchaseFormPage() {
  const { purchaseId } = useParams()
  const isEdit = Boolean(purchaseId)
  const navigate = useNavigate()
  const { showSuccess } = useToast()
  const submitting = useRef(false)

  const [suppliers, setSuppliers] = useState<Supplier[] | null>(null)
  const [loadError, setLoadError] = useState<ApiErrorInfo | null>(null)
  const [original, setOriginal] = useState<Purchase | null>(null)
  const [reloadToken, setReloadToken] = useState(0)

  const [supplierId, setSupplierId] = useState('')
  const [lines, setLines] = useState<DraftLine[]>([])
  const [supplierError, setSupplierError] = useState('')
  const [linesError, setLinesError] = useState('')
  const [lineErrors, setLineErrors] = useState<LineErrors>({})
  const [formError, setFormError] = useState('')
  const [isSaving, setIsSaving] = useState(false)

  useEffect(() => {
    let isCurrent = true
    Promise.all([
      listSuppliers({ page: 1, pageSize: 100, isActive: true }),
      purchaseId ? getPurchase(purchaseId) : Promise.resolve(null),
    ]).then(
      ([supplierPage, purchase]) => {
        if (!isCurrent) return
        setSuppliers(supplierPage.items)
        setLoadError(null)
        if (purchase) {
          setOriginal(purchase)
          setSupplierId(purchase.supplierId)
          setLines(
            purchase.lines.map((line) => ({
              key: nextLineKey(),
              productId: line.productId,
              sku: line.sku,
              name: line.productName,
              unitName: null,
              quantity: String(line.orderedQuantity),
              unitCost: String(line.unitCost),
            })),
          )
        }
      },
      (reason: unknown) => {
        if (isCurrent) setLoadError(toApiError(reason))
      },
    )
    return () => {
      isCurrent = false
    }
  }, [purchaseId, reloadToken])

  const parsedLines = lines.map((line) => {
    const quantity = parseQuantity(line.quantity)
    const unitCost = parsePrice(line.unitCost)
    return { line, quantity, unitCost, total: quantity !== null && unitCost !== null ? lineTotal(quantity, unitCost) : null }
  })
  const displayTotal = sumAmounts(parsedLines.map((item) => item.total ?? 0))
  const selectedProductIds = new Set(lines.map((line) => line.productId))

  function addProduct(product: Product) {
    if (selectedProductIds.has(product.productId)) return
    setLines((current) => [
      ...current,
      {
        key: nextLineKey(),
        productId: product.productId,
        sku: product.sku,
        name: product.name,
        unitName: product.unitName,
        quantity: '1',
        unitCost: '',
      },
    ])
    setLinesError('')
  }

  function updateLine(key: string, field: 'quantity' | 'unitCost', value: string) {
    setLines((current) => current.map((line) => (line.key === key ? { ...line, [field]: value } : line)))
    setLineErrors((current) => {
      if (!current[key]?.[field]) return current
      return { ...current, [key]: { ...current[key], [field]: undefined } }
    })
  }

  function removeLine(key: string) {
    setLines((current) => current.filter((line) => line.key !== key))
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (submitting.current) return

    const nextLineErrors: LineErrors = {}
    for (const { line, quantity, unitCost } of parsedLines) {
      const errors: LineErrors[string] = {}
      if (quantity === null) errors.quantity = 'Số lượng phải lớn hơn 0, tối đa 3 chữ số thập phân.'
      if (!line.unitCost.trim()) errors.unitCost = 'Vui lòng nhập đơn giá.'
      else if (unitCost === null) errors.unitCost = 'Đơn giá không âm, tối đa 2 chữ số thập phân.'
      if (errors.quantity || errors.unitCost) nextLineErrors[line.key] = errors
    }
    const nextSupplierError = supplierId ? '' : 'Vui lòng chọn nhà cung cấp.'
    const nextLinesError =
      lines.length === 0 ? 'Phiếu cần ít nhất một sản phẩm.' : lines.length > MAX_LINES ? `Tối đa ${MAX_LINES} dòng sản phẩm.` : ''

    setLineErrors(nextLineErrors)
    setSupplierError(nextSupplierError)
    setLinesError(nextLinesError)
    setFormError('')
    if (nextSupplierError || nextLinesError || Object.keys(nextLineErrors).length > 0) return

    const input = {
      supplierId,
      lines: parsedLines.map(({ line, quantity, unitCost }) => ({
        productId: line.productId,
        orderedQuantity: quantity as number,
        unitCost: unitCost as number,
      })),
    }

    submitting.current = true
    setIsSaving(true)
    try {
      const saved = purchaseId ? await updatePurchase(purchaseId, input) : await createPurchase(input)
      showSuccess(isEdit ? 'Đã cập nhật phiếu mua hàng.' : 'Đã tạo phiếu mua hàng.')
      navigate(`/purchasing/${saved.purchaseId}`, { replace: isEdit })
    } catch (reason) {
      const apiError = toApiError(reason)
      if (apiError.field === 'supplierId') setSupplierError(apiError.message)
      else setFormError(apiError.message)
    } finally {
      submitting.current = false
      setIsSaving(false)
    }
  }

  const title = isEdit ? 'Sửa phiếu mua hàng' : 'Tạo phiếu mua hàng'
  const backPath = purchaseId ? `/purchasing/${purchaseId}` : '/purchasing'

  if (loadError) {
    return (
      <>
        <PageHeader title={title} />
        <Panel>
          <ErrorState
            message={loadError.message}
            onRetry={loadError.status === 403 ? undefined : () => {
              setLoadError(null)
              setReloadToken((token) => token + 1)
            }}
          />
        </Panel>
      </>
    )
  }

  if (!suppliers || (isEdit && !original)) {
    return (
      <>
        <PageHeader title={title} />
        <Panel>
          <LoadingState />
        </Panel>
      </>
    )
  }

  if (original && original.status !== 'DRAFT') {
    return (
      <>
        <PageHeader title={title} />
        <Panel>
          <EmptyState
            title="Phiếu không còn ở trạng thái nháp"
            description="Chỉ phiếu mua hàng nháp mới được chỉnh sửa."
            action={<Link to={backPath} className="text-sm font-semibold text-emerald-700 hover:text-emerald-800">Quay lại phiếu</Link>}
          />
        </Panel>
      </>
    )
  }

  const supplierOptions =
    original && !suppliers.some((supplier) => supplier.supplierId === original.supplierId)
      ? [{ supplierId: original.supplierId, name: `${original.supplierName} (ngừng hợp tác)` }, ...suppliers]
      : suppliers

  return (
    <>
      <PageHeader
        title={title}
        description={original ? `Phiếu ${shortCode('PO', original.purchaseId)}` : 'Chọn nhà cung cấp và các sản phẩm cần nhập.'}
      />
      <form noValidate onSubmit={handleSubmit} className="space-y-6">
        <Panel>
          <div className="grid gap-6 p-5 lg:grid-cols-[minmax(0,320px)_1fr]">
            <FormField id="purchase-supplier" label="Nhà cung cấp" required error={supplierError}>
              <select
                id="purchase-supplier"
                value={supplierId}
                disabled={isSaving}
                onChange={(event) => {
                  setSupplierId(event.target.value)
                  setSupplierError('')
                }}
                className={inputClass(Boolean(supplierError))}
                {...describedBy('purchase-supplier', supplierError)}
              >
                <option value="">Chọn nhà cung cấp</option>
                {supplierOptions.map((supplier) => (
                  <option key={supplier.supplierId} value={supplier.supplierId}>
                    {supplier.name}
                  </option>
                ))}
              </select>
            </FormField>
            <ProductPicker selectedProductIds={selectedProductIds} onAdd={addProduct} disabled={isSaving} />
          </div>
        </Panel>

        <Panel>
          <div className="flex items-center justify-between border-b border-slate-100 px-5 py-4">
            <h2 className="text-sm font-semibold text-slate-900">Sản phẩm trong phiếu ({lines.length})</h2>
            {linesError && <p role="alert" className="text-sm text-rose-700">{linesError}</p>}
          </div>
          {lines.length === 0 ? (
            <EmptyState title="Chưa có sản phẩm" description="Tìm và thêm sản phẩm ở khung phía trên." />
          ) : (
            <div className="overflow-x-auto">
              <table className="min-w-full text-left text-sm">
                <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wide text-slate-500">
                  <tr>
                    <th scope="col" className="px-5 py-3">Sản phẩm</th>
                    <th scope="col" className="w-40 px-5 py-3">Số lượng</th>
                    <th scope="col" className="w-48 px-5 py-3">Đơn giá nhập (VND)</th>
                    <th scope="col" className="px-5 py-3 text-right">Thành tiền</th>
                    <th scope="col" className="px-5 py-3"><span className="sr-only">Xóa</span></th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {parsedLines.map(({ line, total }) => {
                    const errors = lineErrors[line.key] ?? {}
                    const quantityId = `${line.key}-quantity`
                    const costId = `${line.key}-cost`
                    return (
                      <tr key={line.key} className="align-top">
                        <td className="px-5 py-3">
                          <p className="font-medium text-slate-900">{line.name}</p>
                          <p className="text-xs text-slate-500">
                            <span className="font-mono">{line.sku}</span>
                            {line.unitName ? ` · ${line.unitName}` : ''}
                          </p>
                        </td>
                        <td className="px-5 py-3">
                          <input
                            id={quantityId}
                            aria-label={`Số lượng ${line.name}`}
                            inputMode="decimal"
                            value={line.quantity}
                            disabled={isSaving}
                            onChange={(event) => updateLine(line.key, 'quantity', event.target.value)}
                            className={`${inputClass(Boolean(errors.quantity))} text-right tabular-nums`}
                            {...describedBy(quantityId, errors.quantity)}
                          />
                          {errors.quantity && <p id={`${quantityId}-error`} role="alert" className="mt-1 text-xs text-rose-700">{errors.quantity}</p>}
                        </td>
                        <td className="px-5 py-3">
                          <input
                            id={costId}
                            aria-label={`Đơn giá ${line.name}`}
                            inputMode="decimal"
                            value={line.unitCost}
                            disabled={isSaving}
                            onChange={(event) => updateLine(line.key, 'unitCost', event.target.value)}
                            className={`${inputClass(Boolean(errors.unitCost))} text-right tabular-nums`}
                            {...describedBy(costId, errors.unitCost)}
                          />
                          {errors.unitCost && <p id={`${costId}-error`} role="alert" className="mt-1 text-xs text-rose-700">{errors.unitCost}</p>}
                        </td>
                        <td className="whitespace-nowrap px-5 py-3 pt-5 text-right font-medium tabular-nums text-slate-900" data-testid={`line-total-${line.productId}`}>
                          {total === null ? '—' : formatCurrency(total)}
                        </td>
                        <td className="px-5 py-3 text-right">
                          <Button variant="ghost" size="sm" disabled={isSaving} onClick={() => removeLine(line.key)} aria-label={`Xóa ${line.name}`}>
                            Xóa
                          </Button>
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
          )}
          <div className="flex flex-wrap items-center justify-between gap-4 border-t border-slate-100 bg-slate-50 px-5 py-4">
            <p className="text-xs text-slate-500">Tổng tiền hiển thị để tham khảo; hệ thống sẽ tính lại khi lưu.</p>
            <p className="text-sm text-slate-600">
              Tổng tiền: <strong className="text-lg font-semibold tabular-nums text-slate-900" data-testid="purchase-total">{formatCurrency(displayTotal)}</strong>
            </p>
          </div>
        </Panel>

        {formError && (
          <p role="alert" className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800">{formError}</p>
        )}

        <div className="flex justify-end gap-3">
          <Button variant="secondary" disabled={isSaving} onClick={() => navigate(backPath)}>
            Hủy
          </Button>
          <Button type="submit" disabled={isSaving}>
            {isSaving ? 'Đang lưu...' : isEdit ? 'Lưu thay đổi' : 'Tạo phiếu'}
          </Button>
        </div>
      </form>
    </>
  )
}

export default PurchaseFormPage
