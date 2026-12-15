import { Link, useParams } from 'react-router-dom'
import { ArrowLeft, ArrowRight, CheckCircle2, Clock3 } from 'lucide-react'
import { CourseCover } from '../catalog/CourseCard'
import { useAction, useApi } from '../../shared/hooks'
import { ErrorState, Loading, Notice, Progress } from '../../shared/ui'
import { finalKey } from '../../shared/contracts'
import type { CourseDetail } from '../../shared/contracts'
import { duration, plural } from '../../shared/format'
import { levels, topics } from '../../shared/labels'
import { EnrollmentAction } from './EnrollmentAction'
import { Locked, ModuleRow } from './ModuleRow'

export function CoursePage() {
  const { id } = useParams()
  const query = useApi<CourseDetail>(`/courses/${id}`)
  const action = useAction()
  if (query.loading) return <Loading />
  if (query.error || !query.data)
    return <ErrorState page error={query.error} status={query.status} retry={query.refresh} />
  const { course, outcomes, prerequisites, modules, enrollment, status, rules } = query.data
  const approved = enrollment?.status === 'Approved'
  return (
    <div className="page">
      <Link to="/" className="back-link">
        <ArrowLeft size={16} />
        Усі курси
      </Link>
      <div className="detail-layout">
        <div>
          <div className="card-tags">
            <span>{topics[course.topic]}</span>
            <span>{levels[course.level]}</span>
          </div>
          <h1 className="course-title">{course.title}</h1>
          <p className="lead">{course.description}</p>
          <div className="detail-meta">
            <span>
              <Clock3 size={17} />
              {duration(course.minutes)} з практикою
            </span>
            <span>{plural(modules.length, 'модуль', 'модулі', 'модулів')}</span>
            <span>Ментор: {course.mentorName}</span>
          </div>
          <section className="panel outcomes">
            <h2>Що ви зможете після курсу</h2>
            <ul>
              {outcomes.map((x) => (
                <li key={x}>
                  <CheckCircle2 size={19} />
                  <span>{x}</span>
                </li>
              ))}
            </ul>
            <h3>Перед початком</h3>
            <p>{prerequisites}</p>
          </section>
          <section className="syllabus">
            <div className="section-heading">
              <h2>Програма навчання</h2>
              <span className="muted">Крок за кроком</span>
            </div>
            {modules.map((m, i) => (
              <ModuleRow
                key={m.key}
                courseId={course.id}
                module={m}
                number={i + 1}
                state={status?.modules.find((x) => x.key === m.key)}
                rules={rules}
                open={approved}
              />
            ))}
            <div className="syllabus-row">
              <span className="module-number">↗</span>
              <div>
                <h3>Фінальний іспит</h3>
                <p>
                  {plural(rules.questionsPerTest, 'питання', 'питання', 'питань')} · прохідний
                  результат {rules.finalPass}%
                </p>
              </div>
              {status?.finalUnlocked ? (
                <Link className="button secondary small" to={`/quiz/${id}/${finalKey}`}>
                  Скласти
                </Link>
              ) : (
                <Locked reason="Відкриється після завершення всіх модулів" />
              )}
            </div>
          </section>
          {approved && (
            <div className="panel">
              <h2>Власний прогрес, спільний рух</h2>
              <p>
                Рейтинг відображає найкращі оцінки за тести й практику. Імена інших студентів
                приховано.
              </p>
              <Link to={`/courses/${id}/ranking`} className="text-link">
                Переглянути рейтинг <ArrowRight size={16} />
              </Link>
            </div>
          )}
        </div>
        <aside className="course-aside" aria-label="Запис на курс">
          <CourseCover course={course} />
          <div className="panel enrollment-panel">
            <span className="eyebrow">НАВЧАННЯ З МЕНТОРОМ</span>
            <h2>Безкоштовно</h2>
            <p>Повні матеріали, перевірка робіт і сертифікат за результатами.</p>
            {status && (
              <>
                <Progress value={status.progress} />
                <p className="muted">Фінальний тест: {status.finalScore}%</p>
              </>
            )}
            <Notice error={action.error} success={action.success} />
            <EnrollmentAction detail={query.data} action={action} refresh={query.refresh} />
            <div className="certificate-rules">
              <h3>Сертифікат — за ваш результат</h3>
              <ul>
                <li>Прочитайте всі уроки.</li>
                <li>Складіть кожен модульний тест на {rules.modulePass}% або більше.</li>
                <li>Отримайте від {rules.practicePass} зі 100 балів за кожну практику.</li>
                <li>Складіть фінальний іспит від {rules.finalPass}%.</li>
              </ul>
              <p>Повторні спроби дозволені. Найкращі результати зберігаються.</p>
            </div>
          </div>
        </aside>
      </div>
    </div>
  )
}
