import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { expect, it } from 'vitest'
import { useListParams } from './hooks'

function ListPage() {
  const { params, page, update, setPage } = useListParams()
  return (
    <>
      <p>
        page {page} · all {params.get('all') ?? 'no'} · tab {params.get('tab') ?? 'none'}
      </p>
      <button onClick={() => setPage(page + 1)}>Next page</button>
      <button onClick={() => update({ all: 'true' })}>Show all</button>
    </>
  )
}

it('keeps the list page and filters in the URL and restarts paging after a filter change', async () => {
  const user = userEvent.setup()
  const router = createMemoryRouter([{ path: '/', element: <ListPage /> }], {
    initialEntries: ['/?tab=enrollments&page=0'],
  })
  render(<RouterProvider router={router} />)
  expect(screen.getByText('page 1 · all no · tab enrollments')).toBeInTheDocument()
  await user.click(screen.getByRole('button', { name: 'Next page' }))
  expect(router.state.location.search).toBe('?tab=enrollments&page=2')
  await user.click(screen.getByRole('button', { name: 'Show all' }))
  expect(router.state.location.search).toBe('?tab=enrollments&all=true')
  await router.navigate(-1)
  expect(await screen.findByText('page 2 · all no · tab enrollments')).toBeInTheDocument()
})
