import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { Pagination } from './Pagination'

it('pages by the given size and hides itself when one page is enough', async () => {
  const change = vi.fn()
  const { rerender } = render(<Pagination page={1} total={12} size={12} onChange={change} />)
  expect(screen.queryByRole('navigation')).not.toBeInTheDocument()
  rerender(<Pagination page={1} total={13} size={12} onChange={change} />)
  await userEvent.click(screen.getByRole('button', { name: 'Наступна' }))
  expect(change).toHaveBeenCalledWith(2)
  rerender(<Pagination page={2} total={13} size={12} onChange={change} />)
  expect(screen.getByRole('button', { name: 'Наступна' })).toBeDisabled()
  expect(screen.getByText('2 · Усього 13')).toBeInTheDocument()
})

it('goes to the last page when the opened one no longer exists', () => {
  const change = vi.fn()
  const { rerender } = render(<Pagination page={2} total={12} size={12} onChange={change} />)
  expect(change).toHaveBeenCalledExactlyOnceWith(1, { replace: true })
  // Nothing is known about the pages of a list that is empty or still loading.
  rerender(<Pagination page={2} total={0} size={12} onChange={change} />)
  expect(change).toHaveBeenCalledOnce()
})
