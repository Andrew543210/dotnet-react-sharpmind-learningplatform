import type { ModuleStatus, Rules } from '../../shared/contracts'

export const moduleDone = (state: ModuleStatus | undefined, rules: Rules) =>
  state !== undefined &&
  state.read &&
  state.quizScore >= rules.modulePass &&
  state.practiceGrade >= rules.practicePass
