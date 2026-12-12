import type { ReactNode } from 'react'
import { Link, useLocation } from 'react-router-dom'
import { ArrowRight } from 'lucide-react'
import type { Role } from '../../shared/contracts'
import { Empty, ErrorState, Loading } from '../../shared/ui'
import { useAuth } from './AuthContext'

export function Protected({
  children,
  roles,
}: {
  children: ReactNode
  roles?: Role[] | undefined
}) {
  const { user, loading, failed, reload } = useAuth()
  const location = useLocation()
  if (loading) return <Loading />
  if (failed) return <ErrorState page error="Немає з’єднання із сервером." retry={reload} />
  if (!user)
    return (
      <Empty page title="Продовжимо після входу">
        <p>Ваш прогрес і роботи зберігатимуться в особистому кабінеті.</p>
        <Link
          className="button"
          to={`/login?next=${encodeURIComponent(location.pathname + location.search)}`}
        >
          Увійти <ArrowRight size={16} />
        </Link>
      </Empty>
    )
  if (roles && !roles.includes(user.role))
    return (
      <Empty page title="Ця сторінка для іншої ролі">
        <p>У вас немає доступу до цього розділу.</p>
        <Link to="/" className="button secondary">
          До каталогу
        </Link>
      </Empty>
    )
  return <>{children}</>
}
