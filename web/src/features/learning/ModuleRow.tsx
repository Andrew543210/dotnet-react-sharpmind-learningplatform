import { Link } from 'react-router-dom'
import { ArrowRight, Check, LockKeyhole } from 'lucide-react'
import type { CourseDetail, ModuleStatus, Rules } from '../../shared/contracts'
import { duration, plural } from '../../shared/format'
import { moduleDone } from './moduleDone'

export function Locked({ reason }: { reason: string }) {
  return (
    <span className="locked">
      <LockKeyhole size={17} className="muted" aria-hidden="true" />
      <span className="sr-only">{reason}</span>
    </span>
  )
}
export function ModuleRow({
  courseId,
  module: m,
  number,
  state,
  rules,
  open,
}: {
  courseId: number
  module: CourseDetail['modules'][number]
  number: number
  state: ModuleStatus | undefined
  rules: Rules
  open: boolean
}) {
  const done = moduleDone(state, rules)
  const address = `/learn/${courseId}/${m.key}`
  return (
    <div className="syllabus-row">
      <span className={`module-number ${done ? 'done' : ''}`}>
        {done ? (
          <>
            <Check size={18} aria-hidden="true" />
            <span className="sr-only">Модуль {number} завершено</span>
          </>
        ) : (
          String(number).padStart(2, '0')
        )}
      </span>
      <div>
        <h3>{open ? <Link to={address}>{m.title}</Link> : m.title}</h3>
        <p>
          {duration(m.minutes)} · урок, тест із{' '}
          {plural(rules.questionsPerTest, 'питання', 'питань', 'питань')}, практична робота
        </p>
        {state && (
          <small>
            Урок {state.read ? 'прочитано' : 'не прочитано'} · Тест {state.quizScore}% · Практика{' '}
            {state.practiceGrade}/100
          </small>
        )}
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
