import { ArrowRight, Search, SlidersHorizontal } from 'lucide-react'
import { Link } from 'react-router-dom'
import { useApi, useListParams } from '../../shared/hooks'
import { Empty, Loaded } from '../../shared/ui'
import { CourseCard } from './CourseCard'
import type { Course, PagedList } from '../../shared/contracts'
import { levels, topics } from '../../shared/labels'
import { Pagination } from '../../shared/Pagination'

export function CatalogPage() {
  const { params, page, update, setPage, clear } = useListParams()
  const request = new URLSearchParams(params)
  request.set('page', String(page))
  const query = useApi<PagedList<Course>>(`/courses?${request}`)
  const search = params.get('search') ?? ''
  const topic = params.get('topic') ?? ''
  return (
    <div className="page">
      <div className="page-intro">
        <p className="eyebrow">
          <span />
          ВІД ЦІКАВОСТІ ДО ВМІННЯ
        </p>
        <h1>
          Наступний крок
          <br /> у вашому розвитку<span className="accent">.</span>
        </h1>
        <p className="lead">
          Змістовні уроки. Справжня практика. Підтримка ментора.
          <br /> Оберіть напрям і навчайтеся через власні рішення.
        </p>
      </div>
      <section className="learning-banner" aria-label="Формат навчання">
        <div>
          <span className="banner-kicker">ПРАКТИКА МАЄ ЗНАЧЕННЯ</span>
          <h2>
            Навички через практику.
            <br />
            Впевненість через досвід.
          </h2>
          <Link to="/about">
            Як побудоване навчання <ArrowRight size={17} />
          </Link>
        </div>
        <ol className="learning-steps">
          <li>
            <span>01</span>
            <div>
              <strong>Розберіться</strong>
              <small>Уроки з прикладами</small>
            </div>
          </li>
          <li>
            <span>02</span>
            <div>
              <strong>Спробуйте</strong>
              <small>Практичні завдання</small>
            </div>
          </li>
          <li>
            <span>03</span>
            <div>
              <strong>Отримайте відгук</strong>
              <small>Перевірка ментора</small>
            </div>
          </li>
        </ol>
      </section>
      <div className="section-heading">
        <div>
          <p className="eyebrow">ОБЕРІТЬ СВІЙ НАПРЯМ</p>
          <h2>
            Каталог курсів <span className="count">{query.data?.total ?? '—'}</span>
          </h2>
        </div>
        <span className="muted">Ваш темп. Чітка програма.</span>
      </div>
      <div className="catalog-toolbar">
        <form
          className="search"
          onSubmit={(e) => {
            e.preventDefault()
            update({ search: String(new FormData(e.currentTarget).get('search') ?? '') })
          }}
        >
          <Search size={19} />
          <input
            name="search"
            key={search}
            aria-label="Пошук курсу"
            placeholder="Яку навичку хочете опанувати?"
            maxLength={100}
            defaultValue={search}
          />
          <button type="submit">Знайти</button>
        </form>
        <label className="sort">
          <SlidersHorizontal size={16} />
          <span className="sr-only">Сортувати курси</span>
          <select
            value={params.get('sort') ?? 'title'}
            onChange={(e) => update({ sort: e.target.value })}
          >
            <option value="title">За назвою</option>
            <option value="popular">За популярністю</option>
            <option value="newest">Спочатку нові</option>
          </select>
        </label>
      </div>
      <div className="filter-row">
        <div className="topic-filters" role="group" aria-label="Напрям">
          <button
            className={topic ? '' : 'selected'}
            aria-pressed={!topic}
            onClick={() => update({ topic: null })}
          >
            Усі напрями
          </button>
          {Object.entries(topics).map(([key, label]) => (
            <button
              key={key}
              className={topic === key ? 'selected' : ''}
              aria-pressed={topic === key}
              onClick={() => update({ topic: key })}
            >
              {label}
            </button>
          ))}
        </div>
        <label className="level-filter">
          <span className="sr-only">Рівень курсу</span>
          <select
            value={params.get('level') ?? ''}
            onChange={(e) => update({ level: e.target.value })}
          >
            <option value="">Усі рівні</option>
            {Object.entries(levels).map(([key, label]) => (
              <option key={key} value={key}>
                {label}
              </option>
            ))}
          </select>
        </label>
      </div>
      <Loaded query={query}>
        {({ items, total }) => (
          <>
            {items.length > 0 ? (
              <div className="course-grid">
                {items.map((course) => (
                  <CourseCard key={course.id} course={course} />
                ))}
              </div>
            ) : (
              <Empty title="За цими умовами курсів немає">
                <p>Змініть пошук або оберіть інший напрям.</p>
                <button className="button secondary" onClick={clear}>
                  Очистити фільтри
                </button>
              </Empty>
            )}
            <Pagination page={page} total={total} size={12} onChange={setPage} />
          </>
        )}
      </Loaded>
    </div>
  )
}
