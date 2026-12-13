import { Link } from 'react-router-dom'
import { ArrowRight, LockKeyhole } from 'lucide-react'
import type { CourseDetail, Rules } from '../../shared/contracts'
import { duration, plural } from '../../shared/format'

export function Locked({ reason }: { reason: string }) {
  return (
    <span>
      <LockKeyhole size={17} className="muted" aria-hidden="true" />
      <span className="sr-only">{reason}</span>
    </span>
  )
}
export function ModuleRow({
  courseId,
  module: m,
  number,
  rules,
  open,
}: {
  courseId: number
  module: CourseDetail['modules'][number]
  number: number
  rules: Rules
  open: boolean
}) {
  const address = `/learn/${courseId}/${m.key}`
  return (
    <div className="syllabus-row">
      <span className="module-number">{String(number).padStart(2, '0')}</span>
      <div>
        <h3>{open ? <Link to={address}>{m.title}</Link> : m.title}</h3>
        <p>
          {duration(m.minutes)} · урок, тест із{' '}
          {plural(rules.questionsPerTest, 'питання', 'питань', 'питань')}, практична робота
        </p>
      </div>
      {open ? (
        <Link className="icon-link" aria-label={`Відкрити ${m.title}`} to={address}>
          <ArrowRight size={19} />
        </Link>
      ) : (
        <Locked reason="Відкриється після схвалення заявки" />
      )}
    </div>
  )
}
