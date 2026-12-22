import type { CurriculumModule, EditableCourse, Question } from '../../shared/contracts'
import { same } from '../../shared/same'

export const maxModules = 20

export const emptyCourse: EditableCourse = {
  id: 0,
  slug: '',
  title: '',
  description: '',
  topic: 'Programming',
  level: 'Beginner',
  isPublished: false,
  isArchived: false,
  version: 0,
  content: { outcomes: [], prerequisites: '', modules: [], finalQuestions: [] },
  contentLocked: false,
  mentorId: '',
}

const written = ({ slug, title, description, topic, level, content }: EditableCourse) => ({
  slug,
  title,
  description,
  topic,
  level,
  content,
})
// Whether two states hold the same text, whatever the version and publication say.
export const sameWritten = (a: EditableCourse, b: EditableCourse) => same(written(a), written(b))

// Empty lines in the outcomes field are editing artefacts, not learning outcomes. The server trims the title and
// description too, so the saved form matches what it stores.
export const tidy = (course: EditableCourse): EditableCourse => ({
  ...course,
  title: course.title.trim(),
  description: course.description.trim(),
  content: {
    ...course.content,
    outcomes: course.content.outcomes.map((x) => x.trim()).filter(Boolean),
  },
})

export const blankQuestions = (count: number): Question[] =>
  Array.from({ length: count }, () => ({
    id: crypto.randomUUID(),
    text: '',
    options: ['', '', '', ''],
    correct: 0,
    explanation: '',
  }))

export const blankModule = (questions: number): CurriculumModule => ({
  key: `module-${crypto.randomUUID()}`,
  title: '',
  minutes: 120,
  lesson: '',
  practice: '',
  questions: blankQuestions(questions),
})

export const replaceAt = <T>(items: T[], index: number, next: T) =>
  items.map((item, i) => (i === index ? next : item))
export const removeAt = <T>(items: T[], index: number) => items.filter((_, i) => i !== index)
export function moveBy<T>(items: T[], index: number, delta: number) {
  const next = [...items]
  next.splice(index + delta, 0, ...next.splice(index, 1))
  return next
}
