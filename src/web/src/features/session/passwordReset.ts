import { ApiProblem, requestPasswordReset as requestPasswordResetApi, resetPassword } from '@/api'
import { failureOf, type Failure } from './useSessionStore'

export type ResetFailure = Failure & { offline?: true; unusable?: true }

function resetFailureOf(error: unknown): ResetFailure {
  const failure = failureOf(error)
  if (!(error instanceof ApiProblem)) return { ...failure, offline: true }
  if (error.type === 'urn:kungfood:problem:password-reset-not-usable') return { ...failure, unusable: true }
  return failure
}

export async function requestPasswordReset(email: string): Promise<ResetFailure | null> {
  try {
    await requestPasswordResetApi({ body: { email } })
    return null
  } catch (error) {
    return resetFailureOf(error)
  }
}

export async function setNewPassword(token: string, newPassword: string): Promise<ResetFailure | null> {
  try {
    await resetPassword({ body: { token, newPassword } })
    return null
  } catch (error) {
    return resetFailureOf(error)
  }
}
