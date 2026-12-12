import type { ReactNode } from 'react'
import { vi } from 'vitest'
import { AuthContext } from '../features/auth/AuthContext'
import type { User } from '../shared/contracts'

// What the provider gives the page once the session is known.
export function Account({
  user = null,
  setUser = vi.fn(),
  children,
}: {
  user?: User | null
  setUser?: (user: User | null) => void
  children: ReactNode
}) {
  const session = { user, setUser, loading: false, failed: false, expired: false }
  return (
    <AuthContext.Provider value={{ ...session, reload: vi.fn(), resume: vi.fn() }}>
      {children}
    </AuthContext.Provider>
  )
}
