import { getSignUpStatus } from '@/api'

/** Whether only people with an invitation can create an account. Not knowing is not closed: the server refuses what it must. */
export async function isInviteOnly(): Promise<boolean> {
  try {
    return (await getSignUpStatus()).data.inviteOnly
  } catch {
    return false
  }
}
