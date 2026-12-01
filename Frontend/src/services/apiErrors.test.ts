import { describe, expect, it } from 'vitest'
import { toApiError } from './apiErrors'
import { parsePrice } from '../utils/format'

describe('toApiError', () => {
  it('maps known Backend titles to friendly messages and fields', () => {
    expect(
      toApiError({ response: { status: 409, data: { title: 'A product with this SKU already exists.' } } }),
    ).toEqual({ status: 409, message: 'SKU đã được dùng cho sản phẩm khác.', field: 'sku' })
    expect(
      toApiError({ response: { status: 409, data: { title: 'A product with this barcode already exists.' } } }).field,
    ).toBe('barcode')
  })

  it('uses status-based messages and never exposes Backend details', () => {
    const forbidden = toApiError({ response: { status: 403, data: {} } })
    expect(forbidden.message).toBe('Bạn không có quyền thực hiện thao tác này.')

    const server = toApiError({
      response: { status: 500, data: { title: 'NullReferenceException at Foo.Bar()', detail: 'stack trace' } },
    })
    expect(server.message).toBe('Hệ thống đang gặp sự cố. Vui lòng thử lại sau.')
    expect(server.message).not.toContain('Exception')
  })

  it('reports network failures without a response', () => {
    expect(toApiError(new Error('Network Error')).status).toBeNull()
    expect(toApiError({ message: 'timeout' }).message).toContain('Không thể kết nối')
  })
})

describe('parsePrice', () => {
  it('accepts non-negative numbers with up to 2 decimals', () => {
    expect(parsePrice('25000')).toBe(25000)
    expect(parsePrice(' 12500.5 ')).toBe(12500.5)
    expect(parsePrice('0,99')).toBe(0.99)
    expect(parsePrice('0')).toBe(0)
  })

  it('rejects negatives, thousands separators, extra decimals and huge values', () => {
    for (const input of ['-1', '1.000.000', '12.345', 'abc', '', '99999999999999']) {
      expect(parsePrice(input)).toBeNull()
    }
  })
})
