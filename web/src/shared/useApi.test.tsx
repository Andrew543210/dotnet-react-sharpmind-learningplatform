import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { expect, it, vi } from 'vitest'
import { api, ApiError } from './api'
import { Account } from '../test/Account'
import { useApi } from './hooks'
import { Shell } from '../app/Shell'

function Tickets() {
  const query = useApi<{ subject: string }[]>('/support')
  if (query.loading) return <p>Завантаження</p>
  if (query.error) return <p role="alert">Сторінка з помилкою</p>
  return (
    <>
      {query.data?.map((t) => (
        <p key={t.subject}>{t.subject}</p>
      ))}
      <button onClick={query.refresh}>Оновити</button>
    </>
  )
}

it('keeps the data on screen when a reload fails and says so once', async () => {
  const user = userEvent.setup()
  const get = vi.spyOn(api, 'get').mockResolvedValue([{ subject: 'Доступ до курсу' }])
  render(
    <Account>
      <RouterProvider
        router={createMemoryRouter([
          { element: <Shell />, children: [{ path: '/', element: <Tickets /> }] },
        ])}
      />
    </Account>,
  )
  expect(await screen.findByText('Доступ до курсу')).toBeInTheDocument()
  get.mockRejectedValueOnce(new ApiError('Немає з’єднання із сервером.', 0))
  await act(() => user.click(screen.getByRole('button', { name: 'Оновити' })))
  expect(await screen.findByText(/Не вдалося оновити дані/)).toHaveTextContent(
    'Немає з’єднання із сервером.',
  )
  expect(screen.getByText('Доступ до курсу')).toBeInTheDocument()
  expect(screen.queryByText('Сторінка з помилкою')).not.toBeInTheDocument()
})
