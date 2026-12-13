import { useState } from 'react'
import { ArrowRight, FileCode2 } from 'lucide-react'
import { api } from '../../shared/api'
import type { ModulePage, Submission } from '../../shared/contracts'
import { date } from '../../shared/format'
import { useDraft } from '../../shared/hooks'
import type { useAction } from '../../shared/hooks'
import { Prose } from '../../shared/Prose'
import { useAuth } from '../auth/AuthContext'

const maxAnswer = 20000
type Props = { lesson: ModulePage; action: ReturnType<typeof useAction>; refresh: () => void }

export function PracticeTab({ lesson, action, refresh }: Props) {
  const { practicePass } = lesson.rules
  const history = lesson.status.submissions.filter((s) => s.moduleKey === lesson.key)
  const latest = history[0]
  const canSubmit = !latest || (latest.grade !== null && latest.grade < practicePass)
  return (
    <>
      <div className="prose">
        <Prose>{lesson.practice}</Prose>
      </div>
      {history.length > 0 && <SubmissionHistory items={history} practicePass={practicePass} />}
      {canSubmit ? (
        <PracticeForm lesson={lesson} action={action} refresh={refresh} />
      ) : (
        <p className="notice success">
          {latest.grade === null
            ? 'Робота в черзі перевірки. Результат з’явиться тут.'
            : 'Практику зараховано. Ваш результат збережено.'}
        </p>
      )}
    </>
  )
}
const verdict = (grade: number | null, practicePass: number) => {
  if (grade === null) return 'Очікує перевірки'
  return `${grade}/100 — ${grade >= practicePass ? 'Зараховано' : 'Потребує доопрацювання'}`
}
function SubmissionHistory({ items, practicePass }: { items: Submission[]; practicePass: number }) {
  return (
    <section className="submission-history">
      <h2>Ваші роботи та відгуки</h2>
      {items.map((s, i) => (
        <details className="panel" key={s.id} open={i === 0}>
          <summary>
            {date(s.submittedAt)} · {verdict(s.grade, practicePass)}
          </summary>
          <pre className="submitted-answer">{s.answer}</pre>
          {s.feedback && (
            <>
              <h3>Відгук ментора</h3>
              <p className="feedback">{s.feedback}</p>
              <p className="muted">Критерії: {s.rubric.join(' / ')} балів</p>
            </>
          )}
        </details>
      ))}
    </section>
  )
}
function PracticeForm({ lesson, action, refresh }: Props) {
  const { user } = useAuth()
  const { course } = lesson
  const [answer, setAnswer] = useDraft(`practice:${user!.id}:${course.id}:${lesson.key}`)
  const [requestId, setRequestId] = useState(() => crypto.randomUUID())
  return (
    <form
      className="panel practice-form"
      onSubmit={(e) => {
        e.preventDefault()
        action.run(async () => {
          await api.send(`/learning/${course.id}/modules/${lesson.key}/submissions`, {
            requestId,
            answer,
          })
          setAnswer('')
          setRequestId(crypto.randomUUID())
          refresh()
        }, 'Роботу надіслано. Ментор залишить оцінку й відгук.')
      }}
    >
      <h2>
        <FileCode2 size={22} />
        Ваше рішення
      </h2>
      <label htmlFor="practice-answer">Код, пояснення та перевірки</label>
      <textarea
        id="practice-answer"
        value={answer}
        onChange={(e) => {
          setAnswer(e.target.value)
          setRequestId(crypto.randomUUID())
        }}
        minLength={80}
        maxLength={maxAnswer}
        rows={14}
        required
        spellCheck={false}
        aria-describedby="draft-help"
      />
      <p id="draft-help" className="muted">
        {answer.length}/{maxAnswer} символів · Чернетка відновлюється в цій вкладці. Не додавайте
        секрети.
      </p>
      <button type="submit" className="button" disabled={action.pending}>
        {action.pending ? 'Надсилаємо…' : 'Надіслати ментору'}
        <ArrowRight size={17} />
      </button>
    </form>
  )
}
