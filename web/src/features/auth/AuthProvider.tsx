import { useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { api } from '../../shared/api'
import { AuthContext } from './AuthContext'
import type { User } from '../../shared/contracts'

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null)
  const [loading, setLoading] = useState(true)
  const [failed, setFailed] = useState(false)
  const [revision, setRevision] = useState(0)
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
  const session = useMemo(
    () => ({
      user,
      loading,
      failed,
      setUser,
      reload: () => {
        setLoading(true)
        setFailed(false)
        setRevision((v) => v + 1)
      },
    }),
    [user, loading, failed],
  )
  return <AuthContext.Provider value={session}>{children}</AuthContext.Provider>
}
