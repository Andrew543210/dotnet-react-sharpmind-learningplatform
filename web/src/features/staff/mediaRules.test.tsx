import { expect, it } from 'vitest'
import { uploadProblem } from './mediaRules'

const file = (type: string, megabytes: number) => {
  const value = new File(['x'], 'upload', { type })
  Object.defineProperty(value, 'size', { value: megabytes * 1048576 })
  return value
}
const transcript = 'Докладний конспект відео з усіма кроками та прикладами коду.'

it('refuses what the server would refuse before the upload starts', () => {
  expect(uploadProblem(null, '')).toBe('Оберіть файл.')
  expect(uploadProblem(file('image/png', 6), '')).toBe('Зображення має бути не більше 5 МіБ.')
  expect(uploadProblem(file('image/svg+xml', 1), '')).toBe(
    'Дозволено лише PNG, JPEG, WebP, MP4 та WebM.',
  )
  expect(uploadProblem(file('video/mp4', 101), transcript)).toBe(
    'Відео має бути не більше 100 МіБ.',
  )
  expect(uploadProblem(file('video/webm', 20), 'коротко')).toContain('текстову версію')
})

it('accepts files within the limits', () => {
  expect(uploadProblem(file('image/webp', 4.9), '')).toBe('')
  expect(uploadProblem(file('video/mp4', 99), transcript)).toBe('')
})
