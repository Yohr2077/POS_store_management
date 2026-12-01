/** Drops empty values and trims strings so only meaningful filters reach the API. */
export function toParams(query: object): Record<string, unknown> {
  const params: Record<string, unknown> = {}
  for (const [key, value] of Object.entries(query)) {
    if (value === undefined || value === null) {
      continue
    }
    if (typeof value === 'string') {
      const trimmed = value.trim()
      if (trimmed) {
        params[key] = trimmed
      }
      continue
    }
    params[key] = value
  }
  return params
}
