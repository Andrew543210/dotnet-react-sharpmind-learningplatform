import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { describe, it, expect, vi } from 'vitest'
import { CatalogPage } from './CatalogPage'
import { api } from '../../shared/api'
import { course, renderPage } from '../../test/page'

describe('Catalog', () => {
  it('distinguishes an unavailable API from an empty catalog and permits retry', async () => {
    const get = vi
      .spyOn(api, 'get')
      .mockRejectedValueOnce(new Error('Немає з’єднання'))
      .mockResolvedValue({ items: [], total: 0, page: 1 })
    render(
      <RouterProvider router={createMemoryRouter([{ path: '/', element: <CatalogPage /> }])} />,
    )
    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('Немає з’єднання'))
    await userEvent.click(screen.getByRole('button', { name: 'Повторити' }))
    expect(await screen.findByRole('heading', { name: 'Курсів поки немає' })).toBeInTheDocument()
    expect(get).toHaveBeenCalledTimes(2)
  })

  it('shows any course and asks for the page it names, whatever the address says', async () => {
    const { get } = renderPage(<CatalogPage />, {
      at: '/?page=abc',
      answers: { '/courses?page=1': { items: [{ ...course, slug: 'constructor' }], total: 1 } },
    })
    expect(await screen.findByRole('link', { name: 'React' })).toBeInTheDocument()
    expect(get).toHaveBeenCalledExactlyOnceWith('/courses?page=1', expect.anything())
  })
})
