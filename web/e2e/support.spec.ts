import { test, expect } from '@playwright/test'
import { login, noOverflow } from './helpers.ts'

test('student support request receives a private administrator reply', async ({ browser }) => {
  const student = await browser.newPage({ viewport: { width: 390, height: 844 } })
  const admin = await browser.newPage()
  await login(student, 'student@demo.sharpmind.test')
  await student.getByRole('link', { name: 'Підтримка', exact: true }).click()
  await student.getByLabel('Тема', { exact: true }).fill('Питання про навчальний доступ')
  await student
    .getByLabel('Що трапилося?')
    .fill('Підкажіть, як отримати доступ до матеріалів після схвалення заявки ментором.')
  await student.getByRole('button', { name: 'Надіслати звернення' }).click()
  await expect(student.getByText('Очікує відповіді', { exact: true })).toBeVisible()
  await noOverflow(student)
  await login(admin, 'admin@demo.sharpmind.test')
  await admin.getByRole('link', { name: 'Підтримка', exact: true }).click()
  const ticket = admin.getByRole('article').filter({ hasText: 'Питання про навчальний доступ' })
  const reply =
    'Відкрийте «Моє навчання» після схвалення заявки. У картці курсу з’явиться посилання на програму.'
  await ticket.getByLabel('Відповідь', { exact: true }).fill(reply)
  await ticket.getByRole('button', { name: 'Відповісти й закрити' }).click()
  await expect(ticket.getByText('Вирішено', { exact: true })).toBeVisible()
  await student.reload()
  await expect(student.getByText(reply, { exact: true })).toBeVisible()
  await student.close()
  await admin.close()
})
