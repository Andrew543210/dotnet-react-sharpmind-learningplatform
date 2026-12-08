export class ApiError extends Error {
  status: number
  constructor(message: string, status: number) {
    super(message)
    this.status = status
  }
}
export const offlineMessage = 'Немає з’єднання із сервером. Перевірте інтернет і повторіть.'
export const unexpectedMessage =
  'Сервер повернув неочікувану відповідь. Оновіть сторінку й повторіть.'
const isJson = (response: Response) =>
  /^application\/(problem\+)?json\b/.test(response.headers.get('content-type') ?? '')

const fallbackMessages: Record<number, string> = {
  401: 'Сесія завершилась. Увійдіть до облікового запису.',
  403: 'Для цієї дії немає доступу.',
  429: 'Забагато спроб. Зачекайте та повторіть.',
}

// Validation messages say what to correct, so they come before the general title.
async function failure(response: Response) {
  const problem = (isJson(response) ? await response.json().catch(() => null) : null) as {
    title?: string
    errors?: Record<string, string[]>
  } | null
  const validation = Object.values(problem?.errors ?? {})
    .flat()
    .join(' ')
  const fallback =
    fallbackMessages[response.status] ?? 'Не вдалося виконати запит. Перевірте з’єднання.'
  return new ApiError(validation || problem?.title || fallback, response.status)
}

async function request<T>(path: string, options: RequestInit = {}): Promise<T> {
  let response: Response
  try {
    response = await fetch(`/api${path}`, { credentials: 'same-origin', ...options })
  } catch (error) {
    // The browser reports a lost connection in its own language and wording; an aborted request is the caller's choice.
    if (error instanceof DOMException && error.name === 'AbortError') throw error
    throw new ApiError(offlineMessage, 0)
  }
  if (!response.ok) throw await failure(response)
  if (response.status === 204) return undefined as T
  // A page or proxy error instead of API data must not surface as a JSON parser message.
  if (!isJson(response)) throw new ApiError(unexpectedMessage, response.status)
  return (await response.json().catch(() => {
    throw new ApiError(unexpectedMessage, response.status)
  })) as T
}
export const api = {
  get: <T>(path: string, signal?: AbortSignal) => request<T>(path, signal ? { signal } : {}),
}
export const statusOf = (error: unknown) => (error instanceof ApiError ? error.status : 0)
export const message = (error: unknown) =>
  error instanceof Error ? error.message : 'Не вдалося виконати дію.'
