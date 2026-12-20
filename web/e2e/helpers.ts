import { expect } from '@playwright/test'
import type { Browser, Page } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

type Question = { text: string; options: string[]; correct: number }
type Content = {
  content: { modules: { key: string; questions: Question[] }[]; finalQuestions: Question[] }
}
export const curriculum = JSON.parse(
  readFileSync('../src/SharpMind.Api/Content/react-state-forms.json', 'utf8'),
) as Content
const password = process.env.Demo__Password!
export async function login(page: Page, email: string) {
  await page.goto('/login')
  await page.getByLabel('Електронна пошта').fill(email)
  await page.getByLabel('Пароль', { exact: true }).fill(password)
  await page.getByRole('button', { name: 'Увійти', exact: true }).click()
  await expect(page.getByRole('button', { name: 'Вийти', exact: true })).toBeVisible()
}
// Screenshots go to test-results by default so a test run never rewrites the
// documentation; set SCREENSHOT_DIR=../docs/screenshots to refresh the README images.
const screenshotDir = process.env.SCREENSHOT_DIR ?? 'test-results/screenshots'
export async function capture(page: Page, name: string) {
  // A fixed element would land in the middle of a picture put together from several screens. It is hidden by hand,
  // and the text cursor is left alone, because the browser policy blocks the styles that Playwright would add.
  await page.evaluate(() => {
    window.scrollTo(0, 0)
    document.querySelector<HTMLElement>('.skip-link')!.style.display = 'none'
  })
  await page.screenshot({
    path: resolve(screenshotDir, `${name}.png`),
    fullPage: true,
    caret: 'initial',
  })
}
// A page as people get it: one main heading, no violation axe can find and nothing blocked by the browser policy.
export async function accessible(page: Page) {
  await expect(page.getByRole('heading', { level: 1 })).toHaveCount(1)
  const messages = (await page.consoleMessages()).map((message) => message.text())
  expect(messages.filter((text) => text.includes('Content Security Policy'))).toEqual([])
  const result = await new AxeBuilder({ page })
    .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa', 'best-practice'])
    .analyze()
  expect(
    result.violations.map((v) => ({ id: v.id, targets: v.nodes.map((n) => n.target) })),
  ).toEqual([])
}
export async function noOverflow(page: Page) {
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
}

export async function newPage(browser: Browser, email: string) {
  const context = await browser.newContext({ viewport: { width: 1440, height: 1000 } })
  const page = await context.newPage()
  await login(page, email)
  return page
}
export async function answerCorrectly(page: Page, questions: Question[]) {
  await expect(page.getByRole('group')).toHaveCount(questions.length)
  for (const q of questions)
    await page
      .getByRole('group')
      .filter({ hasText: q.text })
      .getByRole('radio', { name: q.options[q.correct]!, exact: true })
      .check()
  await page.getByRole('button', { name: 'Завершити тест', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Знання підтверджено' })).toBeVisible()
}
