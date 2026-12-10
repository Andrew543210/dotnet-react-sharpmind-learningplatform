import type { Rules } from '../shared/contracts'

// What GET /api/courses/rules returns; the backend test of that endpoint pins the same numbers.
export const rules: Rules = {
  modulePass: 70,
  practicePass: 60,
  finalPass: 80,
  questionsPerTest: 10,
  moduleAttemptsPerDay: 10,
  finalAttemptsPerDay: 5,
  cooldownSeconds: 60,
  rubric: { correctness: 40, reasoning: 25, testing: 25, clarity: 10 },
}
