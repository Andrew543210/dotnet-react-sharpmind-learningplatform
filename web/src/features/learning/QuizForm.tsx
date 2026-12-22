import { useState } from 'react'
import { ArrowRight } from 'lucide-react'
import { api } from '../../shared/api'
import type { Quiz, QuizResult } from '../../shared/contracts'
import { useAction, useUnsaved } from '../../shared/hooks'
import { Notice } from '../../shared/ui'

export function QuizForm({
  quiz,
  courseId,
  onResult,
}: {
  quiz: Quiz
  courseId: string
  onResult: (result: QuizResult) => void
}) {
  const [answers, setAnswers] = useState<Record<string, number>>({})
  const [requestId, setRequestId] = useState(() => crypto.randomUUID())
  const action = useAction()
  const answered = Object.keys(answers).length
  useUnsaved(answered > 0)
  return (
    <form
      onSubmit={(e) => {
        e.preventDefault()
        action.run(async () =>
          onResult(
            await api.send<QuizResult>(`/learning/${courseId}/quizzes/${quiz.key}`, {
              requestId,
              answers,
            }),
          ),
        )
      }}
    >
      <div className="quiz-count" role="status">
        Відповідей: {answered} / {quiz.questions.length}
      </div>
      {quiz.questions.map((q, i) => (
        <fieldset className="panel question" key={q.id}>
          <legend>
            <span>{String(i + 1).padStart(2, '0')}</span>
            {q.text}
          </legend>
          {q.options.map((o) => (
            <label className={answers[q.id] === o.value ? 'chosen' : ''} key={o.value}>
              <input
                type="radio"
                name={q.id}
                value={o.value}
                checked={answers[q.id] === o.value}
                onChange={() => {
                  setAnswers((old) => ({ ...old, [q.id]: o.value }))
                  setRequestId(crypto.randomUUID())
                }}
                required
              />
              {o.text}
            </label>
          ))}
        </fieldset>
      ))}
      <Notice error={action.error} />
      <button className="button" disabled={action.pending || answered !== quiz.questions.length}>
        {action.pending ? 'Перевіряємо…' : 'Завершити тест'}
        <ArrowRight size={17} />
      </button>
    </form>
  )
}
