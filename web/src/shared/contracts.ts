// The shapes of the API responses and requests, kept in one place to match the server contracts.
export type PagedList<T> = { items: T[]; total: number; page: number }
export type Role = 'Student' | 'Mentor' | 'Admin'
export type Topic = 'Programming' | 'WebDevelopment' | 'DataScience' | 'DevOps'
export type Level = 'Beginner' | 'Intermediate' | 'Advanced'
export type User = { id: string; fullName: string; email: string; role: Role }
export type Course = {
  id: number
  slug: string
  title: string
  description: string
  topic: Topic
  level: Level
  mentorName: string
  moduleCount: number
  minutes: number
  isPublished: boolean
  isArchived: boolean
  version: number
}
export type Rules = {
  modulePass: number
  practicePass: number
  finalPass: number
  questionsPerTest: number
  moduleAttemptsPerDay: number
  finalAttemptsPerDay: number
  cooldownSeconds: number
  rubric: { correctness: number; reasoning: number; testing: number; clarity: number }
}
