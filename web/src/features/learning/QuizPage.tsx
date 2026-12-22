import { useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { ArrowLeft, ArrowRight, CheckCircle2 } from 'lucide-react'
import { finalKey } from '../../shared/contracts'
import type { Quiz, QuizResult } from '../../shared/contracts'
import { date, plural } from '../../shared/format'
import { useApi } from '../../shared/hooks'
import { ErrorState, Loading } from '../../shared/ui'
import { QuizForm } from './QuizForm'
import { QuizOutcome } from './QuizOutcome'

export function QuizPage() {
  const { id, key } = useParams()
  const query = useApi<Quiz>(`/learning/${id}/quizzes/${key}`)
  if (query.loading) return <Loading />
  if (query.error || !query.data)
    return <ErrorState page error={query.error} status={query.status} retry={query.refresh} />
  return (
    <QuizContent key={`${id}-${key}`} quiz={query.data} courseId={id!} refresh={query.refresh} />
  )
}
function QuizContent({
  quiz,
  courseId,
  refresh,
}: {
  quiz: Quiz
  courseId: string
  refresh: () => void
}) {
  const [result, setResult] = useState<QuizResult | null>(null)
  const passed = quiz.attempts.some((a) => a.score >= quiz.passScore)
  // The result comes first: a test just passed is also one already passed, but its answers are to be read now.
  const step = () => {
    if (result)
      return (
        <QuizOutcome
          quiz={quiz}
          courseId={courseId}
          result={result}
          onRetry={() => {
            setResult(null)
            // Reload to reshuffle options and show the updated attempt history.
            refresh()
          }}
        />
      )
    if (passed) return <AlreadyPassed quiz={quiz} courseId={courseId} />
    return (
      <QuizForm
        quiz={quiz}
        courseId={courseId}
        onResult={(next) => {
          setResult(next)
          refresh()
        }}
      />
    )
  }
  return (
    <div className="page quiz-page">
      <Link className="back-link" to={`/courses/${courseId}`}>
        <ArrowLeft size={16} />
        До програми курсу
      </Link>
      <p className="eyebrow">ПЕРЕВІРКА РОЗУМІННЯ</p>
      <h1>{quiz.key === finalKey ? 'Фінальний іспит' : 'Тест модуля'}</h1>
      <p className="lead">
        {plural(quiz.questions.length, 'питання', 'питання', 'питань')} · одна правильна відповідь ·
        прохідний результат {quiz.passScore}%.
      </p>
      <p className="muted">
        Між спробами — {plural(quiz.cooldownSeconds, 'секунда', 'секунди', 'секунд')}. До{' '}
        {plural(quiz.dailyAttempts, 'спроби', 'спроб', 'спроб')} за 24 години. Кращий результат
        зберігається. Правильні відповіді й пояснення відкриваються після успішної спроби.
      </p>
      {step()}
      {quiz.attempts.length > 0 && (
        <details className="panel attempt-history">
          <summary>Історія спроб ({quiz.attempts.length})</summary>
          <ul>
            {quiz.attempts.map((a) => (
              <li key={a.id}>
                {date(a.submittedAt)} — {a.score}%
              </li>
            ))}
          </ul>
        </details>
      )}
    </div>
  )
}
function AlreadyPassed({ quiz, courseId }: { quiz: Quiz; courseId: string }) {
  return (
    <div className="panel result-card">
      <CheckCircle2 size={32} />
      <h2>Тест уже складено</h2>
      <p>Ваш найкращий результат: {Math.max(...quiz.attempts.map((a) => a.score))}%.</p>
      <Link className="button" to={`/courses/${courseId}`}>
        Продовжити навчання
        <ArrowRight size={16} />
      </Link>
    </div>
  )
}
