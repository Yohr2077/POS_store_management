import { apiClient } from '../apiClient'
import type { PageResponse, Product, ProductInput, ProductQuery } from '../../types/catalog'
import { toParams } from './queryParams'

const PRODUCTS_ENDPOINT = '/products'

export async function listProducts(query: ProductQuery = {}): Promise<PageResponse<Product>> {
  const { data } = await apiClient.get<PageResponse<Product>>(PRODUCTS_ENDPOINT, {
    params: toParams(query),
  })
  return data
}

export async function getProduct(productId: string): Promise<Product> {
  const { data } = await apiClient.get<Product>(`${PRODUCTS_ENDPOINT}/${encodeURIComponent(productId)}`)
  return data
}

export async function createProduct(input: ProductInput): Promise<Product> {
  const { data } = await apiClient.post<Product>(PRODUCTS_ENDPOINT, input)
  return data
}

export async function updateProduct(productId: string, input: ProductInput): Promise<Product> {
  const { data } = await apiClient.put<Product>(
    `${PRODUCTS_ENDPOINT}/${encodeURIComponent(productId)}`,
    input,
  )
  return data
}

export async function setProductActive(productId: string, isActive: boolean): Promise<Product> {
  const { data } = await apiClient.patch<Product>(
    `${PRODUCTS_ENDPOINT}/${encodeURIComponent(productId)}/status`,
    { isActive },
  )
  return data
}
