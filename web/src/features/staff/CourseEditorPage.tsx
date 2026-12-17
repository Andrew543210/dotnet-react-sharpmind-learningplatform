import { useState } from 'react'
import { useLocation, useParams } from 'react-router-dom'
import type { EditableCourse } from '../../shared/contracts'
import { useApi } from '../../shared/hooks'
import { ErrorState, Loading } from '../../shared/ui'
import { emptyCourse } from './courseDraft'
import { CourseEditor } from './CourseEditor'

export function CourseEditorPage() {
  const { id } = useParams()
  return id === 'new' ? <CourseEditor initial={emptyCourse} /> : <ExistingEditor id={id!} />
}
function ExistingEditor({ id }: { id: string }) {
  const location = useLocation()
  const query = useApi<EditableCourse>(`/staff/courses/${id}`)
  // The confirmation lives here (or arrives with the navigation that created the course), so it survives the refresh
  // that follows each action.
  const [notice, setNotice] = useState(
    () => (location.state as { notice?: string } | null)?.notice ?? '',
  )
  if (query.loading) return <Loading />
  if (query.error || !query.data)
    return <ErrorState page error={query.error} status={query.status} retry={query.refresh} />
  return (
    <CourseEditor
      key={id}
      initial={query.data}
      notice={notice}
      refresh={(message = '') => {
        setNotice(message)
        query.refresh()
      }}
    />
  )
}
