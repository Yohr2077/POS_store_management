import { apiClient } from '../apiClient'
import { toParams } from '../catalog/queryParams'
import type { PageResponse } from '../../types/catalog'
import type { Purchase, PurchaseInput, PurchaseListItem, PurchaseQuery } from '../../types/purchasing'

const PURCHASES_ENDPOINT = '/purchases'

export async function listPurchases(query: PurchaseQuery = {}): Promise<PageResponse<PurchaseListItem>> {
  const { data } = await apiClient.get<PageResponse<PurchaseListItem>>(PURCHASES_ENDPOINT, {
    params: toParams(query),
  })
  return data
}

export async function getPurchase(purchaseId: string): Promise<Purchase> {
  const { data } = await apiClient.get<Purchase>(`${PURCHASES_ENDPOINT}/${encodeURIComponent(purchaseId)}`)
  return data
}

export async function createPurchase(input: PurchaseInput): Promise<Purchase> {
  const { data } = await apiClient.post<Purchase>(PURCHASES_ENDPOINT, input)
  return data
}

/** Replaces supplier and lines of a DRAFT purchase without an active receiving. */
export async function updatePurchase(purchaseId: string, input: PurchaseInput): Promise<Purchase> {
  const { data } = await apiClient.put<Purchase>(`${PURCHASES_ENDPOINT}/${encodeURIComponent(purchaseId)}`, input)
  return data
}

/** The status endpoint only accepts CANCELLED (policy ConfirmReceiving). */
export async function cancelPurchase(purchaseId: string): Promise<Purchase> {
  const { data } = await apiClient.patch<Purchase>(
    `${PURCHASES_ENDPOINT}/${encodeURIComponent(purchaseId)}/status`,
    { status: 'CANCELLED' },
  )
  return data
}
