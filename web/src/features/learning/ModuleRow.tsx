import { LockKeyhole } from 'lucide-react'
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
  module: m,
  number,
  rules,
}: {
  module: CourseDetail['modules'][number]
  number: number
  rules: Rules
}) {
  return (
    <div className="syllabus-row">
      <span className="module-number">{String(number).padStart(2, '0')}</span>
      <div>
        <h3>{m.title}</h3>
        <p>
          {duration(m.minutes)} · урок, тест із{' '}
          {plural(rules.questionsPerTest, 'питання', 'питань', 'питань')}, практична робота
        </p>
      </div>
      <Locked reason="Відкриється після схвалення заявки" />
    </div>
  )
}
