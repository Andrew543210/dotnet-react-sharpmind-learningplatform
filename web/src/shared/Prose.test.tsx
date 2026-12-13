import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { expect, it, vi } from 'vitest'
import { Prose } from './Prose'

const parsed = vi.hoisted(() => ({ count: 0 }))
vi.mock('react-markdown', () => ({
  default: ({ children }: { children: string }) => {
    parsed.count++
    return <p>{children}</p>
  },
}))

function Lesson() {
  const [answer, setAnswer] = useState('')
  return (
    <>
      <Prose>Текст уроку</Prose>
      <textarea aria-label="Відповідь" value={answer} onChange={(e) => setAnswer(e.target.value)} />
    </>
  )
}

it('parses a lesson once while the student types an answer', async () => {
  render(<Lesson />)
  await userEvent.type(screen.getByRole('textbox', { name: 'Відповідь' }), 'Мій код')
  expect(screen.getByText('Текст уроку')).toBeInTheDocument()
  expect(parsed.count).toBe(1)
})
