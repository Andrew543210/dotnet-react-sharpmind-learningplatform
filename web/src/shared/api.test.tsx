import { afterEach, expect, it, vi } from 'vitest'
import {
  api,
  ApiError,
  offlineMessage,
  sessionExpiredEvent,
  statusOf,
  unexpectedMessage,
} from './api'

afterEach(() => vi.unstubAllGlobals())
const respond = (body: string, status: number, type: string) =>
  vi.stubGlobal(
    'fetch',
    vi.fn().mockResolvedValue(new Response(body, { status, headers: { 'content-type': type } })),
  )

it('reports a lost connection in Ukrainian instead of the browser wording', async () => {
  vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')))
  const error = await api.get('/courses').catch((e: unknown) => e)
  expect(error).toBeInstanceOf(ApiError)
  expect((error as ApiError).message).toBe(offlineMessage)
  expect(statusOf(error)).toBe(0)
})

it('keeps an aborted request as an abort', async () => {
  vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new DOMException('aborted', 'AbortError')))
  await expect(api.get('/courses')).rejects.toMatchObject({ name: 'AbortError' })
})

it('does not show a JSON parser message when a page comes back instead of data', async () => {
  respond('<!doctype html><title>SharpMind</title>', 200, 'text/html')
  await expect(api.get('/courses')).rejects.toMatchObject({
    message: unexpectedMessage,
    status: 200,
  })
  respond('<html>Bad gateway</html>', 502, 'text/html')
  await expect(api.get('/courses')).rejects.toMatchObject({
    message: 'Не вдалося виконати запит. Перевірте з’єднання.',
    status: 502,
  })
})

it('shows field errors and problem titles from the server', async () => {
  respond(
    JSON.stringify({
      title: 'Перевірте заповнені поля.',
      errors: { email: ['Укажіть правильну адресу пошти.'] },
    }),
    400,
    'application/problem+json',
  )
  await expect(api.get('/courses')).rejects.toMatchObject({
    message: 'Укажіть правильну адресу пошти.',
  })
  respond(
    JSON.stringify({ title: 'Курс недоступний.' }),
    404,
    'application/problem+json; charset=utf-8',
  )
  await expect(api.get('/courses/9')).rejects.toMatchObject({
    message: 'Курс недоступний.',
    status: 404,
  })
  respond(JSON.stringify({ total: 0 }), 200, 'application/json; charset=utf-8')
  await expect(api.get('/courses')).resolves.toEqual({ total: 0 })
})

it('sends a change with a fresh request token and reads an empty answer', async () => {
  const fetch = vi.fn(async (path: string) =>
    path.endsWith('/csrf')
      ? new Response('{"token":"t-1"}', { headers: { 'content-type': 'application/json' } })
      : new Response(null, { status: 204 }),
  )
  vi.stubGlobal('fetch', fetch)
  await expect(api.send('/courses/3', { title: 'React' }, 'PUT')).resolves.toBeUndefined()
  expect(fetch).toHaveBeenLastCalledWith('/api/courses/3', {
    credentials: 'same-origin',
    method: 'PUT',
    headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': 't-1' },
    body: '{"title":"React"}',
  })
  const form = new FormData()
  await api.upload('/media', form)
  // The browser sets the multipart boundary itself, so the upload names no content type.
  expect(fetch).toHaveBeenLastCalledWith('/api/media', {
    credentials: 'same-origin',
    method: 'POST',
    headers: { 'X-CSRF-TOKEN': 't-1' },
    body: form,
  })
})

it('announces an expired session except for wrong credentials', async () => {
  const expired = vi.fn()
  window.addEventListener(sessionExpiredEvent, expired)
  respond('{}', 401, 'application/json')
  await expect(api.get('/courses/mine')).rejects.toMatchObject({ status: 401 })
  expect(expired).toHaveBeenCalledOnce()
  await expect(api.get('/auth/login')).rejects.toMatchObject({ status: 401 })
  expect(expired).toHaveBeenCalledOnce()
  window.removeEventListener(sessionExpiredEvent, expired)
})

it.each([
  [403, 'Для цієї дії немає доступу.'],
  [429, 'Забагато спроб. Зачекайте та повторіть.'],
])('explains status %i when the server gives no reason', async (code, text) => {
  respond('', code, 'text/plain')
  await expect(api.get('/courses')).rejects.toThrow(text)
})
