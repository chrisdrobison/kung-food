import { ApiProblem, checkSignUpInvite, getSignUpStatus } from '@/api'

/** Whether only people with an invitation can create an account. Not knowing is not closed: the server refuses what it must. */
export async function isInviteOnly(): Promise<boolean> {
  try {
    return (await getSignUpStatus()).data.inviteOnly
  } catch {
    return false
  }
}

/** Whether a sign-up invite still works. Not reaching the server is not dead: the form stays, and the server refuses what it must. */
export async function loadSignUpInviteState(token: string): Promise<'usable' | 'dead' | 'unreachable'> {
  try {
    await checkSignUpInvite({ body: { token } })
    return 'usable'
  } catch (error) {
    return error instanceof ApiProblem && error.status === 404 ? 'dead' : 'unreachable'
  }
}
