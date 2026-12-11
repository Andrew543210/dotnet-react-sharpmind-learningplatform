import { useCallback, useEffect, useRef, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { api, message, statusOf } from './api'
import type { Rules } from './contracts'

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

export function useAction() {
  const lock = useRef(false)
  const [pending, setPending] = useState(false)
  const [error, setError] = useState('')
  const [success, setSuccess] = useState('')
  // The page follows an action through this state, so callers have nothing to wait for.
  const run = (action: () => Promise<void>, successText = '') => {
    if (lock.current) return
    lock.current = true
    setPending(true)
    setError('')
    setSuccess('')
    action()
      .then(() => setSuccess(successText))
      .catch((error) => setError(message(error)))
      .finally(() => {
        lock.current = false
        setPending(false)
      })
  }
  return { pending, error, success, run }
}

// List page and filters live in the URL, so Back, reload and shared links keep them.
export function useListParams() {
  const [params, setParams] = useSearchParams()
  const page = Math.max(1, Math.trunc(Number(params.get('page'))) || 1)
  const update = (changes: Record<string, string | null>) =>
    setParams((current) => {
      const next = new URLSearchParams(current)
      for (const [name, value] of Object.entries(changes))
        if (value) next.set(name, value)
        else next.delete(name)
      if (!('page' in changes)) next.delete('page')
      return next
    })
  return {
    params,
    page,
    update,
    clear: () => setParams({}),
    setPage: (value: number) => update({ page: value > 1 ? String(value) : null }),
  }
}

// The pass marks, limits and rubric the server applies, for pages that explain them.
export const useRules = () => useApi<Rules>('/courses/rules').data
