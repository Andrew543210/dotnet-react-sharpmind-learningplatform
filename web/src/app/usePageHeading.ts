import { useEffect, useRef } from 'react'
import type { RefObject } from 'react'
import { useLocation } from 'react-router-dom'

// Each page names itself with its h1: the tab title follows it, and after a navigation focus moves to it once it
// appears, unless the person has moved it meanwhile, so a screen reader starts at the new page's heading. The first
// page keeps the focus at its top, before the link that skips the menu.
// Scrolling is left to ScrollRestoration.
export function usePageHeading(main: RefObject<HTMLElement | null>) {
  const { pathname } = useLocation()
  const shown = useRef(pathname)
  useEffect(() => {
    const root = main.current
    if (!root) return
    let focused = shown.current === pathname
    shown.current = pathname
    if (!focused) root.focus({ preventScroll: true })
    const sync = () => {
      const heading = root.querySelector('h1')
      const name = heading?.textContent?.trim()
      document.title = name ? `${name} · SharpMind` : 'SharpMind'
      if (heading && !focused && document.activeElement === root) {
        focused = true
        heading.tabIndex = -1
        heading.focus({ preventScroll: true })
      }
    }
    sync()
    const observer = new MutationObserver(sync)
    observer.observe(root, { childList: true, subtree: true, characterData: true })
    return () => observer.disconnect()
  }, [main, pathname])
}
