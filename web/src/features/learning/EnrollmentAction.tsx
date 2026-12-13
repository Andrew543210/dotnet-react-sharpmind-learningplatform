import { Link } from 'react-router-dom'
import { ArrowRight } from 'lucide-react'
import { api } from '../../shared/api'
import type { CourseDetail } from '../../shared/contracts'
import type { useAction } from '../../shared/hooks'
import { statuses } from '../../shared/labels'
import { useAuth } from '../auth/AuthContext'

type Props = { detail: CourseDetail; action: ReturnType<typeof useAction>; refresh: () => void }

// The one next step for whoever is looking at the course: sign in, apply or wait.
export function EnrollmentAction({ detail, action, refresh }: Props) {
  const { user } = useAuth()
  if (!user)
    return (
      <Link className="button full" to={`/login?next=/courses/${detail.course.id}`}>
        Увійти й подати заявку
        <ArrowRight size={17} />
      </Link>
    )
  if (user.role !== 'Student') return null
  if (detail.enrollment?.status === 'Approved')
    return <p className="notice success">Заявку схвалено.</p>
  if (detail.enrollment?.status === 'Pending')
    return (
      <p className="notice success">Заявка на розгляді. Ментор відкриє доступ після схвалення.</p>
    )
  return <Apply detail={detail} action={action} refresh={refresh} />
}
function Apply({ detail, action, refresh }: Props) {
  const { enrollment } = detail
  const rejected = enrollment?.status === 'Rejected'
  const label = rejected ? 'Подати заявку повторно' : 'Подати заявку'
  return (
    <>
      <button
        className="button full"
        disabled={action.pending}
        onClick={() =>
          action.run(async () => {
            await api.send(`/courses/${detail.course.id}/enroll`)
            refresh()
          }, 'Заявку надіслано ментору.')
        }
      >
        {action.pending ? 'Надсилаємо…' : label}
        <ArrowRight size={17} />
      </button>
      {rejected && (
        <p className="notice error">
          {statuses.Rejected}: {enrollment.decisionReason}
        </p>
      )}
    </>
  )
}
