import { Link } from 'react-router-dom'
import { ArrowRight } from 'lucide-react'
import type { PagedList, StaffCourse } from '../../shared/contracts'
import { noun } from '../../shared/format'
import { useApi, useListParams } from '../../shared/hooks'
import { courseState } from '../../shared/labels'
import { Pagination } from '../../shared/Pagination'
import { Empty, ErrorState, Loading } from '../../shared/ui'

export function StaffCourses() {
  const { page, setPage } = useListParams()
  const query = useApi<PagedList<StaffCourse>>(`/staff/courses?page=${page}`)
  if (query.loading) return <Loading />
  if (query.error)
    return <ErrorState error={query.error} status={query.status} retry={query.refresh} />
  if (!query.data?.items.length && page === 1)
    return (
      <Empty title="Майстерня починається з програми">
        <p>Створіть курс, додайте матеріали та підготуйте перевірки.</p>
      </Empty>
    )
  return (
    <>
      <div className="staff-course-list">
        {query.data?.items.map((c) => (
          <article className="panel" key={c.id}>
            <div className="section-heading">
              <div>
                <span className="badge">{courseState(c)}</span>
                <h2>{c.title}</h2>
                <p className="muted">{c.mentorName}</p>
              </div>
              <Link to={`/studio/courses/${c.id}`} className="button secondary">
                Керувати
                <ArrowRight size={16} />
              </Link>
            </div>
            <div className="mini-stats">
              <span>
                <strong>{c.students}</strong> {noun(c.students, 'студент', 'студенти', 'студентів')}
              </span>
              <span>
                <strong>{c.pending}</strong> {noun(c.pending, 'заявка', 'заявки', 'заявок')}
              </span>
              <span>
                <strong>{c.certificates}</strong>{' '}
                {noun(c.certificates, 'сертифікат', 'сертифікати', 'сертифікатів')}
              </span>
            </div>
          </article>
        ))}
      </div>
      <Pagination page={page} total={query.data?.total ?? 0} onChange={setPage} />
    </>
  )
}
