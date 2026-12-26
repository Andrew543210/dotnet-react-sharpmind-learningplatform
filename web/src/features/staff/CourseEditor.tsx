import { useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { Save } from 'lucide-react'
import { api } from '../../shared/api'
import type { EditableCourse, Level, Topic } from '../../shared/contracts'
import { useAction, useUnsaved } from '../../shared/hooks'
import { courseState, levels, topics } from '../../shared/labels'
import { Notice } from '../../shared/ui'
import { useAuth } from '../auth/AuthContext'
import { sameWritten, tidy } from './courseDraft'
import { CurriculumEditor } from './CurriculumEditor'
import { MediaManager } from './MediaManager'
import { MentorAssignment } from './MentorAssignment'
import { PublishPanel } from './PublishPanel'

export function CourseEditor({
  initial,
  notice = '',
  refresh,
}: {
  initial: EditableCourse
  notice?: string
  refresh?: (notice: string) => void
}) {
  const [course, setCourse] = useState(initial)
  const [saved, setSaved] = useState(initial)
  const [base, setBase] = useState(initial)
  // Publishing, archiving and assigning a mentor give the course a new version. When the written content on the server
  // is still what this form last saved, the new version and status are taken over and the person's edits stay. If
  // someone else changed the content, the old version stays, so the next save reports the conflict instead of
  // overwriting their work.
  if (initial !== base) {
    setBase(initial)
    if (sameWritten(initial, saved)) {
      const { version, isPublished, isArchived, mentorId, contentLocked } = initial
      const owned = { version, isPublished, isArchived, mentorId, contentLocked }
      setCourse((current) => ({ ...current, ...owned }))
      setSaved((current) => ({ ...current, ...owned }))
    }
  }
  const action = useAction()
  const navigate = useNavigate()
  const { user } = useAuth()
  const dirty = !sameWritten(course, saved)
  const allowNavigation = useUnsaved(dirty)
  const save = async () => {
    const payload = tidy(course)
    if (initial.id) {
      const path = `/staff/courses/${initial.id}`
      const { version } = await api.send<{ version: number }>(path, payload, 'PUT')
      setCourse({ ...payload, version })
      setSaved({ ...payload, version })
      refresh?.('Зміни збережено.')
      return
    }
    const created = await api.send<{ id: number }>('/staff/courses', payload)
    setSaved(course)
    allowNavigation()
    await navigate(`/studio/courses/${created.id}`, {
      replace: true,
      state: { notice: 'Чернетку курсу створено. Додайте модулі й тести.' },
    })
  }
  return (
    <div className="page editor-page">
      <Link to="/studio" className="back-link">
        ← До майстерні
      </Link>
      <div className="section-heading">
        <div>
          <p className="eyebrow">{initial.id ? 'РЕДАГУВАННЯ КУРСУ' : 'НОВА ПРОГРАМА НАВЧАННЯ'}</p>
          <h1>{initial.id ? initial.title : 'Почнімо з ідеї'}</h1>
        </div>
        <span className="badge">{dirty ? 'Є незбережені зміни' : courseState(initial)}</span>
      </div>
      <Notice error={action.error} success={action.success || (dirty ? '' : notice)} />
      <form
        onSubmit={(e) => {
          e.preventDefault()
          action.run(save)
        }}
      >
        <fieldset disabled={action.pending}>
          <section className="panel">
            <h2>Про курс</h2>
            <div className="form-grid">
              <label>
                Назва
                <input
                  value={course.title}
                  onChange={(e) => setCourse({ ...course, title: e.target.value })}
                  minLength={5}
                  maxLength={160}
                  required
                />
              </label>
              <label>
                Код курсу
                <input
                  value={course.slug}
                  onChange={(e) => setCourse({ ...course, slug: e.target.value })}
                  pattern="[a-z0-9]+(-[a-z0-9]+)*"
                  maxLength={100}
                  required
                  placeholder="react-fundamentals"
                />
              </label>
              <label>
                Напрям
                <select
                  value={course.topic}
                  onChange={(e) => setCourse({ ...course, topic: e.target.value as Topic })}
                >
                  {Object.entries(topics).map(([key, label]) => (
                    <option key={key} value={key}>
                      {label}
                    </option>
                  ))}
                </select>
              </label>
              <label>
                Рівень
                <select
                  value={course.level}
                  onChange={(e) => setCourse({ ...course, level: e.target.value as Level })}
                >
                  {Object.entries(levels).map(([key, label]) => (
                    <option key={key} value={key}>
                      {label}
                    </option>
                  ))}
                </select>
              </label>
            </div>
            <label>
              Опис
              <textarea
                value={course.description}
                onChange={(e) => setCourse({ ...course, description: e.target.value })}
                minLength={40}
                maxLength={2400}
                rows={3}
                required
              />
            </label>
          </section>
          {initial.contentLocked && (
            <p className="notice success">
              За програмою вже навчаються. Матеріали захищено від змін. Для іншої програми створіть
              новий курс; опис і назву можна оновити.
            </p>
          )}
          <CurriculumEditor
            content={course.content}
            locked={initial.contentLocked}
            onChange={(content) => setCourse((old) => ({ ...old, content }))}
          />
          <div className="editor-save">
            <button type="submit" className="button" disabled={action.pending || !dirty}>
              <Save size={17} />
              {action.pending ? 'Зберігаємо…' : 'Зберегти курс'}
            </button>
            <p>
              Чернетка може бути неповною. Перед публікацією перевіряється кожен урок, практична
              робота та тест.
            </p>
          </div>
        </fieldset>
      </form>
      {refresh && (
        <>
          <PublishPanel
            course={initial}
            modules={course.content.modules}
            dirty={dirty}
            action={action}
            refresh={refresh}
          />
          <MediaManager
            courseId={initial.id}
            modules={initial.content.modules}
            locked={initial.contentLocked}
          />
          {user?.role === 'Admin' && <MentorAssignment course={initial} refresh={refresh} />}
        </>
      )}
    </div>
  )
}
