import { describe, expect, it } from 'vitest'
import { getExpiryState, lineTotal, parseQuantity, shortCode, storeToday, sumAmounts, sumQuantities } from './inventoryFormat'

describe('inventory and purchasing helpers', () => {
  it('uses the Asia/Ho_Chi_Minh date (UTC+7)', () => {
    expect(storeToday(new Date('2026-12-01T16:59:59Z'))).toBe('2026-12-01')
    expect(storeToday(new Date('2026-12-01T17:00:00Z'))).toBe('2026-12-02')
  })

  it('classifies expiry: today is still valid, before today is expired', () => {
    expect(getExpiryState('2026-12-01', '2026-12-01')).toBe('valid')
    expect(getExpiryState('2026-11-30', '2026-12-01')).toBe('expired')
    expect(getExpiryState(null, '2026-12-01')).toBe('none')
  })

  it('rounds line totals to 2 decimals away from zero like the Backend', () => {
    expect(lineTotal(1.555, 3.33)).toBe(5.18)
    expect(lineTotal(0.5, 0.01)).toBe(0.01)
    expect(lineTotal(2.5, 12500)).toBe(31250)
    expect(sumAmounts([0.1, 0.2])).toBe(0.3)
    expect(sumQuantities([0.1, 0.2, 1.005])).toBe(1.305)
  })

  it('parses quantities with up to 3 decimals', () => {
    expect(parseQuantity('2,5')).toBe(2.5)
    expect(parseQuantity('0.001')).toBe(0.001)
    expect(parseQuantity('0')).toBeNull()
    expect(parseQuantity('0', { allowZero: true })).toBe(0)
    expect(parseQuantity('1.0001')).toBeNull()
    expect(parseQuantity('-1')).toBeNull()
  })

  it('builds a short readable code from a GUID', () => {
    expect(shortCode('PO', '0b0b0b0b-1234-4000-8000-000000000001')).toBe('PO-0B0B0B0B')
  })
})
