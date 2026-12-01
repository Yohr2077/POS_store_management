import { useEffect, useState } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { Button } from '../../components/ui/Button'
import { ErrorState, LoadingState } from '../../components/ui/DataState'
import { PageHeader, Panel } from '../../components/ui/PageHeader'
import { Pill } from '../../components/ui/Pill'
import { toApiError, type ApiErrorInfo } from '../../services/apiErrors'
import { getSalesOrder } from '../../services/sales/salesService'
import type { SalesOrder } from '../../types/sales'
import { formatCurrency } from '../../utils/format'
import { formatDateOnly, formatDateTime, formatQuantity } from '../../utils/inventoryFormat'
import { orderStatusLabel, paymentMethodLabel } from '../../utils/salesLabels'

function SalesOrderDetailPage() {
  const { saleId = '' } = useParams()
  const navigate = useNavigate()
  const [loaded, setLoaded] = useState<{ id: string; order: SalesOrder | null; error: ApiErrorInfo | null } | null>(null)
  const [reloadToken, setReloadToken] = useState(0)

  useEffect(() => {
    let isCurrent = true
    getSalesOrder(saleId).then(
      (order) => {
        if (isCurrent) setLoaded({ id: `${saleId}#${reloadToken}`, order, error: null })
      },
      (reason: unknown) => {
        if (isCurrent) setLoaded({ id: `${saleId}#${reloadToken}`, order: null, error: toApiError(reason) })
      },
    )
    return () => {
      isCurrent = false
    }
  }, [saleId, reloadToken])

  const isLoading = loaded?.id !== `${saleId}#${reloadToken}`
  const back = (
    <Button variant="secondary" onClick={() => navigate('/sales')}>
      Lịch sử bán hàng
    </Button>
  )

  if (isLoading) {
    return (
      <>
        <PageHeader title="Chi tiết đơn hàng" actions={back} />
        <Panel>
          <LoadingState />
        </Panel>
      </>
    )
  }

  if (loaded?.error || !loaded?.order) {
    const error = loaded?.error
    return (
      <>
        <PageHeader title="Chi tiết đơn hàng" actions={back} />
        <Panel>
          <ErrorState
            message={error?.message ?? 'Không tìm thấy đơn hàng.'}
            onRetry={error && error.status !== 403 && error.status !== 404 ? () => setReloadToken((token) => token + 1) : undefined}
          />
        </Panel>
      </>
    )
  }

  const order = loaded.order
  return (
    <>
      <div className="print:hidden">
        <PageHeader
          title={`Đơn hàng ${order.orderCode}`}
          description={`${formatDateTime(order.createdAt)} · Người bán: ${order.employeeName ?? '—'}`}
          actions={
            <>
              {back}
              <Button onClick={() => window.print()}>In hóa đơn</Button>
            </>
          }
        />
        <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_20rem]">
          <Panel>
            <div className="overflow-x-auto">
              <table className="min-w-full text-left text-sm">
                <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wide text-slate-500">
                  <tr>
                    <th scope="col" className="px-5 py-3">SKU</th>
                    <th scope="col" className="px-5 py-3">Sản phẩm</th>
                    <th scope="col" className="px-5 py-3 text-right">Số lượng</th>
                    <th scope="col" className="px-5 py-3 text-right">Đơn giá</th>
                    <th scope="col" className="px-5 py-3 text-right">Thành tiền</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {order.lines.map((line) => (
                    <tr key={line.salesOrderLineId} className="align-top">
                      <td className="whitespace-nowrap px-5 py-3 font-mono text-xs text-slate-700">{line.sku}</td>
                      <td className="px-5 py-3">
                        <p className="font-medium text-slate-900">{line.productName}</p>
                        {line.lots.length > 0 && (
                          <ul aria-label={`Lô xuất của ${line.productName}`} className="mt-1 space-y-0.5 text-xs text-slate-500">
                            {line.lots.map((lot) => (
                              <li key={lot.lotId}>
                                Lô <span className="font-mono">{lot.lotCode ?? '—'}</span>
                                {lot.expiryDate ? ` · HSD ${formatDateOnly(lot.expiryDate)}` : ' · Không có HSD'}: {formatQuantity(lot.quantity)}
                              </li>
                            ))}
                          </ul>
                        )}
                      </td>
                      <td className="whitespace-nowrap px-5 py-3 text-right tabular-nums">
                        {formatQuantity(line.quantity)} {line.unitName}
                      </td>
                      <td className="whitespace-nowrap px-5 py-3 text-right tabular-nums">{formatCurrency(line.unitPrice)}</td>
                      <td className="whitespace-nowrap px-5 py-3 text-right font-medium tabular-nums">{formatCurrency(line.lineTotal)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </Panel>
          <Panel>
            <dl className="space-y-3 p-5 text-sm">
              <div className="flex justify-between gap-3">
                <dt className="text-slate-500">Trạng thái</dt>
                <dd><Pill tone={order.status === 'COMPLETED' ? 'success' : 'muted'}>{orderStatusLabel(order.status)}</Pill></dd>
              </div>
              <div className="flex justify-between gap-3">
                <dt className="text-slate-500">Tạm tính</dt>
                <dd className="tabular-nums">{formatCurrency(order.subtotal)}</dd>
              </div>
              <div className="flex justify-between gap-3 border-t border-slate-100 pt-3">
                <dt className="font-medium text-slate-700">Tổng tiền</dt>
                <dd className="text-lg font-semibold tabular-nums text-slate-900">{formatCurrency(order.totalAmount)}</dd>
              </div>
              <div className="flex justify-between gap-3 border-t border-slate-100 pt-3">
                <dt className="text-slate-500">Phương thức</dt>
                <dd>{paymentMethodLabel(order.payment?.paymentMethod ?? null)}</dd>
              </div>
              <div className="flex justify-between gap-3">
                <dt className="text-slate-500">Đã thanh toán</dt>
                <dd className="tabular-nums">{order.payment ? formatCurrency(order.payment.amount) : '—'}</dd>
              </div>
              <div className="flex justify-between gap-3">
                <dt className="text-slate-500">Thời điểm thanh toán</dt>
                <dd>{formatDateTime(order.payment?.paidAt ?? null)}</dd>
              </div>
            </dl>
          </Panel>
        </div>
      </div>
      <Receipt order={order} />
    </>
  )
}

/** Print-only receipt; hidden on screen. Uses only data returned by GET /sales/{id}. */
function Receipt({ order }: { order: SalesOrder }) {
  return (
    <section aria-label="Hóa đơn in" className="hidden text-[12px] leading-snug text-black print:mx-auto print:block print:max-w-[80mm]">
      <h2 className="text-center text-base font-bold">BaoMart</h2>
      <p className="text-center">HÓA ĐƠN BÁN HÀNG</p>
      <div className="mt-2 border-y border-dashed border-black py-1">
        <p>Mã đơn: {order.orderCode}</p>
        <p>Thời gian: {formatDateTime(order.createdAt)}</p>
        <p>Thu ngân: {order.employeeName ?? '—'}</p>
      </div>
      <table className="mt-1 w-full">
        <tbody>
          {order.lines.map((line) => (
            <tr key={line.salesOrderLineId} className="align-top">
              <td className="py-0.5">
                {line.productName}
                <br />
                {formatQuantity(line.quantity)} {line.unitName} × {formatCurrency(line.unitPrice)}
              </td>
              <td className="py-0.5 text-right">{formatCurrency(line.lineTotal)}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <div className="mt-1 border-t border-dashed border-black pt-1">
        <p className="flex justify-between font-bold">
          <span>Tổng cộng</span>
          <span>{formatCurrency(order.totalAmount)}</span>
        </p>
        <p className="flex justify-between">
          <span>Thanh toán</span>
          <span>{paymentMethodLabel(order.payment?.paymentMethod ?? null)}</span>
        </p>
      </div>
      <p className="mt-3 text-center">Cảm ơn quý khách!</p>
    </section>
  )
}

export default SalesOrderDetailPage
