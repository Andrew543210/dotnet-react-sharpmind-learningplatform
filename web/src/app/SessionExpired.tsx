import { useState } from 'react'
import { useAuth } from '../features/auth/AuthContext'

export function SessionExpired() {
  const { expired, resume } = useAuth()
  const [stillSignedOut, setStillSignedOut] = useState(false)
  if (!expired) return null
  return (
    <div className="notice error session-expired" role="alert">
      <p>
        Сесія завершилась. Незбережені зміни на цій сторінці залишаються: увійдіть у новій вкладці,
        поверніться сюди й натисніть «Продовжити».
      </p>
      {stillSignedOut && <p>Вхід ще не виконано.</p>}
      <div className="actions">
        <a className="button small" href="/login" target="_blank" rel="noopener">
          Увійти в новій вкладці
        </a>
        <button
          className="button small secondary"
          onClick={async () => setStillSignedOut(!(await resume()))}
        >
          Продовжити
        </button>
      </div>
    </div>
  )
}
