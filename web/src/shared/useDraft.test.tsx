import { useState } from 'react'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, Link, RouterProvider } from 'react-router-dom'
import { expect, it, vi } from 'vitest'
import { useDraft, useUnsavedNavigation } from './hooks'

function Practice() {
  useUnsavedNavigation()
  const [module, setModule] = useState('a')
  const [answer, setAnswer] = useDraft(`practice:${module}`)
  return (
    <>
      <textarea aria-label="Відповідь" value={answer} onChange={(e) => setAnswer(e.target.value)} />
      <button onClick={() => setModule(module === 'a' ? 'b' : 'a')}>Інший модуль</button>
      <Link to="?tab=lesson">Матеріал</Link>
    </>
  )
}

const open = () => {
  const router = createMemoryRouter([{ path: '/', element: <Practice /> }])
  render(<RouterProvider router={router} />)
  return router
}

it('asks about a stored draft only when the tab closes', async () => {
  const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false)
  const router = open()
  await userEvent.type(screen.getByRole('textbox', { name: 'Відповідь' }), 'Рішення')
  await userEvent.click(screen.getByRole('link', { name: 'Матеріал' }))
  expect(router.state.location.search).toBe('?tab=lesson')
  expect(confirm).not.toHaveBeenCalled()
  const closing = new Event('beforeunload', { cancelable: true })
  window.dispatchEvent(closing)
  expect(closing.defaultPrevented).toBe(true)
})

it('asks before leaving a draft the browser refused to store', async () => {
  const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false)
  vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
    throw new Error('Storage is blocked')
  })
  const router = open()
  await userEvent.type(screen.getByRole('textbox', { name: 'Відповідь' }), 'Рішення')
  await userEvent.click(screen.getByRole('link', { name: 'Матеріал' }))
  expect(confirm).toHaveBeenCalledTimes(1)
  expect(router.state.location.search).toBe('')
})

it('reads the draft of the new key instead of saving the old text under it', async () => {
  sessionStorage.setItem('practice:b', 'Чернетка модуля B')
  open()
  const answer = screen.getByRole('textbox', { name: 'Відповідь' })
  await userEvent.type(answer, 'Текст A')
  await userEvent.click(screen.getByRole('button', { name: 'Інший модуль' }))
  expect(answer).toHaveValue('Чернетка модуля B')
  expect(sessionStorage.getItem('practice:b')).toBe('Чернетка модуля B')
  await userEvent.click(screen.getByRole('button', { name: 'Інший модуль' }))
  expect(answer).toHaveValue('Текст A')
})
