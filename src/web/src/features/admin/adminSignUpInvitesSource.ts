import { listSignUpInvites, makeSignUpInvite, revokeSignUpInvite, type SignUpInviteList } from '@/api'

export type SignUpInvites = SignUpInviteList

export async function loadSignUpInvites(): Promise<SignUpInvites> {
  return (await listSignUpInvites()).data
}

export async function makeInvite(email: string, sendEmail: boolean) {
  const trimmed = email.trim()
  return (await makeSignUpInvite({ body: { email: trimmed || null, sendEmail } })).data
}

export const revokeInvite = (id: string) => revokeSignUpInvite({ path: { id } })

/** The link the admin hands on: the token follows `#`, so no server is sent it when the page opens. */
export const buildSignUpInviteLink = (token: string, origin: string) => `${origin}/register#${token}`
