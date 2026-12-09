import { useCallback, useEffect, useState } from 'react'
import { api, message, statusOf } from './api'

export function useApi<T>(path: string) {
  const [result, setResult] = useState<{
    path: string
    revision: number
    data: T | null
    error: string
    status: number
  } | null>(null)
  const [revision, setRevision] = useState(0)
  const refresh = useCallback(() => setRevision((value) => value + 1), [])
  useEffect(() => {
    const controller = new AbortController()
    api
      .get<T>(path, controller.signal)
      .then((data) => {
        if (!controller.signal.aborted) setResult({ path, revision, data, error: '', status: 200 })
      })
      .catch((error) => {
        if (controller.signal.aborted) return
        setResult({ path, revision, data: null, error: message(error), status: statusOf(error) })
      })
    return () => controller.abort()
  }, [path, revision])
  const samePath = result?.path === path
  const current = samePath && result.revision === revision
  return {
    data: samePath ? result.data : null,
    error: current ? result.error : '',
    status: current ? result.status : 0,
    loading: !samePath || (!current && result.data === null),
    refreshing: samePath && !current,
    refresh,
  }
}

export type Query<T> = ReturnType<typeof useApi<T>>
