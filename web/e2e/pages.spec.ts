import { test, expect } from '@playwright/test'
import { accessible, login, noOverflow } from './helpers.ts'

// Every page is checked by axe and on a phone width, with the data the seeded people see.
const pages = {
  visitor: ['/login', '/register', '/about', '/courses/1', '/courses/999999', '/nothing-here'],
  student: ['/my-learning', '/courses/1', '/support', '/account', '/studio'],
  mentor2: [
    '/studio',
    '/studio?tab=enrollments&all=true',
    '/studio?tab=submissions&all=true',
    '/studio/courses/new',
  ],
  admin: ['/admin', '/studio', '/support', '/studio/courses/1'],
}

for (const [role, paths] of Object.entries(pages))
  test(`pages of the ${role} are accessible and fit a phone`, async ({ page }) => {
    if (role !== 'visitor') await login(page, `${role}@demo.sharpmind.test`)
    for (const path of paths)
      await test.step(path, async () => {
        await page.setViewportSize({ width: 1440, height: 1000 })
        await page.goto(path)
        await expect(page.getByRole('heading').first()).toBeVisible()
        await expect(page.getByText('Завантажуємо дані…')).toHaveCount(0)
        await accessible(page)
        await page.setViewportSize({ width: 390, height: 844 })
        await noOverflow(page)
        await accessible(page)
      })
  })
