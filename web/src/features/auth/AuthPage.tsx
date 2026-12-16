import { useId, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { ArrowRight, Eye, EyeOff } from 'lucide-react'
import { useAuth } from './AuthContext'
import { homeOf } from './homeOf'
import { nextPath } from './nextPath'
import { api } from '../../shared/api'
import { useAction, useUnsaved } from '../../shared/hooks'
import { Notice } from '../../shared/ui'
import type { User } from '../../shared/contracts'

const login = {
  address: '/auth/login',
  welcome: 'Добре, що ви повернулися.',
  eyebrow: 'ВАШЕ НАВЧАННЯ ЧЕКАЄ',
  heading: 'Увійти в SharpMind',
  submit: 'Увійти',
  question: 'Ще не з нами?',
  otherPage: '/register',
  otherLabel: 'Зареєструватися',
}
const registration: typeof login = {
  address: '/auth/register',
  welcome: 'Ваша наступна навичка — тут.',
  eyebrow: 'ПОЧНІМО ЗІ ЗНАЙОМСТВА',
  heading: 'Створити акаунт',
  submit: 'Створити акаунт',
  question: 'Уже маєте акаунт?',
  otherPage: '/login',
  otherLabel: 'Увійти',
}

export function AuthPage({ register = false }: { register?: boolean }) {
  const { user, setUser } = useAuth()
  const action = useAction()
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const next = params.get('next')
  const [show, setShow] = useState(false)
  // The toggle sits next to the input, not inside its label, so the label names only the input.
  const passwordId = useId()
  const [dirty, setDirty] = useState(false)
  const allowNavigation = useUnsaved(dirty && !user)
  const text = register ? registration : login
  const query = next ? `?next=${encodeURIComponent(next)}` : ''
  if (user)
    return (
      <div className="page narrow">
        <h1>Ви вже увійшли</h1>
        <Link className="button" to={homeOf(user)}>
          До свого простору <ArrowRight size={17} />
        </Link>
      </div>
    )
  return (
    <div className="page auth-page">
      <div className="auth-story">
        <p className="eyebrow">SHARPMIND / ОСОБИСТИЙ ПРОСТІР</p>
        <p className="auth-title">{text.welcome}</p>
        <p>
          Продовжуйте з того місця, де зупинилися.
          <br />
          Уроки, роботи й відгуки — в одному просторі.
        </p>
        <div className="auth-decoration" aria-hidden="true">
          {'{ learn; build; repeat; }'}
        </div>
      </div>
      <div className="auth-form panel">
        <p className="eyebrow">{text.eyebrow}</p>
        <h1>{text.heading}</h1>
        <form
          onChange={() => setDirty(true)}
          onSubmit={(event) => {
            event.preventDefault()
            const form = new FormData(event.currentTarget)
            action.run(async () => {
              const value = await api.send<User>(text.address, {
                email: form.get('email'),
                password: form.get('password'),
                ...(register ? { fullName: form.get('fullName') } : {}),
              })
              allowNavigation()
              setUser(value)
              await navigate(nextPath(next) ?? homeOf(value), { replace: true })
            })
          }}
        >
          {register && (
            <label>
              Повне ім’я
              <input
                name="fullName"
                autoComplete="name"
                required
                minLength={2}
                maxLength={120}
                placeholder="Як вас звати?"
              />
            </label>
          )}
          <label>
            Електронна пошта
            <input
              name="email"
              type="email"
              autoComplete="email"
              required
              maxLength={254}
              placeholder="you@example.com"
            />
          </label>
          <div className="field">
            <label htmlFor={passwordId}>Пароль</label>
            <div className="password-field">
              <input
                id={passwordId}
                name="password"
                type={show ? 'text' : 'password'}
                autoComplete={register ? 'new-password' : 'current-password'}
                required
                minLength={register ? 15 : 1}
                maxLength={128}
                aria-describedby={register ? 'password-help' : undefined}
              />
              <button
                type="button"
                aria-label={show ? 'Приховати пароль' : 'Показати пароль'}
                onClick={() => setShow((v) => !v)}
              >
                {show ? <EyeOff size={18} /> : <Eye size={18} />}
              </button>
            </div>
          </div>
          {register && (
            <small id="password-help">
              Від 15 до 128 символів. Довга унікальна фраза добре підходить.
            </small>
          )}
          <Notice error={action.error} />
          <button type="submit" className="button full" disabled={action.pending}>
            {action.pending ? 'Зачекайте…' : text.submit}
            <ArrowRight size={17} />
          </button>
        </form>
        <p className="auth-switch">
          {text.question} <Link to={text.otherPage + query}>{text.otherLabel}</Link>
        </p>
        <p className="fine-print">
          Реєструючись, ви створюєте обліковий запис студента.{' '}
          <Link to="/about">Як ми зберігаємо дані</Link>.
        </p>
      </div>
    </div>
  )
}
