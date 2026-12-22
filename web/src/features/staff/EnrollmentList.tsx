import { useState } from 'react'
import { api } from '../../shared/api'
import type { PagedList, StaffEnrollment } from '../../shared/contracts'
import { date } from '../../shared/format'
import { useAction, useApi, useListParams, useUnsaved } from '../../shared/hooks'
import { statuses } from '../../shared/labels'
import { Pagination } from '../../shared/Pagination'
import { Empty, ErrorState, Loading, Notice } from '../../shared/ui'
import { DecidedFilter } from './DecidedFilter'

export function EnrollmentList() {
  const list = useListParams()
  const { page, setPage } = list
  const all = list.params.get('all') === 'true'
  const query = useApi<PagedList<StaffEnrollment>>(`/staff/enrollments?page=${page}&all=${all}`)
  if (query.loading) return <Loading />
  if (query.error)
    return <ErrorState error={query.error} status={query.status} retry={query.refresh} />
  const rows = query.data?.items ?? []
  return (
    <>
      <DecidedFilter list={list}>Показати також розглянуті заявки</DecidedFilter>
      {!rows.length ? (
        <Empty title="Нових заявок немає" />
      ) : (
        rows.map((e) => <DecisionForm key={e.id} enrollment={e} refresh={query.refresh} />)
      )}
      <Pagination page={page} total={query.data?.total ?? 0} onChange={setPage} />
    </>
  )
}
function DecisionForm({
  enrollment: e,
  refresh,
}: {
  enrollment: StaffEnrollment
  refresh: () => void
}) {
  const action = useAction()
  const [reason, setReason] = useState('')
  const decide = (status: 'Approved' | 'Rejected') =>
    action.run(async () => {
      await api.send(`/staff/enrollments/${e.id}/decision`, { status, reason })
      setReason('')
      refresh()
    })
  useUnsaved((e.status === 'Pending' && Boolean(reason)) || action.pending)
  return (
    <article className="panel">
      <div className="section-heading">
        <div>
          <h3>{e.studentName}</h3>
          <p>{e.courseTitle}</p>
          <small>{date(e.requestedAt)}</small>
        </div>
        <span className="badge">{statuses[e.status]}</span>
      </div>
      {e.status === 'Pending' ? (
        <>
          <label>
            Коментар до рішення (для відмови — від 10 символів)
            <textarea
              value={reason}
              onChange={(event) => setReason(event.target.value)}
              maxLength={1000}
              rows={2}
            />
          </label>
          <Notice error={action.error} />
          <div className="actions">
            <button className="button" disabled={action.pending} onClick={() => decide('Approved')}>
              Схвалити
            </button>
            <button
              className="button secondary"
              disabled={action.pending || reason.trim().length < 10}
              onClick={() => decide('Rejected')}
            >
              Відхилити з поясненням
            </button>
          </div>
        </>
      ) : (
        <p>{e.decisionReason}</p>
      )}
    </article>
  )
}
