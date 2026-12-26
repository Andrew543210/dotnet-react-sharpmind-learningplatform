import { Link, useNavigate } from 'react-router-dom'
import { ArrowRight } from 'lucide-react'
import { api } from '../../shared/api'
import { finalKey } from '../../shared/contracts'
import type { CourseDetail } from '../../shared/contracts'
import type { useAction } from '../../shared/hooks'
import { statuses } from '../../shared/labels'
import { useAuth } from '../auth/AuthContext'
import { moduleDone } from './moduleDone'

type Props = { detail: CourseDetail; action: ReturnType<typeof useAction>; refresh: () => void }

// The one next step for whoever is looking at the course: sign in, apply, wait or continue.
export function EnrollmentAction({ detail, action, refresh }: Props) {
  const { user } = useAuth()
  if (!user)
    return (
      <Link className="button full" to={`/login?next=/courses/${detail.course.id}`}>
        Увійти й подати заявку
        <ArrowRight size={17} />
      </Link>
    )
  if (user.role !== 'Student')
    return (
      <Link className="button secondary full" to="/studio">
        До майстерні
      </Link>
    )
  if (detail.enrollment?.status === 'Approved')
    return <ContinueLearning detail={detail} action={action} />
  if (detail.enrollment?.status === 'Pending')
    return (
      <p className="notice success">Заявка на розгляді. Ментор відкриє доступ після схвалення.</p>
    )
  return <Apply detail={detail} action={action} refresh={refresh} />
}
function ContinueLearning({ detail, action }: Omit<Props, 'refresh'>) {
  const navigate = useNavigate()
  const { modules, status, rules } = detail
  const { id } = detail.course
  const stateOf = (key: string) => status?.modules.find((x) => x.key === key)
  const next = modules.find((m) => !moduleDone(stateOf(m.key), rules)) ?? modules[0]
  const onlyExamLeft = status?.finalUnlocked && !status.canCertify
  return (
    <>
      <Link
        className="button full"
        to={onlyExamLeft ? `/quiz/${id}/${finalKey}` : `/learn/${id}/${next?.key}`}
      >
        {onlyExamLeft ? 'До фінального іспиту' : 'Продовжити навчання'}
        <ArrowRight size={17} />
      </Link>
      {status?.certificateId ? (
        <Link className="button secondary full" to={`/certificates/${status.certificateId}`}>
          Ваш сертифікат
        </Link>
      ) : (
        status?.canCertify && (
          <button
            className="button secondary full"
            disabled={action.pending}
            onClick={() =>
              action.run(async () => {
                const cert = await api.send<{ id: string }>(`/learning/${id}/certificate`)
                await navigate(`/certificates/${cert.id}`)
              })
            }
          >
            Отримати сертифікат
          </button>
        )
      )}
    </>
  )
}
function Apply({ detail, action, refresh }: Props) {
  const { course, enrollment } = detail
  const rejected = enrollment?.status === 'Rejected'
  const label = rejected ? 'Подати заявку повторно' : 'Подати заявку'
  return (
    <>
      {course.isPublished ? (
        <button
          className="button full"
          disabled={action.pending}
          onClick={() =>
            action.run(async () => {
              await api.send(`/courses/${course.id}/enroll`)
              refresh()
            }, 'Заявку надіслано ментору.')
          }
        >
          {action.pending ? 'Надсилаємо…' : label}
          <ArrowRight size={17} />
        </button>
      ) : (
        <p>Курс більше не приймає заявки.</p>
      )}
      {rejected && (
        <p className="notice error">
          {statuses.Rejected}: {enrollment.decisionReason}
        </p>
      )}
    </>
  )
}
