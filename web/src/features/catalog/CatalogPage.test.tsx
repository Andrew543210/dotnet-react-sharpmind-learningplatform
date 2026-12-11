import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { describe, it, expect, vi } from 'vitest'
import { CatalogPage } from './CatalogPage'
import { api } from '../../shared/api'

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
})
