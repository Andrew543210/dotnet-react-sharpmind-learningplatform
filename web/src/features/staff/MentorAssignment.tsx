import { api } from '../../shared/api'
import type { EditableCourse, Mentor } from '../../shared/contracts'
import { useAction, useApi } from '../../shared/hooks'
import { Loaded, Notice } from '../../shared/ui'

export function MentorAssignment({
  course,
  refresh,
}: {
  course: EditableCourse
  refresh: (notice: string) => void
}) {
  const query = useApi<Mentor[]>('/admin/mentors')
  const action = useAction()
  return (
    <form
      className="panel"
      onSubmit={(e) => {
        e.preventDefault()
        const mentorId = new FormData(e.currentTarget).get('mentorId')
        action.run(async () => {
          await api.send(`/admin/courses/${course.id}/mentor`, {
            mentorId,
            version: course.version,
          })
          refresh('Ментора призначено.')
        })
      }}
    >
      <h2>Призначення ментора</h2>
      <Loaded query={query}>
        {(mentors) => (
          <>
            <label>
              Відповідальний ментор
              <select name="mentorId" defaultValue={course.mentorId}>
                {mentors.map((m) => (
                  <option value={m.id} key={m.id}>
                    {m.fullName}
                  </option>
                ))}
              </select>
            </label>
            <Notice error={action.error} />
            <button type="submit" className="button secondary" disabled={action.pending}>
              Призначити
            </button>
          </>
        )}
      </Loaded>
    </form>
  )
}
