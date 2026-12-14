import { useEffect, useRef } from 'react'
import { Link } from 'react-router-dom'
import { ArrowLeft, ArrowRight } from 'lucide-react'
import { finalKey } from '../../shared/contracts'
import type { Quiz, QuizResult } from '../../shared/contracts'

export function QuizOutcome({
  quiz,
  courseId,
  result,
  onRetry,
}: {
  quiz: Quiz
  courseId: string
  result: QuizResult
  onRetry: () => void
}) {
  // The submitted form disappears with the result, so focus moves to the result instead of falling to the page body.
  const heading = useRef<HTMLHeadingElement>(null)
  useEffect(() => heading.current?.focus(), [])
  const total = quiz.questions.length
  const right = Math.round((result.score * total) / 100)
  return (
    <>
      <div className="panel result-card">
        <span className="result-score">{result.score}%</span>
        <h2 ref={heading} tabIndex={-1}>
          {result.passed ? 'Знання підтверджено' : 'Є над чим попрацювати'}
        </h2>
        <p>
          {result.passed
            ? 'Результат збережено. Нижче — пояснення до кожного питання.'
            : `Правильних відповідей: ${right} з ${total}. Поверніться до уроку й спробуйте знову не раніше ніж за ${quiz.cooldownSeconds} секунд.`}
        </p>
        <Link className="button" to={`/courses/${courseId}`}>
          До програми
          <ArrowRight size={16} />
        </Link>
        {!result.passed && quiz.key !== finalKey && (
          <Link className="button secondary" to={`/learn/${courseId}/${quiz.key}`}>
            <ArrowLeft size={16} />
            До уроку
          </Link>
        )}
        {!result.passed && (
          <button className="button secondary" onClick={onRetry}>
            Нова спроба
          </button>
        )}
      </div>
      {result.feedback.length > 0 && (
        <div className="quiz-feedback">
          {result.feedback.map((q, i) => (
            <div
              className={`panel ${q.correct === q.selected ? 'correct' : 'incorrect'}`}
              key={q.id}
            >
              <h3>
                {i + 1}. {q.text}
              </h3>
              <p>
                Ваша відповідь: {q.options[q.selected]} ·{' '}
                <strong>{q.correct === q.selected ? 'правильно' : 'неправильно'}</strong>
              </p>
              {q.correct !== q.selected && (
                <p>
                  <strong>Правильна: {q.options[q.correct]}</strong>
                </p>
              )}
              <p className="muted">{q.explanation}</p>
            </div>
          ))}
        </div>
      )}
    </>
  )
}
