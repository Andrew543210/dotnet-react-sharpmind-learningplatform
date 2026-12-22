import type { User } from '../../shared/contracts'

// Where a person starts after signing in: students at their courses, staff at the workshop.
export const homeOf = (user: User) => (user.role === 'Student' ? '/my-learning' : '/studio')
