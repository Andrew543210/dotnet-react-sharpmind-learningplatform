import { fireEvent, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { api } from '../../shared/api'
import { person, renderPage } from '../../test/page'
import { MediaManager } from './MediaManager'

// jsdom reads chosen files from its own list, which user-event cannot fill, so the form data takes them from the input.
// For the same reason the form is submitted without the browser check of required fields.
class ChosenFiles extends FormData {
  constructor(form?: HTMLFormElement) {
    super(form)
    for (const input of form?.querySelectorAll<HTMLInputElement>('input[type=file]') ?? [])
      if (input.files?.[0]) this.set(input.name, input.files[0])
  }
}
const submit = () =>
  fireEvent.submit(screen.getByRole('button', { name: 'Завантажити матеріал' }).closest('form')!)
beforeEach(() => vi.stubGlobal('FormData', ChosenFiles))
afterEach(() => vi.unstubAllGlobals())

const image = {
  id: 'm-1',
  title: 'Схема стану',
  contentType: 'image/png',
  transcript: '',
  length: 1048576,
  hasCaptions: false,
  moduleKey: 'state',
}
const open = (answer: unknown, locked = false) =>
  renderPage(
    <MediaManager courseId={3} modules={[{ key: 'state', title: 'Стан' }]} locked={locked} />,
    { at: '/', user: person('Mentor'), answers: { '/media/course/3': answer } },
  )

it('uploads a file to the chosen module without an empty captions part', async () => {
  let files: unknown[] = []
  const upload = vi.spyOn(api, 'upload').mockImplementation(async () => {
    files = [image]
    return undefined as never
  })
  open(() => files)
  await userEvent.type(await screen.findByLabelText('Підпис / опис зображення'), 'Схема стану')
  await userEvent.upload(
    screen.getByLabelText('Медіафайл'),
    new File(['x'], 'state.png', { type: 'image/png' }),
  )
  submit()
  expect(await screen.findByRole('img', { name: 'Схема стану' })).toBeInTheDocument()
  const [path, form] = upload.mock.calls[0]!
  expect(path).toBe('/media/course/3/modules/state')
  expect(form.has('captions')).toBe(false)
  expect(form.has('moduleKey')).toBe(false)
  expect(screen.getByLabelText('Підпис / опис зображення')).toHaveValue('')
})

it('does not send a video without its text version', async () => {
  const upload = vi.spyOn(api, 'upload')
  open([])
  await userEvent.type(await screen.findByLabelText('Підпис / опис зображення'), 'Відео')
  await userEvent.upload(
    screen.getByLabelText('Медіафайл'),
    new File(['x'], 'lesson.mp4', { type: 'video/mp4' }),
  )
  submit()
  await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('текстову версію'))
  expect(upload).not.toHaveBeenCalled()
})

it('deletes a file only after a confirmation', async () => {
  let files = [image]
  const send = vi.spyOn(api, 'send').mockImplementation(async () => {
    files = []
    return undefined as never
  })
  const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValue(true)
  open(() => files)
  await userEvent.click(await screen.findByRole('button', { name: 'Видалити файл' }))
  expect(send).not.toHaveBeenCalled()
  await userEvent.click(screen.getByRole('button', { name: 'Видалити файл' }))
  await waitFor(() => expect(screen.queryByRole('img')).not.toBeInTheDocument())
  expect(confirm).toHaveBeenCalledTimes(2)
  expect(send).toHaveBeenCalledExactlyOnceWith('/media/m-1', undefined, 'DELETE')
})

it('protects the material of a course that has students', async () => {
  open([image], true)
  expect(await screen.findByRole('button', { name: 'Видалити файл' })).toBeDisabled()
  expect(screen.queryByRole('button', { name: 'Завантажити матеріал' })).not.toBeInTheDocument()
  expect(screen.getByText(/Матеріали захищено/)).toBeInTheDocument()
})
