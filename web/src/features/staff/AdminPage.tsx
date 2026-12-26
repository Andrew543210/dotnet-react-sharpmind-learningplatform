import { useState } from 'react'
import { useAuth } from '../auth/AuthContext'
import { api } from '../../shared/api'
import { useAction, useApi, useListParams, useUnsaved } from '../../shared/hooks'
import { Pagination } from '../../shared/Pagination'
import { Empty, Loaded, Notice } from '../../shared/ui'
import type { Account, PagedList, Role } from '../../shared/contracts'
import { roles } from '../../shared/labels'

export function AdminPage() {
  const { params, page, update, setPage } = useListParams()
  const search = params.get('search') ?? ''
  const query = useApi<PagedList<Account>>(
    `/admin/users?search=${encodeURIComponent(search)}&page=${page}`,
  )
  return (
    <div className="page">
      <p className="eyebrow">АДМІНІСТРУВАННЯ</p>
      <h1>Користувачі та доступи</h1>
      <p className="lead">
        Нові користувачі реєструються студентами. Призначайте менторів із зареєстрованих облікових
        записів.
      </p>
      <form
        className="search"
        onSubmit={(e) => {
          e.preventDefault()
          update({ search: String(new FormData(e.currentTarget).get('search') ?? '').trim() })
        }}
      >
        <input
          key={search}
          name="search"
          defaultValue={search}
          aria-label="Знайти користувача"
          maxLength={100}
          placeholder="Ім’я або пошта"
        />
        <button type="submit">Знайти</button>
      </form>
      <Loaded query={query}>
        {({ items, total }) => (
          <>
            {items.length > 0 ? (
              <div className="admin-users">
                {items.map((u) => (
                  <UserForm key={u.id} user={u} refresh={query.refresh} />
                ))}
              </div>
            ) : (
              <Empty title="Користувачів не знайдено" />
            )}
            <Pagination page={page} total={total} onChange={setPage} />
          </>
        )}
      </Loaded>
    </div>
  )
}
function UserForm({ user, refresh }: { user: Account; refresh: () => void }) {
  const auth = useAuth()
  const [opened, setOpened] = useState(user)
  const [role, setRole] = useState<Role>(user.role)
  const [disabled, setDisabled] = useState(user.isDisabled)
  // The list may bring rights another admin has changed meanwhile, and the form starts again from them.
  if (user.role !== opened.role || user.isDisabled !== opened.isDisabled) {
    setOpened(user)
    setRole(user.role)
    setDisabled(user.isDisabled)
  }
  const action = useAction()
  useUnsaved(role !== user.role || disabled !== user.isDisabled || action.pending)
  return (
    <form
      className="panel user-row"
      onSubmit={(e) => {
        e.preventDefault()
        action.run(async () => {
          const previous = { previousRole: user.role, wasDisabled: user.isDisabled }
          const rights = { role, isDisabled: disabled, ...previous }
          await api.send(`/admin/users/${user.id}`, rights, 'PUT')
          refresh()
        }, 'Права збережено.')
      }}
    >
      <div>
        <h2>{user.fullName}</h2>
        <p>{user.email}</p>
      </div>
      <fieldset disabled={user.id === auth.user?.id || action.pending}>
        <label>
          Роль
          <select value={role} onChange={(e) => setRole(e.target.value as Role)}>
            {Object.entries(roles).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
        </label>
        <label className="check-label">
          <input
            type="checkbox"
            checked={disabled}
            onChange={(e) => setDisabled(e.target.checked)}
          />
          Обліковий запис заблоковано
        </label>
        <button
          type="submit"
          className="button secondary small"
          disabled={role === user.role && disabled === user.isDisabled}
        >
          Зберегти
        </button>
      </fieldset>
      <Notice error={action.error} success={action.success} />
    </form>
  )
}
