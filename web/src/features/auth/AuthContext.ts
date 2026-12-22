import type { User } from '../../shared/contracts'
import { createContext, useContext } from 'react'
type Auth = {
  user: User | null
  loading: boolean
  failed: boolean
  // The server stopped accepting the session while the page still holds the person's unsaved work.
  expired: boolean
  setUser: (user: User | null) => void
  reload: () => void
  resume: () => Promise<boolean>
}
export const AuthContext = createContext<Auth | null>(null)
export function useAuth() {
  const value = useContext(AuthContext)
  if (!value) throw new Error('Missing AuthProvider')
  return value
}
