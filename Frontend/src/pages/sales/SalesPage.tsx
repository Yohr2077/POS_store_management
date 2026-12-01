import { useState } from 'react'
import { Link } from 'react-router-dom'
import { EmptyState, ErrorState, LoadingState } from '../../components/ui/DataState'
import { PageHeader, Panel } from '../../components/ui/PageHeader'
import { Pagination } from '../../components/ui/Pagination'
import { Pill } from '../../components/ui/Pill'
import { usePagedList } from '../../hooks/usePagedList'
import { listSalesOrders } from '../../services/sales/salesService'
import { formatCurrency } from '../../utils/format'
import { formatDateTime } from '../../utils/inventoryFormat'
import { orderStatusLabel, paymentMethodLabel } from '../../utils/salesLabels'

const PAGE_SIZE = 20

function SalesPage() {
  const [page, setPage] = useState(1)
  const { data, isLoading, error, reload } = usePagedList(
    () => listSalesOrders({ page, pageSize: PAGE_SIZE }),
    JSON.stringify([page]),
  )

  return (
    <>
      <PageHeader
        title="Lịch sử bán hàng"
        description="Đơn hàng mới nhất ở đầu danh sách. Thu ngân chỉ thấy đơn do mình bán."
      />
      <Panel>
        {isLoading && !data ? (
          <LoadingState />
        ) : error ? (
          <ErrorState message={error.message} onRetry={error.status === 403 ? undefined : reload} />
        ) : !data || data.items.length === 0 ? (
          <EmptyState title="Chưa có đơn hàng nào" description="Đơn hàng xuất hiện sau khi thanh toán tại màn hình POS." />
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="min-w-full text-left text-sm">
                <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wide text-slate-500">
                  <tr>
                    <th scope="col" className="px-5 py-3">Mã đơn hàng</th>
                    <th scope="col" className="px-5 py-3">Thời gian</th>
                    <th scope="col" className="px-5 py-3">Người bán</th>
                    <th scope="col" className="px-5 py-3">Thanh toán</th>
                    <th scope="col" className="px-5 py-3 text-right">Tổng tiền</th>
                    <th scope="col" className="px-5 py-3">Trạng thái</th>
                    <th scope="col" className="px-5 py-3 text-right">Thao tác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {data.items.map((order) => (
                    <tr key={order.salesOrderId} className="transition-colors hover:bg-slate-50/70">
                      <td className="whitespace-nowrap px-5 py-3.5 font-mono text-xs text-slate-700">{order.orderCode}</td>
                      <td className="whitespace-nowrap px-5 py-3.5 text-slate-600">{formatDateTime(order.createdAt)}</td>
                      <td className="px-5 py-3.5 text-slate-600">{order.employeeName ?? '—'}</td>
                      <td className="px-5 py-3.5 text-slate-600">{paymentMethodLabel(order.paymentMethod)}</td>
                      <td className="whitespace-nowrap px-5 py-3.5 text-right font-medium tabular-nums text-slate-900">
                        {formatCurrency(order.totalAmount)}
                      </td>
                      <td className="px-5 py-3.5">
                        <Pill tone={order.status === 'COMPLETED' ? 'success' : 'muted'}>{orderStatusLabel(order.status)}</Pill>
                      </td>
                      <td className="px-5 py-3.5 text-right">
                        <Link
                          to={`/sales/${order.salesOrderId}`}
                          aria-label={`Xem đơn ${order.orderCode}`}
                          className="inline-flex h-8 items-center rounded-lg border border-slate-300 bg-white px-3 text-xs font-semibold text-slate-700 transition-colors hover:bg-slate-50 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-emerald-700"
                        >
                          Xem
                        </Link>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pagination page={data.page} totalPages={data.totalPages} totalItems={data.totalItems} onPageChange={setPage} />
          </>
        )}
      </Panel>
    </>
  )
}

export default SalesPage
