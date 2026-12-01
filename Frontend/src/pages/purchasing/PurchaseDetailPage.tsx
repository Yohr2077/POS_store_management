import { useCallback, useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { ReceivingEditor, type ExpiryPolicies } from '../../components/purchasing/ReceivingEditor'
import { Button } from '../../components/ui/Button'
import { ConfirmDialog } from '../../components/ui/ConfirmDialog'
import { ErrorState, LoadingState } from '../../components/ui/DataState'
import { PageHeader, Panel } from '../../components/ui/PageHeader'
import { Pill } from '../../components/ui/Pill'
import { useToast } from '../../contexts/ToastContext'
import { toApiError, type ApiErrorInfo } from '../../services/apiErrors'
import { listCategories } from '../../services/catalog/categoryService'
import { getProduct } from '../../services/catalog/productService'
import { cancelPurchase, getPurchase } from '../../services/purchasing/purchaseService'
import {
  cancelDraftReceiving,
  cancelZeroReceipt,
  confirmReceiving,
  getReceiving,
} from '../../services/purchasing/receivingService'
import type { Purchase, Receiving } from '../../types/purchasing'
import { formatCurrency } from '../../utils/format'
import {
  formatDateOnly,
  formatDateTime,
  formatQuantity,
  getExpiryState,
  shortCode,
  sumQuantities,
} from '../../utils/inventoryFormat'
import {
  PURCHASE_STATUS_LABELS,
  RECEIVING_STATUS_LABELS,
  purchaseStatusTone,
  receivingStatusTone,
} from '../../utils/statusLabels'

type PendingAction = 'cancel-purchase' | 'cancel-receiving' | 'cancel-zero' | 'confirm' | null

/**
 * Reads RequiresExpiryDate per product: product -> category. Categories need
 * ManageProducts; when either call fails the policy is unknown (null).
 */
async function loadExpiryPolicies(purchase: Purchase): Promise<ExpiryPolicies> {
  try {
    const [categories, products] = await Promise.all([
      listCategories({ page: 1, pageSize: 100 }),
      Promise.all(purchase.lines.map((line) => getProduct(line.productId))),
    ])
    const requiresByCategory = new Map(categories.items.map((category) => [category.categoryId, category.requiresExpiryDate]))
    const policies = new Map<string, boolean>()
    for (const product of products) {
      const requires = requiresByCategory.get(product.categoryId)
      if (requires === undefined) return null
      policies.set(product.productId, requires)
    }
    return policies
  } catch {
    return null
  }
}

function PurchaseDetailPage() {
  const { purchaseId = '' } = useParams()
  const navigate = useNavigate()
  const { showSuccess, showError } = useToast()
  const [purchase, setPurchase] = useState<Purchase | null>(null)
  const [receiving, setReceiving] = useState<Receiving | null>(null)
  const [error, setError] = useState<ApiErrorInfo | null>(null)
  const [reloadToken, setReloadToken] = useState(0)
  const [isEditingReceiving, setIsEditingReceiving] = useState(false)
  const [expiryPolicies, setExpiryPolicies] = useState<ExpiryPolicies | undefined>(undefined)
  const [pendingAction, setPendingAction] = useState<PendingAction>(null)

  useEffect(() => {
    let isCurrent = true
    getPurchase(purchaseId)
      .then(async (loaded) => {
        const loadedReceiving = loaded.receivingId ? await getReceiving(loaded.receivingId) : null
        if (!isCurrent) return
        setPurchase(loaded)
        setReceiving(loadedReceiving)
        setError(null)
      })
      .catch((reason: unknown) => {
        if (isCurrent) setError(toApiError(reason))
      })
    return () => {
      isCurrent = false
    }
  }, [purchaseId, reloadToken])

  const reload = useCallback(() => setReloadToken((token) => token + 1), [])

  async function openReceivingEditor() {
    if (!purchase) return
    setIsEditingReceiving(true)
    if (expiryPolicies === undefined) {
      setExpiryPolicies(await loadExpiryPolicies(purchase))
    }
  }

  async function runAction(action: () => Promise<unknown>, successMessage: string) {
    try {
      await action()
      showSuccess(successMessage)
      setPendingAction(null)
      reload()
    } catch (reason) {
      showError(toApiError(reason).message)
      setPendingAction(null)
      reload()
    }
  }

  if (error) {
    return (
      <>
        <PageHeader title="Phiếu mua hàng" />
        <Panel>
          <ErrorState message={error.message} onRetry={error.status === 403 || error.status === 404 ? undefined : () => {
            setError(null)
            reload()
          }} />
        </Panel>
      </>
    )
  }

  if (!purchase) {
    return (
      <>
        <PageHeader title="Phiếu mua hàng" />
        <Panel>
          <LoadingState />
        </Panel>
      </>
    )
  }

  const code = shortCode('PO', purchase.purchaseId)
  const isDraft = purchase.status === 'DRAFT'
  const hasActiveReceiving = receiving !== null && receiving.status !== 'CANCELLED'
  const canEditPurchase = isDraft && !hasActiveReceiving
  const draftReceiving = isDraft && receiving?.status === 'DRAFT' ? receiving : null
  const receivedTotal = receiving ? sumQuantities(receiving.lines.map((line) => line.actualReceivedQuantity)) : 0

  return (
    <>
      <PageHeader
        title={`Phiếu mua hàng ${code}`}
        description={`${purchase.supplierName} · Tạo lúc ${formatDateTime(purchase.createdAt)}`}
        actions={
          <>
            <Button variant="secondary" onClick={() => navigate('/purchasing')}>
              Danh sách phiếu
            </Button>
            {canEditPurchase && (
              <>
                <Button variant="secondary" onClick={() => navigate(`/purchasing/${purchase.purchaseId}/edit`)}>
                  Sửa phiếu
                </Button>
                <Button variant="danger" onClick={() => setPendingAction('cancel-purchase')}>
                  Hủy phiếu mua hàng
                </Button>
              </>
            )}
          </>
        }
      />

      <div className="space-y-6">
        <Panel>
          <div className="flex flex-wrap items-center gap-x-8 gap-y-3 border-b border-slate-100 px-5 py-4 text-sm">
            <div>
              <p className="text-xs text-slate-500">Trạng thái</p>
              <Pill tone={purchaseStatusTone(purchase.status)}>{PURCHASE_STATUS_LABELS[purchase.status] ?? purchase.status}</Pill>
            </div>
            <div>
              <p className="text-xs text-slate-500">Nhà cung cấp</p>
              <p className="font-medium text-slate-900">{purchase.supplierName}</p>
            </div>
            <div>
              <p className="text-xs text-slate-500">Tổng tiền</p>
              <p className="font-semibold tabular-nums text-slate-900">{formatCurrency(purchase.totalAmount)}</p>
            </div>
          </div>
          <div className="overflow-x-auto">
            <table className="min-w-full text-left text-sm">
              <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wide text-slate-500">
                <tr>
                  <th scope="col" className="px-5 py-3">SKU</th>
                  <th scope="col" className="px-5 py-3">Sản phẩm</th>
                  <th scope="col" className="px-5 py-3 text-right">Số lượng đặt</th>
                  <th scope="col" className="px-5 py-3 text-right">Đơn giá</th>
                  <th scope="col" className="px-5 py-3 text-right">Thành tiền</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {purchase.lines.map((line) => (
                  <tr key={line.purchaseLineId}>
                    <td className="whitespace-nowrap px-5 py-3 font-mono text-xs text-slate-700">{line.sku}</td>
                    <td className="px-5 py-3 font-medium text-slate-900">{line.productName}</td>
                    <td className="px-5 py-3 text-right tabular-nums">{formatQuantity(line.orderedQuantity)}</td>
                    <td className="px-5 py-3 text-right tabular-nums">{formatCurrency(line.unitCost)}</td>
                    <td className="px-5 py-3 text-right font-medium tabular-nums">{formatCurrency(line.lineTotal)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Panel>

        <Panel>
          <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-100 px-5 py-4">
            <div className="flex items-center gap-3">
              <h2 className="text-base font-semibold text-slate-900">Nhận hàng</h2>
              {receiving && (
                <Pill tone={receivingStatusTone(receiving.status)}>
                  {RECEIVING_STATUS_LABELS[receiving.status] ?? receiving.status}
                </Pill>
              )}
            </div>
            {!isEditingReceiving && (
              <div className="flex flex-wrap gap-2">
                {canEditPurchase && <Button onClick={openReceivingEditor}>Tạo phiếu nhận hàng</Button>}
                {draftReceiving && (
                  <>
                    <Button variant="secondary" onClick={openReceivingEditor}>
                      Sửa số lượng nhận
                    </Button>
                    <Button variant="danger" onClick={() => setPendingAction('cancel-receiving')}>
                      Hủy phiếu nhận
                    </Button>
                    {receivedTotal > 0 ? (
                      <Button onClick={() => setPendingAction('confirm')}>Xác nhận nhận hàng</Button>
                    ) : (
                      <Button variant="danger" onClick={() => setPendingAction('cancel-zero')}>
                        Không nhận hàng – hủy phiếu mua
                      </Button>
                    )}
                  </>
                )}
              </div>
            )}
          </div>

          <div className="p-5">
            {isEditingReceiving ? (
              expiryPolicies === undefined ? (
                <LoadingState label="Đang tải quy định hạn sử dụng..." />
              ) : (
                <ReceivingEditor
                  purchase={purchase}
                  receiving={draftReceiving}
                  expiryPolicies={expiryPolicies}
                  onCancel={() => setIsEditingReceiving(false)}
                  onSaved={() => {
                    setIsEditingReceiving(false)
                    reload()
                  }}
                />
              )
            ) : !receiving ? (
              <p className="text-sm text-slate-500">
                {isDraft ? 'Chưa có phiếu nhận hàng. Tạo phiếu nhận để ghi số lượng thực nhận theo lô.' : 'Phiếu mua hàng này không có phiếu nhận hàng.'}
              </p>
            ) : (
              <ReceivingSummary receiving={receiving} total={receivedTotal} canCreateNew={canEditPurchase} />
            )}
          </div>
        </Panel>
      </div>

      {pendingAction === 'confirm' && draftReceiving && (
        <ConfirmDialog
          title="Xác nhận nhận hàng"
          confirmLabel="Xác nhận nhận hàng"
          pendingLabel="Đang xác nhận..."
          onClose={() => setPendingAction(null)}
          onConfirm={() =>
            runAction(() => confirmReceiving(draftReceiving.receivingId), 'Đã xác nhận nhận hàng. Tồn kho đã được cập nhật.')
          }
        >
          <p>
            Nhập <strong className="text-slate-900">{formatQuantity(receivedTotal)}</strong> đơn vị vào kho từ phiếu {code}.
          </p>
          <p>Sau khi xác nhận, phiếu nhận hàng và phiếu mua hàng không thể sửa hoặc hủy.</p>
        </ConfirmDialog>
      )}
      {pendingAction === 'cancel-receiving' && draftReceiving && (
        <ConfirmDialog
          title="Hủy phiếu nhận hàng"
          confirmLabel="Hủy phiếu nhận"
          tone="danger"
          onClose={() => setPendingAction(null)}
          onConfirm={() => runAction(() => cancelDraftReceiving(draftReceiving.receivingId), 'Đã hủy phiếu nhận hàng.')}
        >
          <p>Phiếu nhận hàng nháp sẽ bị hủy. Phiếu mua hàng vẫn giữ trạng thái nháp để tạo phiếu nhận mới.</p>
        </ConfirmDialog>
      )}
      {pendingAction === 'cancel-zero' && draftReceiving && (
        <ConfirmDialog
          title="Không nhận hàng"
          confirmLabel="Hủy phiếu mua hàng"
          tone="danger"
          onClose={() => setPendingAction(null)}
          onConfirm={() => runAction(() => cancelZeroReceipt(draftReceiving.receivingId), 'Đã hủy phiếu mua hàng vì không nhận hàng.')}
        >
          <p>Tổng số lượng thực nhận bằng 0. Phiếu nhận hàng và phiếu mua hàng {code} sẽ bị hủy; tồn kho không thay đổi.</p>
        </ConfirmDialog>
      )}
      {pendingAction === 'cancel-purchase' && (
        <ConfirmDialog
          title="Hủy phiếu mua hàng"
          confirmLabel="Hủy phiếu"
          tone="danger"
          onClose={() => setPendingAction(null)}
          onConfirm={() => runAction(() => cancelPurchase(purchase.purchaseId), 'Đã hủy phiếu mua hàng.')}
        >
          <p>Phiếu {code} sẽ chuyển sang trạng thái đã hủy và không thể nhận hàng.</p>
        </ConfirmDialog>
      )}
    </>
  )
}

function ReceivingSummary({ receiving, total, canCreateNew }: { receiving: Receiving; total: number; canCreateNew: boolean }) {
  return (
    <div className="space-y-4">
      <div className="flex flex-wrap gap-x-8 gap-y-2 text-sm text-slate-600">
        <span>Tạo lúc {formatDateTime(receiving.createdAt)}</span>
        {receiving.confirmedAt && <span>Xác nhận lúc {formatDateTime(receiving.confirmedAt)}</span>}
        <span>
          Tổng thực nhận: <strong className="tabular-nums text-slate-900" data-testid="receiving-summary-total">{formatQuantity(total)}</strong>
        </span>
      </div>
      {receiving.status === 'CONFIRMED' && (
        <p className="rounded-xl bg-emerald-50 px-4 py-3 text-sm text-emerald-900 ring-1 ring-emerald-200">
          Đã xác nhận nhận hàng và cập nhật tồn kho. Phiếu đã xác nhận không thể sửa hoặc hủy.{' '}
          <Link to="/inventory" className="font-semibold underline-offset-2 hover:underline">Xem tồn kho</Link>
        </p>
      )}
      {receiving.status === 'CANCELLED' && (
        <p className="rounded-xl bg-slate-50 px-4 py-3 text-sm text-slate-600 ring-1 ring-slate-200">
          Phiếu nhận hàng gần nhất đã bị hủy.{canCreateNew ? ' Bạn có thể tạo phiếu nhận hàng mới.' : ''}
        </p>
      )}
      {receiving.lines.length === 0 ? (
        receiving.status === 'DRAFT' && (
          <p className="text-sm text-slate-500">Chưa ghi nhận số lượng nào. Nếu không nhận hàng, hãy hủy phiếu mua hàng.</p>
        )
      ) : (
        <div className="overflow-x-auto rounded-xl ring-1 ring-slate-200">
          <table className="min-w-full text-left text-sm">
            <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wide text-slate-500">
              <tr>
                <th scope="col" className="px-4 py-2.5">Sản phẩm</th>
                <th scope="col" className="px-4 py-2.5">Mã lô</th>
                <th scope="col" className="px-4 py-2.5">Hạn sử dụng</th>
                <th scope="col" className="px-4 py-2.5 text-right">Thực nhận</th>
                <th scope="col" className="px-4 py-2.5 text-right">Đặt</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {receiving.lines.map((line) => (
                <tr key={line.receivingLineId}>
                  <td className="px-4 py-2.5">
                    <p className="font-medium text-slate-900">{line.productName}</p>
                    <p className="font-mono text-xs text-slate-500">{line.sku}</p>
                  </td>
                  <td className="px-4 py-2.5 font-mono text-xs">{line.lotCode ?? '—'}</td>
                  <td className="px-4 py-2.5">
                    {line.expiryDate ? (
                      <span className="flex items-center gap-2">
                        {formatDateOnly(line.expiryDate)}
                        {getExpiryState(line.expiryDate) === 'expired' && <Pill tone="danger">Hết hạn</Pill>}
                      </span>
                    ) : (
                      <span className="text-slate-500">Không có HSD</span>
                    )}
                  </td>
                  <td className="px-4 py-2.5 text-right tabular-nums">{formatQuantity(line.actualReceivedQuantity)}</td>
                  <td className="px-4 py-2.5 text-right tabular-nums text-slate-500">{formatQuantity(line.orderedQuantity)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  )
}

export default PurchaseDetailPage
