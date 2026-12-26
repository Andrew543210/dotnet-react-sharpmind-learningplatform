import { ArrowDown, ArrowUp, Trash2 } from 'lucide-react'
import type { CurriculumModule } from '../../shared/contracts'
import { plural } from '../../shared/format'
import { QuestionEditor } from './QuestionEditor'

export function ModuleEditor({
  module,
  first,
  last,
  perTest,
  onChange,
  onMove,
  onRemove,
}: {
  module: CurriculumModule
  first: boolean
  last: boolean
  perTest: number
  onChange: (module: CurriculumModule) => void
  onMove: (delta: number) => void
  onRemove: () => void
}) {
  return (
    <>
      <div className="module-controls">
        <button
          type="button"
          aria-label="Перемістити модуль вище"
          disabled={first}
          onClick={() => onMove(-1)}
        >
          <ArrowUp size={17} />
        </button>
        <button
          type="button"
          aria-label="Перемістити модуль нижче"
          disabled={last}
          onClick={() => onMove(1)}
        >
          <ArrowDown size={17} />
        </button>
        <button
          type="button"
          className="danger-text"
          onClick={() => {
            if (confirm('Видалити модуль із чернетки?')) onRemove()
          }}
        >
          <Trash2 size={16} />
          Видалити
        </button>
      </div>
      <div className="form-grid">
        <label>
          Назва модуля
          <input
            value={module.title}
            onChange={(e) => onChange({ ...module, title: e.target.value })}
            maxLength={160}
          />
        </label>
        <label>
          Час із практикою, хвилини
          <input
            type="number"
            min={20}
            max={1200}
            value={module.minutes}
            onChange={(e) => onChange({ ...module, minutes: Number(e.target.value) })}
          />
        </label>
      </div>
      <label>
        Матеріал уроку (підтримує Markdown; для публікації — від 1200 символів)
        <textarea
          className="code-input"
          value={module.lesson}
          onChange={(e) => onChange({ ...module, lesson: e.target.value })}
          rows={14}
          maxLength={40000}
        />
      </label>
      <label>
        Практична робота: вимоги, приклади та критерії (для публікації — від 300 символів)
        <textarea
          value={module.practice}
          onChange={(e) => onChange({ ...module, practice: e.target.value })}
          rows={8}
          maxLength={12000}
        />
      </label>
      <h3>Тест модуля · {plural(perTest, 'питання', 'питання', 'питань')}</h3>
      <QuestionEditor
        questions={module.questions}
        perTest={perTest}
        onChange={(questions) => onChange({ ...module, questions })}
      />
    </>
  )
}
