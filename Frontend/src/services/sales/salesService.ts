import { apiClient } from '../apiClient'
import { toParams } from '../catalog/queryParams'
import type { PageResponse } from '../../types/catalog'
import type { CheckoutInput, SalesOrder, SalesOrderListItem, SalesOrderQuery } from '../../types/sales'

/**
 * Creates a COMPLETED sale with its full payment. Never retried automatically: after a
 * network error the order may already exist.
 */
export async function checkout(input: CheckoutInput): Promise<SalesOrder> {
  const { data } = await apiClient.post<SalesOrder>('/sales/checkout', {
    lines: input.lines.map((line) => ({ productId: line.productId, quantity: line.quantity })),
    paymentMethod: input.paymentMethod,
  })
  return data
}

/** Newest first. The Backend limits cashiers to their own orders. */
export async function listSalesOrders(query: SalesOrderQuery = {}): Promise<PageResponse<SalesOrderListItem>> {
  const { data } = await apiClient.get<PageResponse<SalesOrderListItem>>('/sales', { params: toParams(query) })
  return data
}

export async function getSalesOrder(salesOrderId: string): Promise<SalesOrder> {
  const { data } = await apiClient.get<SalesOrder>(`/sales/${encodeURIComponent(salesOrderId)}`)
  return data
}
