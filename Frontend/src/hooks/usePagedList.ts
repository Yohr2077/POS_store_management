import { useCallback, useEffect, useState } from 'react'
import { toApiError, type ApiErrorInfo } from '../services/apiErrors'
import type { PageResponse } from '../types/catalog'

interface PagedListState<T> {
  /** Last loaded page; kept while a newer request is in flight. */
  data: PageResponse<T> | null
  isLoading: boolean
  error: ApiErrorInfo | null
  reload: () => void
  /** Replaces one loaded item (e.g. after a status change) without reloading. */
  replaceItem: (predicate: (item: T) => boolean, next: T) => void
}

interface Completed<T> {
  requestKey: string
  data: PageResponse<T> | null
  error: ApiErrorInfo | null
}

/**
 * Loads one page whenever `key` changes. Loading is derived from whether the latest
 * request has completed, and results of superseded requests are ignored so a slow earlier
 * search cannot overwrite a newer one.
 */
export function usePagedList<T>(load: () => Promise<PageResponse<T>>, key: string): PagedListState<T> {
  const [reloadToken, setReloadToken] = useState(0)
  const [completed, setCompleted] = useState<Completed<T>>({ requestKey: '', data: null, error: null })
  const requestKey = `${key}#${reloadToken}`

  useEffect(() => {
    let isCurrent = true
    load().then(
      (data) => {
        if (isCurrent) setCompleted({ requestKey, data, error: null })
      },
      (reason: unknown) => {
        if (isCurrent) setCompleted({ requestKey, data: null, error: toApiError(reason) })
      },
    )
    return () => {
      isCurrent = false
    }
    // `load` is recreated on every render; `requestKey` captures everything it depends on.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [requestKey])

  const reload = useCallback(() => setReloadToken((token) => token + 1), [])
  const replaceItem = useCallback((predicate: (item: T) => boolean, next: T) => {
    setCompleted((current) =>
      current.data
        ? { ...current, data: { ...current.data, items: current.data.items.map((item) => (predicate(item) ? next : item)) } }
        : current,
    )
  }, [])

  const isLoading = completed.requestKey !== requestKey
  return {
    data: completed.data,
    isLoading,
    error: isLoading ? null : completed.error,
    reload,
    replaceItem,
  }
}
