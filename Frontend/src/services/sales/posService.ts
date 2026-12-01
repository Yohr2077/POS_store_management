import { apiClient } from '../apiClient'
import { toParams } from '../catalog/queryParams'
import type { PageResponse } from '../../types/catalog'
import type { PosProduct, PosProductQuery } from '../../types/sales'

/** Active products with price and sellable stock (policy AccessPOS). */
export async function listPosProducts(query: PosProductQuery = {}): Promise<PageResponse<PosProduct>> {
  const { data } = await apiClient.get<PageResponse<PosProduct>>('/pos/products', { params: toParams(query) })
  return data
}
