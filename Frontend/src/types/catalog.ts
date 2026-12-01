/** Paged response returned by the catalog endpoints (CatalogPageResponse<T>). */
export interface PageResponse<T> {
  items: T[]
  page: number
  pageSize: number
  totalItems: number
  totalPages: number
}

export interface PageQuery {
  page?: number
  pageSize?: number
  search?: string
  isActive?: boolean
}

export interface Category {
  categoryId: string
  name: string
  description: string | null
  requiresExpiryDate: boolean
  isActive: boolean
}

export interface CategoryCreateInput {
  name: string
  description: string | null
}

export interface CategoryUpdateInput extends CategoryCreateInput {
  requiresExpiryDate: boolean
}

export interface Product {
  productId: string
  sku: string
  barcode: string | null
  name: string
  description: string | null
  categoryId: string
  categoryName: string
  sellingPrice: number
  unitName: string | null
  isActive: boolean
}

export interface ProductQuery extends PageQuery {
  categoryId?: string
}

export interface ProductInput {
  sku: string
  barcode: string | null
  name: string
  description: string | null
  unitName: string
  categoryId: string
  sellingPrice: number
}

export interface Supplier {
  supplierId: string
  name: string
  contactName: string | null
  phoneNumber: string | null
  email: string | null
  address: string | null
  isActive: boolean
}

export interface SupplierInput {
  name: string
  contactName: string | null
  phoneNumber: string | null
  email: string | null
  address: string | null
}
