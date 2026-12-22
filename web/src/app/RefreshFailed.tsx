import { useEffect, useRef, useState } from 'react'
import { useLocation } from 'react-router-dom'
import { refreshFailedEvent } from '../shared/hooks'

// The report belongs to the page where the reload failed and disappears with the next navigation.
export function RefreshFailed() {
  const { key } = useLocation()
  const [report, setReport] = useState({ page: '', text: '' })
  const page = useRef(key)
  useEffect(() => {
    page.current = key
  }, [key])
  useEffect(() => {
    const show = (event: Event) =>
      setReport({ page: page.current, text: (event as CustomEvent<string>).detail })
    window.addEventListener(refreshFailedEvent, show)
    return () => window.removeEventListener(refreshFailedEvent, show)
  }, [])
  if (!report.text || report.page !== key) return null
  return (
    <div className="notice error" role="alert">
      <p>Не вдалося оновити дані, тому показано попередні. {report.text}</p>
      <button className="button small secondary" onClick={() => setReport({ page: '', text: '' })}>
        Зрозуміло
      </button>
    </div>
  )
}
