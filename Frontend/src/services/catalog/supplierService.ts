import { apiClient } from '../apiClient'
import type { PageQuery, PageResponse, Supplier, SupplierInput } from '../../types/catalog'
import { toParams } from './queryParams'

const SUPPLIERS_ENDPOINT = '/suppliers'

export async function listSuppliers(query: PageQuery = {}): Promise<PageResponse<Supplier>> {
  const { data } = await apiClient.get<PageResponse<Supplier>>(SUPPLIERS_ENDPOINT, {
    params: toParams(query),
  })
  return data
}

export async function createSupplier(input: SupplierInput): Promise<Supplier> {
  const { data } = await apiClient.post<Supplier>(SUPPLIERS_ENDPOINT, input)
  return data
}

export async function updateSupplier(supplierId: string, input: SupplierInput): Promise<Supplier> {
  const { data } = await apiClient.put<Supplier>(
    `${SUPPLIERS_ENDPOINT}/${encodeURIComponent(supplierId)}`,
    input,
  )
  return data
}

export async function setSupplierActive(supplierId: string, isActive: boolean): Promise<Supplier> {
  const { data } = await apiClient.patch<Supplier>(
    `${SUPPLIERS_ENDPOINT}/${encodeURIComponent(supplierId)}/status`,
    { isActive },
  )
  return data
}
