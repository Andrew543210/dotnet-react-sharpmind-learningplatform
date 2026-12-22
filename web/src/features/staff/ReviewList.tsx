import type { PagedList, Review, Rules } from '../../shared/contracts'
import { useApi, useListParams } from '../../shared/hooks'
import { Pagination } from '../../shared/Pagination'
import { Empty, ErrorState, Loading } from '../../shared/ui'
import { DecidedFilter } from './DecidedFilter'
import { ReviewCard } from './ReviewCard'

export function ReviewList() {
  const list = useListParams()
  const { page, setPage } = list
  const all = list.params.get('all') === 'true'
  const query = useApi<PagedList<Review>>(`/staff/submissions?page=${page}&all=${all}`)
  // A saved grade is final, so no form is shown before the rubric it is given by.
  const rubric = useApi<Rules>('/courses/rules')
  if (query.loading || rubric.loading) return <Loading />
  if (query.error)
    return <ErrorState error={query.error} status={query.status} retry={query.refresh} />
  if (!rubric.data)
    return <ErrorState error={rubric.error} status={rubric.status} retry={rubric.refresh} />
  const rules = rubric.data
  const rows = query.data?.items ?? []
  return (
    <>
      <DecidedFilter list={list}>Показати також перевірені роботи</DecidedFilter>
      {!rows.length ? (
        <Empty title="Черга перевірки порожня">
          <p>Надіслані студентами роботи з’являться тут.</p>
        </Empty>
      ) : (
        rows.map((s) => (
          <ReviewCard key={s.id} submission={s} refresh={query.refresh} rules={rules} />
        ))
      )}
      <Pagination page={page} total={query.data?.total ?? 0} onChange={setPage} />
    </>
  )
}
