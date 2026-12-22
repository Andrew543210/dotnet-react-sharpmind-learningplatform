// The page to open after signing in. The address comes from the URL, so it is read the way the browser reads it:
// "/\host" and "//host" lead to another site and are dropped, as are the sign-in pages themselves.
export function nextPath(next: string | null) {
  if (!next?.startsWith('/')) return null
  const url = URL.parse(next, window.location.origin)
  if (!url || url.origin !== window.location.origin) return null
  if (url.pathname === '/login' || url.pathname === '/register') return null
  return url.pathname + url.search + url.hash
}
