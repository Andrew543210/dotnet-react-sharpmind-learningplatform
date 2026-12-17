import { Link, useSearchParams } from 'react-router-dom'
import { Plus } from 'lucide-react'
import { EnrollmentList } from './EnrollmentList'
import { ReviewList } from './ReviewList'
import { StaffCourses } from './StaffCourses'

const tabs = {
  courses: { label: 'Курси та статистика', content: <StaffCourses /> },
  enrollments: { label: 'Заявки студентів', content: <EnrollmentList /> },
  submissions: { label: 'Перевірка практик', content: <ReviewList /> },
}
const isTab = (name: string | null): name is keyof typeof tabs => Object.hasOwn(tabs, name ?? '')

export function StudioPage() {
  const [params, setParams] = useSearchParams()
  const requested = params.get('tab')
  const current = isTab(requested) ? requested : 'courses'
  return (
    <div className="page">
      <p className="eyebrow">КУРСИ, ЛЮДИ ТА ЇХНІ РЕЗУЛЬТАТИ</p>
      <div className="section-heading">
        <h1>Майстерня ментора</h1>
        <Link to="/studio/courses/new" className="button">
          <Plus size={17} />
          Новий курс
        </Link>
      </div>
      <div className="tabs">
        {Object.entries(tabs).map(([name, { label }]) => (
          <button
            key={name}
            className={name === current ? 'active' : ''}
            aria-pressed={name === current}
            onClick={() => setParams({ tab: name })}
          >
            {label}
          </button>
        ))}
      </div>
      {tabs[current].content}
    </div>
  )
}
