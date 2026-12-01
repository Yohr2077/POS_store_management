import { apiClient } from '../apiClient'
import type {
  Category,
  CategoryCreateInput,
  CategoryUpdateInput,
  PageQuery,
  PageResponse,
} from '../../types/catalog'
import { toParams } from './queryParams'

const CATEGORIES_ENDPOINT = '/categories'

export async function listCategories(query: PageQuery = {}): Promise<PageResponse<Category>> {
  const { data } = await apiClient.get<PageResponse<Category>>(CATEGORIES_ENDPOINT, {
    params: toParams(query),
  })
  return data
}

/** The create contract has no RequiresExpiryDate; new categories start with false. */
export async function createCategory(input: CategoryCreateInput): Promise<Category> {
  const { data } = await apiClient.post<Category>(CATEGORIES_ENDPOINT, input)
  return data
}

export async function updateCategory(
  categoryId: string,
  input: CategoryUpdateInput,
): Promise<Category> {
  const { data } = await apiClient.put<Category>(
    `${CATEGORIES_ENDPOINT}/${encodeURIComponent(categoryId)}`,
    input,
  )
  return data
}

export async function setCategoryActive(
  categoryId: string,
  isActive: boolean,
): Promise<Category> {
  const { data } = await apiClient.patch<Category>(
    `${CATEGORIES_ENDPOINT}/${encodeURIComponent(categoryId)}/status`,
    { isActive },
  )
  return data
}
