import type { EditableCourse } from '../../shared/contracts'
import { same } from '../../shared/same'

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
