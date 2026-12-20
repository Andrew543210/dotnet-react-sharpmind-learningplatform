import { test, expect } from '@playwright/test'
import { accessible, answerCorrectly, capture, curriculum, newPage, noOverflow } from './helpers.ts'

test('student request, mentor decision, learning, grading and verifiable certificate', async ({
  browser,
}) => {
  const student = await newPage(browser, 'student@demo.sharpmind.test')
  const mentor = await newPage(browser, 'mentor2@demo.sharpmind.test')
  let courseId = ''

  await test.step('the student applies and the mentor approves', async () => {
    await student.goto('/')
    await student.getByRole('link', { name: 'React • стан, форми та API', exact: true }).click()
    await expect(student).toHaveURL(/\/courses\/\d+$/)
    courseId = new URL(student.url()).pathname.split('/').pop()!
    await student.getByRole('button', { name: 'Подати заявку', exact: true }).click()
    await expect(
      student.getByText('Заявка на розгляді. Ментор відкриє доступ після схвалення.'),
    ).toBeVisible()
    await mentor.goto('/studio')
    await mentor.getByRole('button', { name: 'Заявки студентів' }).click()
    await mentor.getByRole('button', { name: 'Схвалити', exact: true }).click()
    await expect(mentor.getByRole('heading', { name: 'Нових заявок немає' })).toBeVisible()
  })

  for (const [index, module] of curriculum.content.modules.entries()) {
    await test.step(`module ${module.key}: the lesson is read`, async () => {
      await student.goto(`/learn/${courseId}/${module.key}`)
      await expect(
        student.getByRole('heading', { name: 'Відео англійською', exact: true }),
      ).toBeVisible()
      await student.getByRole('button', { name: 'Позначити прочитаним' }).click()
      await expect(student.getByRole('button', { name: 'Прочитано', exact: true })).toBeDisabled()
      if (index > 0) return
      await accessible(student)
      await capture(student, 'lesson-desktop')
      await student.setViewportSize({ width: 390, height: 844 })
      await noOverflow(student)
      await accessible(student)
      await capture(student, 'lesson-mobile')
      await student.setViewportSize({ width: 1440, height: 1000 })
    })

    await test.step(`module ${module.key}: the test is passed`, async () => {
      await student.goto(`/quiz/${courseId}/${module.key}`)
      await expect(student.getByRole('group')).toHaveCount(10)
      if (index === 0) await accessible(student)
      await answerCorrectly(student, module.questions)
      if (index === 0) await accessible(student)
    })

    await test.step(`module ${module.key}: the practice is sent and graded`, async () => {
      await student.goto(`/learn/${courseId}/${module.key}?tab=practice`)
      await student
        .getByLabel('Код, пояснення та перевірки')
        .fill(
          'Перевірка наскрізного навчального сценарію. Реалізація, пояснення рішення та перевірки граничних випадків наведені в цій тестовій відповіді; це не реальна робота студента.',
        )
      if (index === 0) await accessible(student)
      await student.getByRole('button', { name: 'Надіслати ментору' }).click()
      await expect(
        student.getByText('Робота в черзі перевірки. Результат з’явиться тут.'),
      ).toBeVisible()
      await mentor.goto('/studio?tab=submissions')
      const work = mentor.getByRole('article').filter({ hasText: 'Марія Шевченко' })
      await work.getByLabel('Коректність / 40').fill('35')
      await work.getByLabel('Обґрунтування / 25').fill('20')
      await work.getByLabel('Перевірки / 25').fill('20')
      await work.getByLabel('Зрозумілість / 10').fill('8')
      await work
        .getByLabel('Відгук: що вдалося та що покращити')
        .fill(
          'Наскрізна тестова перевірка: оцінювання та відгук збережені за погодженими критеріями.',
        )
      if (index === 0) await accessible(mentor)
      await work.getByRole('button', { name: 'Зберегти оцінку й відгук' }).click()
      await expect(mentor.getByRole('heading', { name: 'Черга перевірки порожня' })).toBeVisible()
    })
  }

  await test.step('the final test gives a certificate anyone can verify', async () => {
    await student.goto(`/quiz/${courseId}/final`)
    await answerCorrectly(student, curriculum.content.finalQuestions)
    await student.getByRole('link', { name: 'До програми', exact: true }).click()
    await student.getByRole('button', { name: 'Отримати сертифікат' }).click()
    await expect(
      student.getByRole('heading', { name: 'Марія Шевченко', exact: true }),
    ).toBeVisible()
    await accessible(student)
    await capture(student, 'certificate')
    const visitor = await (await browser.newContext()).newPage()
    await visitor.goto(student.url())
    await expect(visitor.getByText('Справжність підтверджено', { exact: false })).toBeVisible()
    await student.goto('/my-learning')
    await expect(student.getByRole('progressbar', { name: 'Прогрес 100%' })).toBeVisible()
  })
})
