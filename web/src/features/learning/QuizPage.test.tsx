import { fireEvent, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, it, expect, vi } from 'vitest'
import { QuizPage } from './QuizPage'
import { api } from '../../shared/api'
import type { Quiz } from '../../shared/contracts'
import { person, renderPage } from '../../test/page'

const quiz: Quiz = {
  key: 'state',
  passScore: 70,
  dailyAttempts: 10,
  cooldownSeconds: 60,
  attempts: [],
  questions: Array.from({ length: 10 }, (_, i) => ({
    id: `q${i}`,
    text: `Question ${i + 1}`,
    options: Array.from({ length: 4 }, (_, n) => ({ value: n, text: `Answer ${i + 1}-${n}` })),
  })),
}
const open = () =>
  renderPage(<QuizPage />, {
    at: '/quiz/1/state',
    route: '/quiz/:id/:key',
    user: person('Student'),
    answers: { '/learning/1/quizzes/state': quiz },
  })

describe('Quiz workflow', () => {
  it('requires all ten answers and submits once while preserving the server result', async () => {
    const user = userEvent.setup()
    let resolve: (value: unknown) => void = () => {}
    const send = vi.spyOn(api, 'send').mockImplementation(
      () =>
        new Promise((r) => {
          resolve = r
        }),
    )
    open()
    const submit = await screen.findByRole('button', { name: 'Завершити тест' })
    expect(submit).toBeDisabled()
    for (const choice of screen.getAllByLabelText(/^Answer \d+-0$/)) fireEvent.click(choice)
    expect(submit).toBeEnabled()
    await user.dblClick(submit)
    await waitFor(() => expect(send).toHaveBeenCalledTimes(1))
    expect(send).toHaveBeenCalledWith('/learning/1/quizzes/state', {
      requestId: expect.any(String),
      answers: Object.fromEntries(Array.from({ length: 10 }, (_, i) => [`q${i}`, 0])),
    })
    expect(screen.getByRole('button', { name: 'Перевіряємо…' })).toBeDisabled()
    resolve({
      score: 80,
      passed: true,
      feedback: [
        {
          id: 'q0',
          text: 'Question 1',
          selected: 0,
          correct: 1,
          options: ['Answer 1-0', 'Answer 1-1', 'Answer 1-2', 'Answer 1-3'],
          explanation: 'Explanation for the first question',
        },
      ],
    })
    expect(await screen.findByRole('heading', { name: 'Знання підтверджено' })).toBeInTheDocument()
    expect(screen.getByText('80%')).toBeInTheDocument()
    expect(screen.getByText('Explanation for the first question')).toBeInTheDocument()
    expect(screen.getByText('Правильна: Answer 1-1')).toBeInTheDocument()
    expect(screen.getByText('неправильно')).toBeInTheDocument()
  })

  it('shows only the score after a failed attempt and offers the lesson', async () => {
    const user = userEvent.setup()
    vi.spyOn(api, 'send').mockResolvedValue({ score: 30, passed: false, feedback: [] })
    open()
    for (const choice of await screen.findAllByLabelText(/^Answer \d+-0$/)) fireEvent.click(choice)
    await user.click(screen.getByRole('button', { name: 'Завершити тест' }))
    expect(await screen.findByRole('heading', { name: 'Є над чим попрацювати' })).toHaveFocus()
    expect(screen.getByText(/Правильних відповідей: 3 з 10/)).toBeInTheDocument()
    expect(screen.queryByText(/Правильна:/)).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'До уроку' })).toHaveAttribute('href', '/learn/1/state')
  })

  it('retains chosen answers when the server rejects a request', async () => {
    const user = userEvent.setup()
    vi.spyOn(api, 'send').mockRejectedValue(new Error('Потрібно зачекати 60 секунд.'))
    open()
    for (const choice of await screen.findAllByLabelText(/^Answer \d+-0$/)) fireEvent.click(choice)
    await user.click(screen.getByRole('button', { name: 'Завершити тест' }))
    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('60 секунд'))
    expect(screen.getAllByRole('radio', { checked: true })).toHaveLength(10)
    expect(screen.getByRole('button', { name: 'Завершити тест' })).toBeEnabled()
  })
})
