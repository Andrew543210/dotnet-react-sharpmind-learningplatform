import { useState } from 'react'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { expect, it } from 'vitest'
import { useDraft } from './hooks'

function Practice() {
  const [module, setModule] = useState('a')
  const [answer, setAnswer] = useDraft(`practice:${module}`)
  return (
    <>
      <textarea aria-label="Відповідь" value={answer} onChange={(e) => setAnswer(e.target.value)} />
      <button onClick={() => setModule(module === 'a' ? 'b' : 'a')}>Інший модуль</button>
    </>
  )
}

it('reads the draft of the new key instead of saving the old text under it', async () => {
  sessionStorage.setItem('practice:b', 'Чернетка модуля B')
  render(<RouterProvider router={createMemoryRouter([{ path: '/', element: <Practice /> }])} />)
  const answer = screen.getByRole('textbox', { name: 'Відповідь' })
  await userEvent.type(answer, 'Текст A')
  await userEvent.click(screen.getByRole('button', { name: 'Інший модуль' }))
  expect(answer).toHaveValue('Чернетка модуля B')
  expect(sessionStorage.getItem('practice:b')).toBe('Чернетка модуля B')
  await userEvent.click(screen.getByRole('button', { name: 'Інший модуль' }))
  expect(answer).toHaveValue('Текст A')
})
