import { useEffect, useState } from 'react'

export function useDebouncedValue<T>(value: T, delayMilliseconds = 300): T {
  const [debounced, setDebounced] = useState(value)

  useEffect(() => {
    const timer = setTimeout(() => setDebounced(value), delayMilliseconds)
    return () => clearTimeout(timer)
  }, [value, delayMilliseconds])

  return debounced
}
