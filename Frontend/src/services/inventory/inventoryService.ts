import { apiClient } from '../apiClient'
import { toParams } from '../catalog/queryParams'
import type { PageResponse } from '../../types/catalog'
import type { InventoryItem, InventoryQuery, MovementQuery, StockMovement } from '../../types/inventory'

export async function listInventory(query: InventoryQuery = {}): Promise<PageResponse<InventoryItem>> {
  const { data } = await apiClient.get<PageResponse<InventoryItem>>('/inventory', { params: toParams(query) })
  return data
}

export async function listStockMovements(query: MovementQuery = {}): Promise<PageResponse<StockMovement>> {
  const { data } = await apiClient.get<PageResponse<StockMovement>>('/inventory/transactions', {
    params: toParams(query),
  })
  return data
}
