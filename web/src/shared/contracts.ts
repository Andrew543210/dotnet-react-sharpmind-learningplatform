export type Role = 'Student' | 'Mentor' | 'Admin'
export type User = { id: string; fullName: string; email: string; role: Role }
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
