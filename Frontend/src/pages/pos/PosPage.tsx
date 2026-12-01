import { useRef, useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { Button } from '../../components/ui/Button'
import { ConfirmDialog } from '../../components/ui/ConfirmDialog'
import { EmptyState, ErrorState, LoadingState } from '../../components/ui/DataState'
import { Modal } from '../../components/ui/Modal'
import { Pagination } from '../../components/ui/Pagination'
import { useToast } from '../../contexts/ToastContext'
import { useDebouncedValue } from '../../hooks/useDebouncedValue'
import { usePagedList } from '../../hooks/usePagedList'
import { toApiError } from '../../services/apiErrors'
import { listPosProducts } from '../../services/sales/posService'
import { checkout } from '../../services/sales/salesService'
import type { PaymentMethod, PosProduct, SalesOrder } from '../../types/sales'
import { formatCurrency } from '../../utils/format'
import { formatDateTime, formatQuantity } from '../../utils/inventoryFormat'
import { orderStatusLabel, paymentMethodLabel } from '../../utils/salesLabels'
import {
  MAX_CART_LINES,
  addOne,
  cartLineQuantity,
  cartLineTotal,
  cartTotal,
  removeOne,
  validateCartLine,
  type CartLine,
} from './cart'

const PAGE_SIZE = 20
const NETWORK_FAILURE_MESSAGE =
  'Không nhận được phản hồi từ máy chủ nên chưa rõ đơn hàng đã được tạo hay chưa. Hãy kiểm tra Lịch sử bán hàng trước khi thanh toán lại.'

type Lookup = { mode: 'search'; value: string } | { mode: 'barcode'; value: string }

function PosPage() {
  const { showSuccess } = useToast()
  const [search, setSearch] = useState('')
  const [barcode, setBarcode] = useState('')
  const [barcodeLookup, setBarcodeLookup] = useState<string | null>(null)
  const [page, setPage] = useState(1)
  const debouncedSearch = useDebouncedValue(search)
  const lookup: Lookup = barcodeLookup !== null ? { mode: 'barcode', value: barcodeLookup } : { mode: 'search', value: debouncedSearch }

  const [cart, setCart] = useState<CartLine[]>([])
  const [addError, setAddError] = useState('')
  const [paymentMethod, setPaymentMethod] = useState<PaymentMethod>('CASH')
  const [isConfirming, setIsConfirming] = useState(false)
  const [checkoutError, setCheckoutError] = useState<{ message: string; productId?: string } | null>(null)
  const [completedOrder, setCompletedOrder] = useState<SalesOrder | null>(null)
  // Fresh product data fetched for cart lines after a 409, keyed by productId.
  const [refreshed, setRefreshed] = useState<ReadonlyMap<string, PosProduct | null>>(new Map())
  const checkoutInFlight = useRef(false)

  const { data, isLoading, error, reload } = usePagedList(
    () =>
      listPosProducts(
        lookup.mode === 'barcode'
          ? { page, pageSize: PAGE_SIZE, barcode: lookup.value }
          : { page, pageSize: PAGE_SIZE, search: lookup.value },
      ),
    JSON.stringify([page, lookup.mode, lookup.value]),
  )

  const pageProducts = new Map((data?.items ?? []).map((product) => [product.productId, product]))

  /** Latest known product data: newest list result, then post-409 refresh, then the snapshot. */
  function latest(line: CartLine): PosProduct {
    const fromPage = pageProducts.get(line.productId)
    if (fromPage) return fromPage
    const fromRefresh = refreshed.get(line.productId)
    // null: the product is no longer returned by the POS API (inactive or gone).
    if (fromRefresh === null) return { ...line.product, availableQuantity: 0 }
    return fromRefresh ?? line.product
  }

  const lineErrors = new Map(cart.map((line) => [line.productId, validateCartLine(line, latest(line))]))
  const total = cartTotal(cart, latest)
  const canCheckout = cart.length > 0 && [...lineErrors.values()].every((message) => message === null)

  function quantityInCart(productId: string): number {
    const line = cart.find((item) => item.productId === productId)
    return line ? cartLineQuantity(line) ?? 0 : 0
  }

  function addToCart(product: PosProduct) {
    setAddError('')
    setCheckoutError(null)
    const existing = cart.find((line) => line.productId === product.productId)
    if (product.availableQuantity <= 0) {
      setAddError(`${product.name} đã hết hàng có thể bán.`)
      return
    }
    if (existing) {
      const next = addOne(existing.quantityText, product.availableQuantity)
      if (next === null) {
        setAddError(`Không thể thêm: ${product.name} chỉ còn ${formatQuantity(product.availableQuantity)} ${product.unitName}.`)
        return
      }
      setCart((current) => current.map((line) => (line.productId === product.productId ? { ...line, product, quantityText: next } : line)))
      return
    }
    if (cart.length >= MAX_CART_LINES) {
      setAddError(`Mỗi đơn tối đa ${MAX_CART_LINES} sản phẩm khác nhau.`)
      return
    }
    const firstQuantity = product.availableQuantity >= 1 ? '1' : String(product.availableQuantity)
    setCart((current) => [...current, { productId: product.productId, product, quantityText: firstQuantity }])
  }

  function setQuantity(productId: string, quantityText: string) {
    setCheckoutError(null)
    setCart((current) => current.map((line) => (line.productId === productId ? { ...line, quantityText } : line)))
  }

  function removeLine(productId: string) {
    setCheckoutError(null)
    setCart((current) => current.filter((line) => line.productId !== productId))
  }

  function submitBarcode(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const value = barcode.trim()
    setPage(1)
    setBarcodeLookup(value ? value : null)
  }

  /** Re-reads every cart product (by SKU search) so stock and status are current. */
  async function refreshCartProducts(lines: CartLine[]) {
    const entries = await Promise.all(
      lines.map(async (line) => {
        try {
          const result = await listPosProducts({ page: 1, pageSize: 20, search: line.product.sku })
          return [line.productId, result.items.find((item) => item.productId === line.productId) ?? null] as const
        } catch {
          return [line.productId, line.product] as const
        }
      }),
    )
    setRefreshed(new Map(entries))
  }

  async function runCheckout() {
    // One request at a time, and never retried automatically.
    if (checkoutInFlight.current || !canCheckout) return
    checkoutInFlight.current = true
    const submittedCart = cart
    try {
      const order = await checkout({
        lines: submittedCart.map((line) => ({ productId: line.productId, quantity: cartLineQuantity(line) as number })),
        paymentMethod,
      })
      setCart([])
      setRefreshed(new Map())
      setCompletedOrder(order)
      setIsConfirming(false)
      showSuccess(`Đã thanh toán đơn ${order.orderCode}.`)
      reload()
    } catch (reason) {
      const apiError = toApiError(reason)
      setIsConfirming(false)
      setCheckoutError({
        message: apiError.status === null ? NETWORK_FAILURE_MESSAGE : apiError.message,
        productId: apiError.productId,
      })
      if (apiError.status === 409 || apiError.status === 404) {
        reload()
        await refreshCartProducts(submittedCart)
      }
    } finally {
      checkoutInFlight.current = false
    }
  }

  return (
    <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_26rem]">
      <section aria-label="Sản phẩm" className="min-w-0 overflow-hidden rounded-2xl bg-white shadow-sm ring-1 ring-slate-200">
        <div className="space-y-3 border-b border-slate-100 p-4">
          <div className="flex items-center justify-between gap-3">
            <h1 className="text-xl font-semibold tracking-tight text-slate-900">Bán hàng</h1>
            {isLoading && data && <span role="status" className="text-xs text-slate-500">Đang cập nhật...</span>}
          </div>
          <div className="grid gap-3 md:grid-cols-2">
            <input
              type="search"
              aria-label="Tìm sản phẩm theo tên hoặc SKU"
              placeholder="Tìm theo tên hoặc SKU"
              value={search}
              maxLength={100}
              onChange={(event) => {
                setSearch(event.target.value)
                setBarcodeLookup(null)
                setPage(1)
              }}
              className="h-11 w-full rounded-xl border border-slate-300 bg-white px-3.5 text-sm outline-none transition placeholder:text-slate-400 focus:border-emerald-600 focus:ring-4 focus:ring-emerald-100"
            />
            <form onSubmit={submitBarcode} className="flex gap-2" role="search" aria-label="Tìm theo mã vạch">
              <input
                aria-label="Mã vạch"
                placeholder="Quét hoặc nhập mã vạch, nhấn Enter"
                value={barcode}
                maxLength={100}
                onChange={(event) => setBarcode(event.target.value)}
                className="h-11 min-w-0 flex-1 rounded-xl border border-slate-300 bg-white px-3.5 font-mono text-sm outline-none transition placeholder:font-sans placeholder:text-slate-400 focus:border-emerald-600 focus:ring-4 focus:ring-emerald-100"
              />
              <Button type="submit" variant="secondary" className="h-11">Tìm mã vạch</Button>
            </form>
          </div>
          {barcodeLookup !== null && (
            <p className="flex items-center gap-2 text-sm text-slate-600">
              Kết quả mã vạch <span className="font-mono font-medium text-slate-900">{barcodeLookup}</span>
              <button
                type="button"
                onClick={() => {
                  setBarcodeLookup(null)
                  setBarcode('')
                  setPage(1)
                }}
                className="font-semibold text-emerald-700 hover:text-emerald-800"
              >
                Bỏ lọc mã vạch
              </button>
            </p>
          )}
          {addError && <p role="alert" className="text-sm text-rose-700">{addError}</p>}
        </div>

        {isLoading && !data ? (
          <LoadingState label="Đang tải sản phẩm..." />
        ) : error ? (
          <ErrorState message={error.message} onRetry={error.status === 403 ? undefined : reload} />
        ) : !data || data.items.length === 0 ? (
          <EmptyState
            title={lookup.value ? 'Không tìm thấy sản phẩm' : 'Chưa có sản phẩm đang kinh doanh'}
            description={lookup.mode === 'barcode' ? 'Mã vạch phải khớp chính xác.' : lookup.value ? 'Thử từ khóa khác.' : undefined}
          />
        ) : (
          <>
            <ul aria-label="Danh sách sản phẩm" className="grid gap-3 p-4 sm:grid-cols-2 2xl:grid-cols-3">
              {data.items.map((product) => {
                const inCart = quantityInCart(product.productId)
                const outOfStock = product.availableQuantity <= 0
                const atLimit = !outOfStock && inCart + 1 > product.availableQuantity && inCart > 0
                return (
                  <li key={product.productId} className="flex flex-col rounded-xl border border-slate-200 p-4 transition-colors hover:border-emerald-300">
                    <p className="font-medium text-slate-900">{product.name}</p>
                    <p className="mt-0.5 text-xs text-slate-500">
                      <span className="font-mono">{product.sku}</span>
                      {product.barcode && <> · <span className="font-mono">{product.barcode}</span></>}
                    </p>
                    <div className="mt-3 flex items-end justify-between gap-2">
                      <div>
                        <p className="text-base font-semibold tabular-nums text-slate-900">
                          {formatCurrency(product.sellingPrice)}
                          <span className="text-xs font-normal text-slate-500"> / {product.unitName}</span>
                        </p>
                        <p className={`text-xs ${outOfStock ? 'font-medium text-rose-700' : 'text-slate-500'}`}>
                          {outOfStock ? 'Hết hàng' : `Còn ${formatQuantity(product.availableQuantity)} ${product.unitName}`}
                        </p>
                      </div>
                      <Button
                        size="sm"
                        disabled={outOfStock || atLimit}
                        onClick={() => addToCart(product)}
                        aria-label={outOfStock ? `${product.name} hết hàng` : `Thêm ${product.name} vào giỏ`}
                      >
                        {outOfStock ? 'Hết hàng' : 'Thêm'}
                      </Button>
                    </div>
                  </li>
                )
              })}
            </ul>
            <Pagination page={data.page} totalPages={data.totalPages} totalItems={data.totalItems} onPageChange={setPage} />
          </>
        )}
      </section>

      <aside aria-label="Giỏ hàng" className="flex flex-col rounded-2xl bg-white shadow-sm ring-1 ring-slate-200 xl:sticky xl:top-24 xl:max-h-[calc(100vh-8rem)]">
        <div className="flex items-center justify-between border-b border-slate-100 px-5 py-4">
          <h2 className="text-base font-semibold text-slate-900">Giỏ hàng ({cart.length})</h2>
          {cart.length > 0 && (
            <button type="button" onClick={() => setCart([])} className="text-sm font-medium text-slate-500 hover:text-rose-700">
              Xóa giỏ
            </button>
          )}
        </div>
        <div className="flex-1 overflow-y-auto">
          {cart.length === 0 ? (
            <EmptyState title="Giỏ hàng trống" description="Chọn sản phẩm ở danh sách bên trái." />
          ) : (
            <ul className="divide-y divide-slate-100">
              {cart.map((line) => {
                const product = latest(line)
                const lineError = lineErrors.get(line.productId)
                const lineTotalValue = cartLineTotal(line, product)
                const highlighted = checkoutError?.productId === line.productId
                const canIncrease = addOne(line.quantityText, product.availableQuantity) !== null
                const canDecrease = removeOne(line.quantityText) !== null
                return (
                  <li key={line.productId} aria-label={`Dòng ${product.name}`} className={`px-5 py-3.5 ${highlighted ? 'bg-rose-50' : ''}`}>
                    <div className="flex items-start justify-between gap-3">
                      <div className="min-w-0">
                        <p className="truncate text-sm font-medium text-slate-900">{product.name}</p>
                        <p className="text-xs text-slate-500">
                          {formatCurrency(product.sellingPrice)} / {product.unitName}
                        </p>
                      </div>
                      <button
                        type="button"
                        onClick={() => removeLine(line.productId)}
                        aria-label={`Xóa ${product.name} khỏi giỏ`}
                        className="rounded-lg px-2 py-1 text-xs font-medium text-slate-400 transition-colors hover:bg-rose-50 hover:text-rose-700"
                      >
                        Xóa
                      </button>
                    </div>
                    <div className="mt-2 flex items-center justify-between gap-3">
                      <div className="flex items-center gap-1.5">
                        <Button
                          variant="secondary"
                          size="sm"
                          className="w-8 px-0"
                          disabled={!canDecrease}
                          onClick={() => {
                            const next = removeOne(line.quantityText)
                            if (next !== null) setQuantity(line.productId, next)
                          }}
                          aria-label={`Giảm số lượng ${product.name}`}
                        >
                          −
                        </Button>
                        <input
                          aria-label={`Số lượng ${product.name}`}
                          inputMode="decimal"
                          value={line.quantityText}
                          onChange={(event) => setQuantity(line.productId, event.target.value)}
                          aria-invalid={Boolean(lineError)}
                          className={`h-8 w-20 rounded-lg border px-2 text-center text-sm tabular-nums outline-none focus:ring-4 ${
                            lineError ? 'border-rose-400 focus:ring-rose-100' : 'border-slate-300 focus:border-emerald-600 focus:ring-emerald-100'
                          }`}
                        />
                        <Button
                          variant="secondary"
                          size="sm"
                          className="w-8 px-0"
                          disabled={!canIncrease}
                          onClick={() => {
                            const next = addOne(line.quantityText, product.availableQuantity)
                            if (next !== null) setQuantity(line.productId, next)
                          }}
                          aria-label={`Tăng số lượng ${product.name}`}
                        >
                          +
                        </Button>
                      </div>
                      <span className="text-sm font-semibold tabular-nums text-slate-900" data-testid={`cart-line-total-${line.productId}`}>
                        {lineTotalValue === null ? '—' : formatCurrency(lineTotalValue)}
                      </span>
                    </div>
                    {lineError && <p role="alert" className="mt-1.5 text-xs text-rose-700">{lineError}</p>}
                  </li>
                )
              })}
            </ul>
          )}
        </div>

        <div className="space-y-4 border-t border-slate-100 px-5 py-4">
          <fieldset>
            <legend className="mb-2 text-sm font-medium text-slate-700">Phương thức thanh toán</legend>
            <div className="grid grid-cols-2 gap-2">
              {(['CASH', 'QR'] as const).map((method) => (
                <label
                  key={method}
                  className={`flex cursor-pointer items-center justify-center gap-2 rounded-xl border px-3 py-2.5 text-sm font-medium transition-colors ${
                    paymentMethod === method ? 'border-emerald-600 bg-emerald-50 text-emerald-900' : 'border-slate-300 text-slate-700 hover:bg-slate-50'
                  }`}
                >
                  <input
                    type="radio"
                    name="payment-method"
                    value={method}
                    checked={paymentMethod === method}
                    onChange={() => setPaymentMethod(method)}
                    className="accent-emerald-700"
                  />
                  {paymentMethodLabel(method)}
                </label>
              ))}
            </div>
            {paymentMethod === 'QR' && (
              <p className="mt-2 text-xs text-slate-500">Chỉ xác nhận sau khi đã kiểm tra khách chuyển khoản thành công.</p>
            )}
          </fieldset>

          <div className="flex items-baseline justify-between">
            <span className="text-sm text-slate-600">Tổng tiền</span>
            <span className="text-2xl font-semibold tabular-nums text-slate-900" data-testid="cart-total">{formatCurrency(total)}</span>
          </div>
          <p className="text-xs text-slate-500">Giá và tổng tiền cuối cùng do hệ thống tính khi thanh toán.</p>

          {checkoutError && (
            <p role="alert" className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800">
              {checkoutError.message}
            </p>
          )}

          <Button className="h-12 w-full text-base" disabled={!canCheckout} onClick={() => setIsConfirming(true)}>
            Thanh toán
          </Button>
          {cart.length === 0 && <p className="text-center text-xs text-slate-500">Thêm sản phẩm để thanh toán.</p>}
        </div>
      </aside>

      {isConfirming && (
        <ConfirmDialog
          title="Xác nhận thanh toán"
          confirmLabel="Xác nhận thanh toán"
          pendingLabel="Đang thanh toán..."
          onClose={() => setIsConfirming(false)}
          onConfirm={runCheckout}
        >
          <p>
            {cart.length} sản phẩm · Thanh toán bằng <strong className="text-slate-900">{paymentMethodLabel(paymentMethod)}</strong>
          </p>
          <p className="text-2xl font-semibold tabular-nums text-slate-900" data-testid="confirm-total">{formatCurrency(total)}</p>
          {paymentMethod === 'QR' && <p>Chỉ xác nhận khi khách đã chuyển khoản thành công.</p>}
          {paymentMethod === 'CASH' && <p>Chỉ xác nhận khi đã nhận đủ tiền mặt.</p>}
        </ConfirmDialog>
      )}

      {completedOrder && (
        <Modal
          title="Thanh toán thành công"
          description={`Đơn ${completedOrder.orderCode}`}
          onClose={() => setCompletedOrder(null)}
          footer={
            <>
              <Link
                to={`/sales/${completedOrder.salesOrderId}`}
                className="inline-flex h-10 items-center rounded-xl border border-slate-300 bg-white px-4 text-sm font-semibold text-slate-700 transition-colors hover:bg-slate-50"
              >
                Xem chi tiết đơn
              </Link>
              <Button onClick={() => setCompletedOrder(null)}>Đơn hàng mới</Button>
            </>
          }
        >
          <dl className="grid grid-cols-2 gap-x-4 gap-y-2 text-sm">
            <dt className="text-slate-500">Mã đơn</dt>
            <dd className="font-mono text-xs text-slate-900">{completedOrder.orderCode}</dd>
            <dt className="text-slate-500">Thời gian</dt>
            <dd className="text-slate-900">{formatDateTime(completedOrder.createdAt)}</dd>
            <dt className="text-slate-500">Thanh toán</dt>
            <dd className="text-slate-900">{paymentMethodLabel(completedOrder.payment?.paymentMethod ?? null)}</dd>
            <dt className="text-slate-500">Trạng thái</dt>
            <dd className="text-slate-900">{orderStatusLabel(completedOrder.status)}</dd>
            <dt className="text-slate-500">Tổng tiền</dt>
            <dd className="font-semibold tabular-nums text-slate-900">{formatCurrency(completedOrder.totalAmount)}</dd>
          </dl>
          <ul className="mt-4 divide-y divide-slate-100 rounded-xl ring-1 ring-slate-200">
            {completedOrder.lines.map((line) => (
              <li key={line.salesOrderLineId} className="flex justify-between gap-3 px-3 py-2 text-sm">
                <span className="min-w-0 truncate">{line.productName}</span>
                <span className="whitespace-nowrap tabular-nums text-slate-600">
                  {formatQuantity(line.quantity)} {line.unitName}
                </span>
              </li>
            ))}
          </ul>
        </Modal>
      )}
    </div>
  )
}

export default PosPage
