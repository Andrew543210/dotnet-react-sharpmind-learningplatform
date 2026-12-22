import { useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../../shared/api'
import type { Review, Rules } from '../../shared/contracts'
import { date } from '../../shared/format'
import { useAction, useUnsaved } from '../../shared/hooks'
import { Notice } from '../../shared/ui'

const criteria = [
  ['correctness', 'Коректність'],
  ['reasoning', 'Обґрунтування'],
  ['testing', 'Перевірки'],
  ['clarity', 'Зрозумілість'],
] as const
type Props = { submission: Review; rules: Rules; refresh: () => void }

export function ReviewCard({ submission, rules, refresh }: Props) {
  return (
    <article className="panel grade-card">
      <div className="section-heading">
        <div>
          <h2>{submission.studentName}</h2>
          <p>
            {submission.courseTitle} · {date(submission.submittedAt)}
          </p>
        </div>
        <span className="badge">
          {submission.grade === null ? 'На перевірці' : `${submission.grade}/100`}
        </span>
      </div>
      <Link to={`/studio/courses/${submission.courseId}`} className="text-link">
        Відкрити завдання й програму курсу
      </Link>
      <pre className="submitted-answer">{submission.answer}</pre>
      {submission.grade === null ? (
        <GradeForm submission={submission} rules={rules} refresh={refresh} />
      ) : (
        <p className="feedback">{submission.feedback}</p>
      )}
    </article>
  )
}

function GradeForm({ submission, rules, refresh }: Props) {
  const action = useAction()
  const [dirty, setDirty] = useState(false)
  useUnsaved(dirty || action.pending)
  const [scores, setScores] = useState({ correctness: 0, reasoning: 0, testing: 0, clarity: 0 })
  const total = Object.values(scores).reduce((sum, score) => sum + score, 0)
  return (
    <form
      onChange={() => setDirty(true)}
      onSubmit={(e) => {
        e.preventDefault()
        const feedback = new FormData(e.currentTarget).get('feedback')
        action.run(async () => {
          await api.send(`/staff/submissions/${submission.id}/grade`, { ...scores, feedback })
          setDirty(false)
          refresh()
        })
      }}
    >
      <div className="rubric-grid">
        {criteria.map(([key, name]) => (
          <label key={key}>
            {name} / {rules.rubric[key]}
            <input
              type="number"
              min={0}
              max={rules.rubric[key]}
              required
              value={scores[key]}
              onChange={(e) => setScores((old) => ({ ...old, [key]: Number(e.target.value) }))}
            />
          </label>
        ))}
      </div>
      <p>
        <strong>Разом: {total}/100</strong> · Для зарахування — {rules.practicePass} балів.
      </p>
      <label>
        Відгук: що вдалося та що покращити
        <textarea name="feedback" rows={4} minLength={20} maxLength={3000} required />
      </label>
      <p className="muted">
        Після збереження оцінка остаточна. Якщо її не вистачить для зарахування, студент зможе
        надіслати нову версію.
      </p>
      <Notice error={action.error} />
      <button className="button" disabled={action.pending}>
        {action.pending ? 'Зберігаємо…' : 'Зберегти оцінку й відгук'}
      </button>
    </form>
  )
}
