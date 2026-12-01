import type { AxiosAdapter } from 'axios'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { apiClient } from '../apiClient'
import { listPosProducts } from './posService'
import { checkout, getSalesOrder, listSalesOrders } from './salesService'

describe('sales API services', () => {
  let originalAdapter: typeof apiClient.defaults.adapter
  const requests: Array<{ method?: string; url?: string; params?: unknown; data?: unknown }> = []

  beforeEach(() => {
    originalAdapter = apiClient.defaults.adapter
    requests.length = 0
    const adapter: AxiosAdapter = async (config) => {
      requests.push({ method: config.method, url: config.url, params: config.params, data: config.data })
      return { data: {}, status: 200, statusText: 'OK', headers: {}, config }
    }
    apiClient.defaults.adapter = adapter
  })

  afterEach(() => {
    apiClient.defaults.adapter = originalAdapter
  })

  it('sends only productId, quantity and paymentMethod to checkout', async () => {
    const lineWithExtras = { productId: 'p1', quantity: 2, unitPrice: 1, lineTotal: 2 }
    await checkout({ lines: [lineWithExtras], paymentMethod: 'CASH' })

    expect(requests).toHaveLength(1)
    expect(requests[0].method).toBe('post')
    expect(requests[0].url).toBe('/sales/checkout')
    expect(JSON.parse(requests[0].data as string)).toEqual({
      lines: [{ productId: 'p1', quantity: 2 }],
      paymentMethod: 'CASH',
    })
  })

  it('uses the POS and sales endpoints with their documented query parameters', async () => {
    await listPosProducts({ page: 2, pageSize: 20, search: ' sữa ' })
    await listPosProducts({ page: 1, pageSize: 20, barcode: '893' })
    await listSalesOrders({ page: 3, pageSize: 20 })
    await getSalesOrder('order-1')

    expect(requests.map((request) => [request.url, request.params])).toEqual([
      ['/pos/products', { page: 2, pageSize: 20, search: 'sữa' }],
      ['/pos/products', { page: 1, pageSize: 20, barcode: '893' }],
      ['/sales', { page: 3, pageSize: 20 }],
      ['/sales/order-1', undefined],
    ])
  })
})
