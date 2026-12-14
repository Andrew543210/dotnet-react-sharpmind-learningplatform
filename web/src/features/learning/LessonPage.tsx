import { Link, useParams, useSearchParams } from 'react-router-dom'
import { ArrowLeft, ArrowRight } from 'lucide-react'
import { useAction, useApi } from '../../shared/hooks'
import { ErrorState, Loading, Notice, Progress } from '../../shared/ui'
import type { ModulePage } from '../../shared/contracts'
import { LessonTab } from './LessonTab'
import { PracticeTab } from './PracticeTab'

export function LessonPage() {
  const { id, key } = useParams()
  const query = useApi<ModulePage>(`/learning/${id}/modules/${key}`)
  if (query.loading) return <Loading />
  if (query.error || !query.data)
    return <ErrorState page error={query.error} status={query.status} retry={query.refresh} />
  return <LessonContent key={`${id}-${key}`} lesson={query.data} refresh={query.refresh} />
}
function LessonContent({ lesson, refresh }: { lesson: ModulePage; refresh: () => void }) {
  const [params, setParams] = useSearchParams()
  const tab = params.get('tab') === 'practice' ? 'practice' : 'lesson'
  const setTab = (value: string) => setParams({ tab: value }, { replace: true })
  const { course, modules, rules } = lesson
  const action = useAction()
  const state = lesson.status.modules.find((x) => x.key === lesson.key)!
  const index = modules.findIndex((m) => m.key === lesson.key)
  const next = modules[index + 1]
  return (
    <div className="page">
      <Link className="back-link" to={`/courses/${course.id}`}>
        <ArrowLeft size={16} />
        {course.title}
      </Link>
      <div className="lesson-layout">
        <aside className="lesson-outline" aria-label="Маршрут курсу">
          <p className="eyebrow">ВАШ МАРШРУТ</p>
          <Progress value={lesson.status.progress} />
          <nav aria-label="Модулі курсу">
            {modules.map((m, i) => (
              <Link
                key={m.key}
                className={m.key === lesson.key ? 'current' : ''}
                aria-current={m.key === lesson.key ? 'page' : undefined}
                to={`/learn/${course.id}/${m.key}`}
              >
                <span>{String(i + 1).padStart(2, '0')}</span>
                {m.title}
              </Link>
            ))}
          </nav>
          <p className="muted">
            Тести ≥{rules.modulePass}% · практика ≥{rules.practicePass}/100 · фінальний іспит ≥
            {rules.finalPass}%
          </p>
          <Link className="text-link" to={`/courses/${course.id}`}>
            Загальний прогрес
            <ArrowRight size={15} />
          </Link>
        </aside>
        <article className="lesson-content">
          <div className="lesson-top">
            <span className="eyebrow">
              МОДУЛЬ {index + 1} / {modules.length}
            </span>
            <span className="muted">{state.read ? 'Урок прочитано ✓' : 'У вашому темпі'}</span>
          </div>
          <h1>{lesson.title}</h1>
          <div className="tabs" role="group" aria-label="Вміст модуля">
            <button
              className={tab === 'lesson' ? 'active' : ''}
              aria-pressed={tab === 'lesson'}
              onClick={() => setTab('lesson')}
            >
              Матеріал
            </button>
            <button
              className={tab === 'practice' ? 'active' : ''}
              aria-pressed={tab === 'practice'}
              onClick={() => setTab('practice')}
            >
              Практична робота
            </button>
            <Link to={`/quiz/${course.id}/${lesson.key}`}>
              Тест · {state.quizScore}%<ArrowRight size={14} />
            </Link>
          </div>
          <Notice error={action.error} success={action.success} />
          {tab === 'practice' ? (
            <PracticeTab lesson={lesson} action={action} refresh={refresh} />
          ) : (
            <LessonTab
              lesson={lesson}
              read={state.read}
              action={action}
              refresh={refresh}
              onPractice={() => setTab('practice')}
            />
          )}
          {next && (
            <Link className="next-module" to={`/learn/${course.id}/${next.key}`}>
              <span>
                <small>НАСТУПНИЙ МОДУЛЬ</small>
                <strong>{next.title}</strong>
              </span>
              <ArrowRight size={22} />
            </Link>
          )}
        </article>
      </div>
    </div>
  )
}
