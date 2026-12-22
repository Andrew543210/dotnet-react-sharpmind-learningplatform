// The shapes of the API responses and requests, kept in one place to match the server contracts.
export type PagedList<T> = { items: T[]; total: number; page: number }
export type Role = 'Student' | 'Mentor' | 'Admin'
export type Topic = 'Programming' | 'WebDevelopment' | 'DataScience' | 'DevOps'
export type Level = 'Beginner' | 'Intermediate' | 'Advanced'
// The key of the course-wide final test, kept apart from module keys.
export const finalKey = 'final'
export type EnrollmentState = 'Pending' | 'Approved' | 'Rejected'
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
export type ModuleStatus = { key: string; read: boolean; quizScore: number; practiceGrade: number }
export type Submission = {
  id: string
  moduleKey: string
  answer: string
  grade: number | null
  feedback: string
  rubric: number[]
  submittedAt: string
}
export type LearningStatus = {
  modules: ModuleStatus[]
  finalScore: number
  finalUnlocked: boolean
  canCertify: boolean
  progress: number
  certificateId: string | null
  attempts: { id: string; assessmentKey: string; score: number; submittedAt: string }[]
  submissions: Submission[]
}
export type CourseDetail = {
  course: Course
  outcomes: string[]
  prerequisites: string
  modules: { key: string; title: string; minutes: number }[]
  enrollment: { id: number; status: EnrollmentState; decisionReason: string } | null
  status: LearningStatus | null
  rules: Rules
}
export type Question = {
  id: string
  text: string
  options: string[]
  correct: number
  explanation: string
}
export type CurriculumModule = {
  key: string
  title: string
  minutes: number
  lesson: string
  practice: string
  questions: Question[]
}
export type Curriculum = {
  outcomes: string[]
  prerequisites: string
  modules: CurriculumModule[]
  finalQuestions: Question[]
}
export type ModulePage = {
  key: string
  title: string
  lesson: string
  practice: string
  course: { id: number; title: string }
  modules: CourseDetail['modules']
  rules: CourseDetail['rules']
  status: LearningStatus
  media: Media[]
}
export type Quiz = {
  key: string
  passScore: number
  dailyAttempts: number
  cooldownSeconds: number
  questions: { id: string; text: string; options: string[] }[]
  attempts: { id: string; score: number; submittedAt: string }[]
}
export type QuizResult = {
  score: number
  passed: boolean
  // Empty after a failed attempt: the server reveals correct options only after a pass.
  feedback: {
    id: string
    text: string
    selected: number
    correct: number
    options: string[]
    explanation: string
  }[]
}
export type Account = User & { isDisabled: boolean }
export type EditableCourse = {
  id: number
  slug: string
  title: string
  description: string
  topic: Topic
  level: Level
  isPublished: boolean
  isArchived: boolean
  version: number
  content: Curriculum
  contentLocked: boolean
  mentorId: string
}
export type Certificate = {
  id: string
  fullName: string
  courseTitle: string
  mentorName: string
  finalScore: number
  issuedAt: string
}
export type RankingRow = { rank: number; alias: string; isMe: boolean; points: number }
export type Mentor = { id: string; fullName: string }
export type StaffCourse = {
  id: number
  title: string
  isPublished: boolean
  isArchived: boolean
  students: number
  pending: number
  certificates: number
  mentorName: string
  version: number
}
export type StaffEnrollment = {
  id: number
  courseId: number
  courseTitle: string
  studentName: string
  status: EnrollmentState
  decisionReason: string
  requestedAt: string
}
export type Review = Submission & {
  courseId: number
  courseTitle: string
  moduleTitle: string
  studentName: string
}
export type Ticket = {
  id: string
  subject: string
  message: string
  reply: string
  createdAt: string
  resolvedAt: string | null
  userName: string
}
export type Media = {
  id: string
  title: string
  contentType: string
  transcript: string
  length: number
  hasCaptions: boolean
  moduleKey?: string
}
export type DashboardCourse = {
  course: Course
  enrollmentStatus: EnrollmentState
  decisionReason: string
  status: { progress: number; certificateId: string | null } | null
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
