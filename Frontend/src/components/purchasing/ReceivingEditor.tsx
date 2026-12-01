import { useRef, useState, type FormEvent } from 'react'
import { Button } from '../ui/Button'
import { inputClass } from '../ui/formStyles'
import { Pill } from '../ui/Pill'
import { useToast } from '../../contexts/ToastContext'
import { toApiError } from '../../services/apiErrors'
import { createReceiving, updateReceiving } from '../../services/purchasing/receivingService'
import type { Purchase, Receiving, ReceivingLineInput } from '../../types/purchasing'
import { formatQuantity, parseQuantity, storeToday, sumQuantities } from '../../utils/inventoryFormat'

/** productId -> Category.RequiresExpiryDate; null when the policy could not be read. */
export type ExpiryPolicies = ReadonlyMap<string, boolean> | null

interface AllocationRow {
  key: string
  quantity: string
  lotCode: string
  expiryDate: string
}

interface RowErrors {
  quantity?: string
  lotCode?: string
  expiryDate?: string
}

interface ReceivingEditorProps {
  purchase: Purchase
  /** Existing DRAFT receiving to edit, or null to create one. */
  receiving: Receiving | null
  expiryPolicies: ExpiryPolicies
  onSaved: (receiving: Receiving) => void
  onCancel: () => void
}

let rowSeed = 0
function newRow(values: Partial<AllocationRow> = {}): AllocationRow {
  rowSeed += 1
  return { key: `alloc-${rowSeed}`, quantity: '', lotCode: '', expiryDate: '', ...values }
}

function initialRows(purchase: Purchase, receiving: Receiving | null): Record<string, AllocationRow[]> {
  const rows: Record<string, AllocationRow[]> = {}
  for (const line of purchase.lines) {
    const existing = receiving?.lines.filter((item) => item.purchaseLineId === line.purchaseLineId) ?? []
    rows[line.purchaseLineId] =
      existing.length > 0
        ? existing.map((item) =>
            newRow({
              quantity: String(item.actualReceivedQuantity),
              lotCode: item.lotCode ?? '',
              expiryDate: item.expiryDate ?? '',
            }),
          )
        : [newRow()]
  }
  return rows
}

export function ReceivingEditor({ purchase, receiving, expiryPolicies, onSaved, onCancel }: ReceivingEditorProps) {
  const { showSuccess } = useToast()
  const [rows, setRows] = useState(() => initialRows(purchase, receiving))
  const [rowErrors, setRowErrors] = useState<Record<string, RowErrors>>({})
  const [lineErrors, setLineErrors] = useState<Record<string, string>>({})
  const [formError, setFormError] = useState('')
  const [isSaving, setIsSaving] = useState(false)
  const submitting = useRef(false)
  const today = storeToday()

  function quantityOf(row: AllocationRow): number {
    return parseQuantity(row.quantity, { allowZero: true }) ?? 0
  }

  function lineReceived(purchaseLineId: string): number {
    return sumQuantities((rows[purchaseLineId] ?? []).map(quantityOf))
  }

  const overallTotal = sumQuantities(purchase.lines.map((line) => lineReceived(line.purchaseLineId)))

  function updateRow(purchaseLineId: string, key: string, field: keyof Omit<AllocationRow, 'key'>, value: string) {
    setRows((current) => ({
      ...current,
      [purchaseLineId]: current[purchaseLineId].map((row) => (row.key === key ? { ...row, [field]: value } : row)),
    }))
    setRowErrors((current) => (current[key]?.[field] ? { ...current, [key]: { ...current[key], [field]: undefined } } : current))
    setLineErrors((current) => (current[purchaseLineId] ? { ...current, [purchaseLineId]: '' } : current))
  }

  function addRow(purchaseLineId: string) {
    setRows((current) => ({ ...current, [purchaseLineId]: [...current[purchaseLineId], newRow()] }))
  }

  function removeRow(purchaseLineId: string, key: string) {
    setRows((current) => {
      const remaining = current[purchaseLineId].filter((row) => row.key !== key)
      return { ...current, [purchaseLineId]: remaining.length > 0 ? remaining : [newRow()] }
    })
  }

  function validate(): ReceivingLineInput[] | null {
    const nextRowErrors: Record<string, RowErrors> = {}
    const nextLineErrors: Record<string, string> = {}
    const input: ReceivingLineInput[] = []

    for (const line of purchase.lines) {
      const requiresExpiry = expiryPolicies?.get(line.productId) === true
      const seenLotCodes = new Set<string>()
      for (const row of rows[line.purchaseLineId] ?? []) {
        const isBlank = !row.quantity.trim() && !row.lotCode.trim() && !row.expiryDate
        if (isBlank) continue

        const errors: RowErrors = {}
        const quantity = parseQuantity(row.quantity, { allowZero: true })
        const lotCode = row.lotCode.trim()
        if (quantity === null) errors.quantity = 'Số lượng ≥ 0, tối đa 3 chữ số thập phân.'
        if (quantity !== null && quantity > 0) {
          if (!lotCode) errors.lotCode = 'Vui lòng nhập mã lô.'
          else if (lotCode.length > 100) errors.lotCode = 'Mã lô tối đa 100 ký tự.'
          else if (seenLotCodes.has(lotCode.toLowerCase())) errors.lotCode = 'Mã lô bị trùng trong cùng sản phẩm.'
          if (requiresExpiry && !row.expiryDate) errors.expiryDate = 'Danh mục yêu cầu hạn sử dụng.'
          if (row.expiryDate && row.expiryDate < today) errors.expiryDate = 'Hạn sử dụng không được trước hôm nay.'
          seenLotCodes.add(lotCode.toLowerCase())
        }

        if (errors.quantity || errors.lotCode || errors.expiryDate) {
          nextRowErrors[row.key] = errors
        } else if (quantity !== null && quantity > 0) {
          input.push({
            purchaseLineId: line.purchaseLineId,
            actualReceivedQuantity: quantity,
            lotCode,
            expiryDate: row.expiryDate || null,
          })
        }
      }

      const received = lineReceived(line.purchaseLineId)
      if (received > line.orderedQuantity) {
        nextLineErrors[line.purchaseLineId] =
          `Tổng thực nhận ${formatQuantity(received)} vượt số lượng đặt ${formatQuantity(line.orderedQuantity)}.`
      }
    }

    setRowErrors(nextRowErrors)
    setLineErrors(nextLineErrors)
    return Object.keys(nextRowErrors).length > 0 || Object.values(nextLineErrors).some(Boolean) ? null : input
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (submitting.current) return
    setFormError('')
    const input = validate()
    if (!input) return

    submitting.current = true
    setIsSaving(true)
    try {
      const saved = receiving
        ? await updateReceiving(receiving.receivingId, input)
        : await createReceiving(purchase.purchaseId, input)
      showSuccess('Đã lưu nháp phiếu nhận hàng.')
      onSaved(saved)
    } catch (reason) {
      setFormError(toApiError(reason).message)
    } finally {
      submitting.current = false
      setIsSaving(false)
    }
  }

  return (
    <form noValidate onSubmit={handleSubmit} aria-label="Nhập số lượng thực nhận" className="space-y-4">
      {expiryPolicies === null && (
        <p className="rounded-xl border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-900">
          Không đọc được quy định hạn sử dụng của danh mục với tài khoản này. Hãy nhập hạn sử dụng cho hàng có hạn; hệ thống sẽ kiểm tra khi lưu.
        </p>
      )}
      {purchase.lines.map((line) => {
        const requiresExpiry = expiryPolicies?.get(line.productId) === true
        const received = lineReceived(line.purchaseLineId)
        const lineError = lineErrors[line.purchaseLineId]
        return (
          <fieldset
            key={line.purchaseLineId}
            aria-label={`Nhận hàng ${line.productName}`}
            className={`rounded-xl border p-4 ${lineError ? 'border-rose-300 bg-rose-50/30' : 'border-slate-200'}`}
          >
            <div className="mb-3 flex flex-wrap items-center justify-between gap-3">
              <div>
                <p className="text-sm font-semibold text-slate-900">{line.productName}</p>
                <p className="text-xs text-slate-500">
                  <span className="font-mono">{line.sku}</span> · Đặt {formatQuantity(line.orderedQuantity)}
                </p>
              </div>
              <div className="flex items-center gap-2">
                {expiryPolicies && <Pill tone={requiresExpiry ? 'warning' : 'muted'}>{requiresExpiry ? 'Bắt buộc HSD' : 'Không bắt buộc HSD'}</Pill>}
                <span className={`text-sm tabular-nums ${received > line.orderedQuantity ? 'font-semibold text-rose-700' : 'text-slate-600'}`}>
                  Thực nhận {formatQuantity(received)} / {formatQuantity(line.orderedQuantity)}
                </span>
              </div>
            </div>
            <div className="space-y-2">
              {rows[line.purchaseLineId].map((row, index) => {
                const errors = rowErrors[row.key] ?? {}
                const label = `${line.productName} lô ${index + 1}`
                return (
                  <div key={row.key} className="grid gap-2 sm:grid-cols-[9rem_1fr_11rem_auto] sm:items-start">
                    <div>
                      <input
                        aria-label={`Số lượng ${label}`}
                        inputMode="decimal"
                        placeholder="Số lượng"
                        value={row.quantity}
                        disabled={isSaving}
                        onChange={(event) => updateRow(line.purchaseLineId, row.key, 'quantity', event.target.value)}
                        aria-invalid={Boolean(errors.quantity)}
                        className={`${inputClass(Boolean(errors.quantity))} text-right tabular-nums`}
                      />
                      {errors.quantity && <p role="alert" className="mt-1 text-xs text-rose-700">{errors.quantity}</p>}
                    </div>
                    <div>
                      <input
                        aria-label={`Mã lô ${label}`}
                        placeholder="Mã lô"
                        value={row.lotCode}
                        maxLength={100}
                        disabled={isSaving}
                        onChange={(event) => updateRow(line.purchaseLineId, row.key, 'lotCode', event.target.value)}
                        aria-invalid={Boolean(errors.lotCode)}
                        className={inputClass(Boolean(errors.lotCode))}
                      />
                      {errors.lotCode && <p role="alert" className="mt-1 text-xs text-rose-700">{errors.lotCode}</p>}
                    </div>
                    <div>
                      <input
                        type="date"
                        aria-label={`Hạn sử dụng ${label}`}
                        min={today}
                        value={row.expiryDate}
                        disabled={isSaving}
                        onChange={(event) => updateRow(line.purchaseLineId, row.key, 'expiryDate', event.target.value)}
                        aria-invalid={Boolean(errors.expiryDate)}
                        className={inputClass(Boolean(errors.expiryDate))}
                      />
                      {errors.expiryDate && <p role="alert" className="mt-1 text-xs text-rose-700">{errors.expiryDate}</p>}
                    </div>
                    <Button
                      variant="ghost"
                      size="sm"
                      className="mt-1"
                      disabled={isSaving}
                      onClick={() => removeRow(line.purchaseLineId, row.key)}
                      aria-label={`Xóa ${label}`}
                    >
                      Xóa
                    </Button>
                  </div>
                )
              })}
            </div>
            <div className="mt-3 flex flex-wrap items-center justify-between gap-2">
              <Button variant="secondary" size="sm" disabled={isSaving} onClick={() => addRow(line.purchaseLineId)} aria-label={`Thêm lô cho ${line.productName}`}>
                + Thêm lô
              </Button>
              {lineError && <p role="alert" className="text-sm text-rose-700">{lineError}</p>}
            </div>
          </fieldset>
        )
      })}

      <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl bg-slate-50 px-4 py-3">
        <p className="text-sm text-slate-600">
          Tổng số lượng thực nhận: <strong className="tabular-nums text-slate-900" data-testid="receiving-total">{formatQuantity(overallTotal)}</strong>
        </p>
        <p className="text-xs text-slate-500">Để trống hoặc 0 nếu không nhận sản phẩm đó.</p>
      </div>

      {formError && (
        <p role="alert" className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800">{formError}</p>
      )}

      <div className="flex justify-end gap-3">
        <Button variant="secondary" disabled={isSaving} onClick={onCancel}>
          Đóng
        </Button>
        <Button type="submit" disabled={isSaving}>
          {isSaving ? 'Đang lưu...' : 'Lưu nháp'}
        </Button>
      </div>
    </form>
  )
}
