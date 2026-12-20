import { test, expect } from '@playwright/test'
import { accessible, capture, noOverflow } from './helpers.ts'

test('ten complete courses, filters, accessible catalog and responsive layouts', async ({
  page,
}) => {
  await page.goto('/')
  await expect(page.getByRole('article')).toHaveCount(10)
  for (const width of [1440, 768, 390]) {
    await page.setViewportSize({ width, height: 1000 })
    await noOverflow(page)
    await accessible(page)
    if (width === 1440) await capture(page, 'catalog')
  }
  await page.getByRole('button', { name: 'DevOps', exact: true }).click()
  await expect(page.getByRole('article')).toHaveCount(1)
  await page.getByRole('textbox', { name: 'Пошук курсу' }).fill('NoSuchCourse')
  await page.getByRole('button', { name: 'Знайти', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'За цими умовами курсів немає' })).toBeVisible()
  await page.getByRole('button', { name: 'Очистити фільтри' }).click()
  await expect(page.getByRole('article')).toHaveCount(10)
})
