import { memo } from 'react'
import Markdown from 'react-markdown'
import type { Components } from 'react-markdown'

// A lesson sits under the page's own h1, so its headings move one level down and keep their look through a class.
// Documentation and video links open in a new tab so the lesson position and an unsent practice draft stay where the
// student left them. Raw HTML stays disabled (the react-markdown default).
const components: Components = {
  h1: ({ children }) => <h2 className="md-h1">{children}</h2>,
  h2: ({ children }) => <h3 className="md-h2">{children}</h3>,
  h3: ({ children }) => <h4 className="md-h3">{children}</h4>,
  h4: ({ children }) => <h5>{children}</h5>,
  h5: ({ children }) => <h6>{children}</h6>,
  a: ({ href, children }) =>
    href && /^https?:\/\//i.test(href) ? (
      <a href={href} target="_blank" rel="noreferrer">
        {children}
        <span className="sr-only"> (відкриється в новій вкладці)</span>
      </a>
    ) : (
      <a href={href}>{children}</a>
    ),
  // Long lines of code scroll sideways, and only an element with the focus scrolls from the keyboard.
  pre: ({ children }) => (
    <pre role="group" aria-label="Приклад коду" tabIndex={0}>
      {children}
    </pre>
  ),
}

// The same text is parsed once; typing elsewhere on the page, such as a practice answer, does not parse a lesson again.
export const Prose = memo(function Prose({ children }: { children: string }) {
  return <Markdown components={components}>{children}</Markdown>
})
