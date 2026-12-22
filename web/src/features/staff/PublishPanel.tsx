import { useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../../shared/api'
import type { CurriculumModule, EditableCourse } from '../../shared/contracts'
import { Fold } from '../../shared/Fold'
import type { useAction } from '../../shared/hooks'

const archiveWarning =
  'Архівувати курс? Він зникне з каталогу, а заявки на розгляді буде відхилено. Зараховані студенти збережуть доступ.'

export function PublishPanel({
  course,
  modules,
  dirty,
  action,
  refresh,
}: {
  course: EditableCourse
  modules: CurriculumModule[]
  dirty: boolean
  action: ReturnType<typeof useAction>
  refresh: (notice: string) => void
}) {
  const [preview, setPreview] = useState(false)
  const busy = action.pending || dirty
  const change = (path: string, notice: string) =>
    action.run(async () => {
      await api.send(`/staff/courses/${course.id}/${path}`)
      refresh(notice)
    })
  const publish = () =>
    change(
      `publish?version=${course.version}&published=${!course.isPublished}`,
      course.isPublished ? 'Курс приховано з каталогу.' : 'Курс опубліковано.',
    )
  const archive = () => {
    if (!course.isArchived && !window.confirm(archiveWarning)) return
    void change(
      `archive?version=${course.version}&archived=${!course.isArchived}`,
      course.isArchived
        ? 'Курс відновлено як прихований. Опублікуйте його, щоб він з’явився в каталозі.'
        : 'Курс перенесено в архів.',
    )
  }
  return (
    <section className="panel publish-panel">
      <h2>Публікація та доступ</h2>
      <p>Приховані й архівовані курси залишаються доступними вже зарахованим студентам.</p>
      <div className="actions">
        <button className="button" disabled={busy || course.isArchived} onClick={publish}>
          {course.isPublished ? 'Приховати з каталогу' : 'Опублікувати'}
        </button>
        <button className="button secondary" disabled={busy} onClick={archive}>
          {course.isArchived ? 'Відновити з архіву' : 'Архівувати'}
        </button>
        <Link className="text-link" to={`/courses/${course.id}`}>
          Переглянути сторінку
        </Link>
        <button className="text-link" onClick={() => setPreview((v) => !v)}>
          {preview ? 'Приховати матеріали' : 'Переглянути матеріали'}
        </button>
      </div>
      {preview && (
        <div className="editor-preview">
          {modules.map((m) => (
            <Fold key={m.key} summary={m.title}>
              <h3>Урок</h3>
              <pre>{m.lesson}</pre>
              <h3>Практична робота</h3>
              <pre>{m.practice}</pre>
            </Fold>
          ))}
        </div>
      )}
    </section>
  )
}
