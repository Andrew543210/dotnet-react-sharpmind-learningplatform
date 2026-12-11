import { ArrowRight } from 'lucide-react'
import { Link } from 'react-router-dom'
import { useApi, useListParams } from '../../shared/hooks'
import { Empty, Loaded } from '../../shared/ui'
import { CourseCard } from './CourseCard'
import type { Course, PagedList } from '../../shared/contracts'
import { Pagination } from '../../shared/Pagination'

export function CatalogPage() {
  const { page, setPage } = useListParams()
  const query = useApi<PagedList<Course>>(`/courses?page=${page}`)
  return (
    <div className="page">
      <div className="page-intro">
        <p className="eyebrow">
          <span />
          ВІД ЦІКАВОСТІ ДО ВМІННЯ
        </p>
        <h1>
          Наступний крок
          <br />у вашому розвитку<span className="accent">.</span>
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
      <Loaded query={query}>
        {({ items, total }) =>
          items.length > 0 ? (
            <>
              <div className="course-grid">
                {items.map((course) => (
                  <CourseCard key={course.id} course={course} />
                ))}
              </div>
              <Pagination page={page} total={total} size={12} onChange={setPage} />
            </>
          ) : (
            <Empty title="Курсів поки немає" />
          )
        }
      </Loaded>
    </div>
  )
}
