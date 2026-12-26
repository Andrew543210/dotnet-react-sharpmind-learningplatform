import { useEffect, useMemo, useRef, useState } from 'react'
import type { ReactNode } from 'react'
import { actAs, api, sessionExpiredEvent } from '../../shared/api'
import { AuthContext } from './AuthContext'
import type { User } from '../../shared/contracts'

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null)
  const [loading, setLoading] = useState(true)
  const [failed, setFailed] = useState(false)
  const [expired, setExpired] = useState(false)
  const [revision, setRevision] = useState(0)
  const signedIn = useRef(false)
  useEffect(() => {
    signedIn.current = user !== null
    actAs(user?.id ?? null)
  }, [user])
  useEffect(() => {
    const controller = new AbortController()
    api
      .get<User | null>('/auth/me', controller.signal)
      .then((value) => {
        if (!controller.signal.aborted) setUser(value ?? null)
      })
      .catch(() => {
        if (!controller.signal.aborted) setFailed(true)
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false)
      })
    return () => controller.abort()
  }, [revision])
  // A 401 keeps the current page mounted, so drafts, grading and replies survive until the person signs in again.
  useEffect(() => {
    const expire = () => {
      if (signedIn.current) setExpired(true)
    }
    window.addEventListener(sessionExpiredEvent, expire)
    return () => window.removeEventListener(sessionExpiredEvent, expire)
  }, [])
  const session = useMemo(
    () => ({
      user,
      loading,
      failed,
      expired,
      setUser: (value: User | null) => {
        setExpired(false)
        setUser(value)
      },
      reload: () => {
        setLoading(true)
        setFailed(false)
        setRevision((v) => v + 1)
      },
      resume: async () => {
        const value = await api.get<User | null>('/auth/me').catch(() => null)
        if (!value) return false
        setExpired(false)
        setUser(value)
        return true
      },
    }),
    [user, loading, failed, expired],
  )
  return <AuthContext.Provider value={session}>{children}</AuthContext.Provider>
}
