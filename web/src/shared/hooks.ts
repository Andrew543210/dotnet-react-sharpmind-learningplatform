import { useCallback, useEffect, useRef, useState } from 'react'
import type { RefObject } from 'react'
import { useBeforeUnload, useBlocker, useSearchParams } from 'react-router-dom'
import { api, message, statusOf } from './api'
import type { Rules } from './contracts'

export const refreshFailedEvent = 'sharpmind:refresh-failed'
const checkUnsavedEvent = 'sharpmind:check-unsaved'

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
  const stale = useRef<{ path: string; data: T } | null>(null)
  useEffect(() => {
    stale.current = result?.data == null ? null : { path: result.path, data: result.data }
  }, [result])
  useEffect(() => {
    const controller = new AbortController()
    api
      .get<T>(path, controller.signal)
      .then((data) => {
        if (!controller.signal.aborted) setResult({ path, revision, data, error: '', status: 200 })
      })
      .catch((error) => {
        if (controller.signal.aborted) return
        // A failed reload of data already on screen keeps that data and the page's own messages; the shell reports it.
        if (stale.current?.path === path) {
          const { data } = stale.current
          window.dispatchEvent(new CustomEvent(refreshFailedEvent, { detail: message(error) }))
          setResult({ path, revision, data, error: '', status: 200 })
        } else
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

// A stored text is back when its page is opened again, so it is lost only together with the tab or the session.
export function useUnsaved(dirty: boolean, stored?: RefObject<boolean>) {
  const allow = useRef(false)
  useEffect(() => {
    const check = (event: Event) => {
      const { staysInTab } = (event as CustomEvent<{ staysInTab: boolean }>).detail
      const safe = staysInTab && stored?.current
      if (dirty && !safe && !allow.current) event.preventDefault()
    }
    window.addEventListener(checkUnsavedEvent, check)
    return () => window.removeEventListener(checkUnsavedEvent, check)
  }, [dirty, stored])
  return () => {
    allow.current = true
  }
}

// Every form with unsaved text objects to the event, so one question covers the whole page.
export function hasUnsavedChanges({ staysInTab = false } = {}) {
  const detail = { staysInTab }
  return !window.dispatchEvent(new CustomEvent(checkUnsavedEvent, { cancelable: true, detail }))
}

// A single router blocker protects every registered form on the current page.
export function useUnsavedNavigation() {
  useBeforeUnload(
    useCallback((event: BeforeUnloadEvent) => {
      if (hasUnsavedChanges()) event.preventDefault()
    }, []),
  )
  const blocker = useBlocker(
    ({ currentLocation, nextLocation }) =>
      (currentLocation.pathname !== nextLocation.pathname ||
        currentLocation.search !== nextLocation.search) &&
      hasUnsavedChanges({ staysInTab: true }),
  )
  useEffect(() => {
    if (blocker.state === 'blocked') {
      if (window.confirm('Є незбережені зміни. Залишити цю сторінку?')) blocker.proceed()
      else blocker.reset()
    }
  }, [blocker])
}

// List page and filters live in the URL, so Back, reload and shared links keep them. Changing them is a
// navigation, which the router blocker above guards when a form on the page has unsaved changes.
export function useListParams() {
  const [params, setParams] = useSearchParams()
  const page = Math.max(1, Math.trunc(Number(params.get('page'))) || 1)
  const update = (changes: Record<string, string | null>, options?: { replace: boolean }) =>
    setParams((current) => {
      const next = new URLSearchParams(current)
      for (const [name, value] of Object.entries(changes))
        if (value) next.set(name, value)
        else next.delete(name)
      if (!('page' in changes)) next.delete('page')
      return next
    }, options)
  return {
    params,
    page,
    update,
    clear: () => setParams({}),
    setPage: (value: number, options?: { replace: boolean }) =>
      update({ page: value > 1 ? String(value) : null }, options),
  }
}

const readDraft = (key: string) => {
  try {
    return sessionStorage.getItem(key) ?? ''
  } catch {
    return ''
  }
}

export function useDraft(key: string) {
  // The text is kept together with its key, so a new key reads its own draft instead of saving the old text under it.
  const [draft, setDraft] = useState(() => ({ key, value: readDraft(key) }))
  if (draft.key !== key) setDraft({ key, value: readDraft(key) })
  const value = draft.key === key ? draft.value : readDraft(key)
  const setValue = useCallback((next: string) => setDraft({ key, value: next }), [key])
  const stored = useRef(false)
  useEffect(() => {
    try {
      if (draft.value) sessionStorage.setItem(draft.key, draft.value)
      else sessionStorage.removeItem(draft.key)
      stored.current = true
    } catch {
      stored.current = false
      /* A private browser may block storage; the in-memory form remains usable. */
    }
  }, [draft])
  useUnsaved(Boolean(value), stored)
  return [value, setValue] as const
}

// The pass marks, limits and rubric the server applies, for pages that explain them.
export const useRules = () => useApi<Rules>('/courses/rules').data
