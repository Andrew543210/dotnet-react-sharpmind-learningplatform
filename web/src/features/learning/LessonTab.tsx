import { Link } from 'react-router-dom'
import { ArrowRight, Check } from 'lucide-react'
import { api } from '../../shared/api'
import type { ModulePage } from '../../shared/contracts'
import type { useAction } from '../../shared/hooks'
import { MediaGallery } from '../../shared/MediaGallery'
import { Prose } from '../../shared/Prose'

export function LessonTab({
  lesson,
  read,
  action,
  refresh,
  onPractice,
}: {
  lesson: ModulePage
  read: boolean
  action: ReturnType<typeof useAction>
  refresh: () => void
  onPractice: () => void
}) {
  const { course } = lesson
  return (
    <>
      <div className="prose">
        <Prose>{lesson.lesson}</Prose>
        <MediaGallery items={lesson.media} />
      </div>
      <div className="lesson-complete">
        <div>
          <h2>{read ? 'Ще один крок зроблено' : 'Розібралися з матеріалом?'}</h2>
          <p>Закріпіть його тестом і власним рішенням.</p>
        </div>
        <button
          className="button"
          disabled={read || action.pending}
          onClick={() =>
            action.run(async () => {
              await api.send(`/learning/${course.id}/modules/${lesson.key}/complete`)
              refresh()
            }, 'Урок позначено прочитаним.')
          }
        >
          <Check size={17} />
          {read ? 'Прочитано' : 'Позначити прочитаним'}
        </button>
      </div>
      <div className="actions">
        <Link className="button secondary" to={`/quiz/${course.id}/${lesson.key}`}>
          До тесту
          <ArrowRight size={16} />
        </Link>
        <button className="text-link" onClick={onPractice}>
          До практики
          <ArrowRight size={16} />
        </button>
      </div>
    </>
  )
}
