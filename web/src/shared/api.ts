export class ApiError extends Error {
  status: number
  constructor(message: string, status: number) {
    super(message)
    this.status = status
  }
}
// Wrong credentials on these endpoints are also 401, but they do not mean an existing session expired.
const credentialPaths = new Set(['/auth/login', '/auth/register'])
export const sessionExpiredEvent = 'sharpmind:session-expired'
const sessionEnded = 'Сесія завершилась. Увійдіть до облікового запису.'
export const offlineMessage = 'Немає з’єднання із сервером. Перевірте інтернет і повторіть.'
export const unexpectedMessage =
  'Сервер повернув неочікувану відповідь. Оновіть сторінку й повторіть.'
const isJson = (response: Response) =>
  /^application\/(problem\+)?json\b/.test(response.headers.get('content-type') ?? '')

const fallbackMessages: Record<number, string> = {
  401: sessionEnded,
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
  if (response.status === 401 && !credentialPaths.has(path))
    window.dispatchEvent(new Event(sessionExpiredEvent))
  if (!response.ok) throw await failure(response)
  if (response.status === 204) return undefined as T
  // A page or proxy error instead of API data must not surface as a JSON parser message.
  if (!isJson(response)) throw new ApiError(unexpectedMessage, response.status)
  return (await response.json().catch(() => {
    throw new ApiError(unexpectedMessage, response.status)
  })) as T
}

// The account whose pages this tab shows, null for a visitor.
let account: string | null = null
export const actAs = (userId: string | null) => {
  account = userId
}

async function csrfHeader() {
  const { token, userId } = await request<{ token: string; userId: string | null }>('/auth/csrf')
  // Tabs share the cookie: after another tab signed in as somebody else, a change made here would land in their account.
  if (account !== null && userId !== account) {
    window.dispatchEvent(new Event(sessionExpiredEvent))
    throw new ApiError(sessionEnded, 401)
  }
  return { 'X-CSRF-TOKEN': token }
}

export const api = {
  get: <T>(path: string, signal?: AbortSignal) => request<T>(path, signal ? { signal } : {}),
  async send<T = void>(path: string, body?: unknown, method = 'POST'): Promise<T> {
    return request<T>(path, {
      method,
      headers: { 'Content-Type': 'application/json', ...(await csrfHeader()) },
      ...(body === undefined ? {} : { body: JSON.stringify(body) }),
    })
  },
  async upload<T>(path: string, form: FormData): Promise<T> {
    return request<T>(path, { method: 'POST', headers: await csrfHeader(), body: form })
  },
}
export const statusOf = (error: unknown) => (error instanceof ApiError ? error.status : 0)
export const message = (error: unknown) =>
  error instanceof Error ? error.message : 'Не вдалося виконати дію.'
