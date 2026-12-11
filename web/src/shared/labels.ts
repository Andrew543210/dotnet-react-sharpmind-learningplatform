import type { Level, Topic } from './contracts'

export const topics: Record<Topic, string> = {
  Programming: 'Програмування',
  WebDevelopment: 'Веброзробка',
  DataScience: 'Data Science',
  DevOps: 'DevOps',
}
export const levels: Record<Level, string> = {
  Beginner: 'Початковий',
  Intermediate: 'Середній',
  Advanced: 'Просунутий',
}
