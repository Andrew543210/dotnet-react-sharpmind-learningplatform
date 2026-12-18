import type { Question } from '../../shared/contracts'
import { Fold } from '../../shared/Fold'
import { plural } from '../../shared/format'
import { blankQuestions, replaceAt } from './courseDraft'

// The questions of one test. The rules say how many a test has; until they arrive an empty test cannot be prepared.
export function QuestionEditor({
  questions,
  perTest,
  onChange,
}: {
  questions: Question[]
  perTest: number
  onChange: (questions: Question[]) => void
}) {
  const update = (index: number, question: Question) =>
    onChange(replaceAt(questions, index, question))
  return (
    <div className="question-editor">
      {questions.length === 0 && perTest > 0 && (
        <button
          type="button"
          className="button secondary"
          onClick={() => onChange(blankQuestions(perTest))}
        >
          Підготувати {plural(perTest, 'питання', 'питання', 'питань')}
        </button>
      )}
      {questions.map((q, i) => (
        <Fold key={q.id} summary={`Питання ${i + 1}: ${q.text || 'додайте формулювання'}`}>
          <label>
            Питання
            <textarea
              value={q.text}
              onChange={(e) => update(i, { ...q, text: e.target.value })}
              maxLength={1000}
              rows={2}
            />
          </label>
          {q.options.map((o, n) => (
            <label key={n}>
              Варіант {n + 1}
              <input
                value={o}
                onChange={(e) =>
                  update(i, { ...q, options: replaceAt(q.options, n, e.target.value) })
                }
                maxLength={1000}
              />
            </label>
          ))}
          <label>
            Правильний варіант
            <select
              value={q.correct}
              onChange={(e) => update(i, { ...q, correct: Number(e.target.value) })}
            >
              {q.options.map((_, n) => (
                <option key={n} value={n}>
                  {n + 1}
                </option>
              ))}
            </select>
          </label>
          <label>
            Пояснення правильної відповіді
            <textarea
              value={q.explanation}
              onChange={(e) => update(i, { ...q, explanation: e.target.value })}
              maxLength={2000}
              rows={3}
            />
          </label>
        </Fold>
      ))}
    </div>
  )
}
