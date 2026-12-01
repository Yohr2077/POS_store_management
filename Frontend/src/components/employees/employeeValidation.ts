/**
 * Client-side checks that mirror the Backend rules, so most mistakes are caught before a request:
 * - FullName: required, at most 150 characters (CreateEmployeeRequest / UpdateEmployeeRequest).
 * - PhoneNumber: optional, at most 20 characters.
 * - Email: at most 254 characters and a valid address (the Backend trims and lower-cases it).
 * - Password (ADR-019): 15-128 printable ASCII characters, no spaces.
 * The Backend validates again and remains authoritative.
 */
const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
const PASSWORD_PATTERN = /^[\x21-\x7E]{15,128}$/

export const PASSWORD_HINT = '15–128 ký tự ASCII in được (chữ, số, ký hiệu), không có khoảng trắng.'

export function validateFullName(value: string): string | undefined {
  const trimmed = value.trim()
  if (!trimmed) return 'Vui lòng nhập họ tên.'
  if (trimmed.length > 150) return 'Họ tên tối đa 150 ký tự.'
  return undefined
}

export function validatePhoneNumber(value: string | null): string | undefined {
  return value && value.length > 20 ? 'Số điện thoại tối đa 20 ký tự.' : undefined
}

export function validateEmail(value: string): string | undefined {
  const trimmed = value.trim()
  if (!trimmed) return 'Vui lòng nhập email.'
  if (trimmed.length > 254 || !EMAIL_PATTERN.test(trimmed)) return 'Email không hợp lệ.'
  return undefined
}

export function validatePassword(value: string): string | undefined {
  if (!value) return 'Vui lòng nhập mật khẩu.'
  if (!PASSWORD_PATTERN.test(value)) return 'Mật khẩu không đạt yêu cầu: ' + PASSWORD_HINT
  return undefined
}

export function validatePasswordConfirmation(password: string, confirmation: string): string | undefined {
  return password !== confirmation ? 'Mật khẩu nhập lại không khớp.' : undefined
}
