import { Plus } from 'lucide-react'
import type { Curriculum, CurriculumModule } from '../../shared/contracts'
import { Fold } from '../../shared/Fold'
import { useRules } from '../../shared/hooks'
import { blankModule, maxModules, moveBy, removeAt, replaceAt } from './courseDraft'
import { ModuleEditor } from './ModuleEditor'
import { QuestionEditor } from './QuestionEditor'

export function CurriculumEditor({
  content,
  locked,
  onChange,
}: {
  content: Curriculum
  locked: boolean
  onChange: (content: Curriculum) => void
}) {
  const perTest = useRules()?.questionsPerTest ?? 0
  const { modules } = content
  const setModules = (next: CurriculumModule[]) => onChange({ ...content, modules: next })
  return (
    <fieldset disabled={locked} className="curriculum-editor">
      <section className="panel">
        <h2>Мета й передумови</h2>
        <label>
          Що студент уже має знати
          <textarea
            value={content.prerequisites}
            onChange={(e) => onChange({ ...content, prerequisites: e.target.value })}
            maxLength={2000}
            rows={3}
          />
        </label>
        <label>
          Результати навчання (кожен з нового рядка)
          <textarea
            value={content.outcomes.join('\n')}
            onChange={(e) => onChange({ ...content, outcomes: e.target.value.split('\n') })}
            rows={4}
          />
        </label>
      </section>
      <div className="section-heading">
        <h2>Модулі · {modules.length}</h2>
        <button
          type="button"
          className="button secondary small"
          disabled={modules.length >= maxModules}
          onClick={() => setModules([...modules, blankModule(perTest)])}
        >
          <Plus size={16} />
          Додати модуль
        </button>
      </div>
      {modules.map((m, i) => (
        <Fold
          className="panel module-editor"
          key={m.key}
          summary={`${i + 1}. ${m.title || 'Новий модуль'}`}
        >
          <ModuleEditor
            module={m}
            first={i === 0}
            last={i === modules.length - 1}
            perTest={perTest}
            onChange={(next) => setModules(replaceAt(modules, i, next))}
            onMove={(delta) => setModules(moveBy(modules, i, delta))}
            onRemove={() => setModules(removeAt(modules, i))}
          />
        </Fold>
      ))}
      <section className="panel">
        <h2>Фінальний іспит</h2>
        <p>
          {perTest > 0 && `Рівно ${perTest} змістовних питань із поясненнями. `}Краще перевіряти
          застосування знань, а не повторювати формулювання модульних тестів.
        </p>
        <QuestionEditor
          questions={content.finalQuestions}
          perTest={perTest}
          onChange={(finalQuestions) => onChange({ ...content, finalQuestions })}
        />
      </section>
    </fieldset>
  )
}
