import { ApiProblem, requestPasswordReset as requestPasswordResetApi, resetPassword } from '@/api'
import { toFailure, type SignInFailure } from './useSessionStore'

export type ResetFailure = SignInFailure & { offline?: true; unusable?: true }

function toResetFailure(error: unknown): ResetFailure {
  const failure = toFailure(error)
  if (!(error instanceof ApiProblem)) return { ...failure, offline: true }
  if (error.type === 'urn:kungfood:problem:password-reset-not-usable') return { ...failure, unusable: true }
  return failure
}

export async function requestPasswordReset(email: string): Promise<ResetFailure | null> {
  try {
    await requestPasswordResetApi({ body: { email } })
    return null
  } catch (error) {
    return toResetFailure(error)
  }
}

export async function setNewPassword(token: string, newPassword: string): Promise<ResetFailure | null> {
  try {
    await resetPassword({ body: { token, newPassword } })
    return null
  } catch (error) {
    return toResetFailure(error)
  }
}
