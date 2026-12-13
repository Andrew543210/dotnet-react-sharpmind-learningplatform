import type { EnrollmentState, Level, Role, Topic } from './contracts'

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
export const statuses: Record<EnrollmentState, string> = {
  Pending: 'На розгляді',
  Approved: 'Доступ відкрито',
  Rejected: 'Заявку відхилено',
}
export const roles: Record<Role, string> = {
  Student: 'Студент',
  Mentor: 'Ментор',
  Admin: 'Адміністратор',
}
