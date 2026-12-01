import { useState } from 'react'
import { EmptyState, ErrorState, LoadingState } from '../ui/DataState'
import { Modal } from '../ui/Modal'
import { Pagination } from '../ui/Pagination'
import { Pill } from '../ui/Pill'
import { usePagedList } from '../../hooks/usePagedList'
import { listStockMovements } from '../../services/inventory/inventoryService'
import { formatDateOnly, formatDateTime, formatQuantity } from '../../utils/inventoryFormat'

const PAGE_SIZE = 10

interface MovementHistoryModalProps {
  productId: string
  productName: string
  onClose: () => void
}

/** Immutable stock movements of one product, newest first. */
export function MovementHistoryModal({ productId, productName, onClose }: MovementHistoryModalProps) {
  const [page, setPage] = useState(1)
  const { data, isLoading, error, reload } = usePagedList(
    () => listStockMovements({ productId, page, pageSize: PAGE_SIZE }),
    JSON.stringify([productId, page]),
  )

  return (
    <Modal title="Lịch sử nhập xuất" description={productName} onClose={onClose}>
      <div className="-mx-6 -my-5">
        {isLoading && !data ? (
          <LoadingState />
        ) : error ? (
          <ErrorState message={error.message} onRetry={error.status === 403 ? undefined : reload} />
        ) : !data || data.items.length === 0 ? (
          <EmptyState title="Chưa có giao dịch kho" />
        ) : (
          <>
            <ul className="max-h-96 divide-y divide-slate-100 overflow-y-auto">
              {data.items.map((movement) => {
                const isSale = movement.movementType === 'SALE'
                return (
                  <li key={movement.stockMovementId} className="flex items-center justify-between gap-4 px-6 py-3 text-sm">
                    <div className="min-w-0">
                      <p className="flex items-center gap-2">
                        <Pill tone={isSale ? 'info' : 'success'}>{isSale ? 'Bán hàng' : 'Nhập hàng'}</Pill>
                        <span className="truncate font-mono text-xs text-slate-600">{movement.lotCode ?? 'Không có lô'}</span>
                      </p>
                      <p className="mt-1 text-xs text-slate-500">
                        {formatDateTime(movement.createdAt)}
                        {movement.expiryDate ? ` · HSD ${formatDateOnly(movement.expiryDate)}` : ''}
                      </p>
                    </div>
                    <span className={`whitespace-nowrap font-semibold tabular-nums ${isSale ? 'text-rose-700' : 'text-emerald-700'}`}>
                      {isSale ? '−' : '+'}
                      {formatQuantity(movement.quantityChange)}
                    </span>
                  </li>
                )
              })}
            </ul>
            <Pagination page={data.page} totalPages={data.totalPages} totalItems={data.totalItems} onPageChange={setPage} />
          </>
        )}
      </div>
    </Modal>
  )
}
