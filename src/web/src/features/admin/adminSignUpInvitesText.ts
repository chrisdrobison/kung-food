export const heading = 'Sign-up invites'

export const infoLabel = 'About sign-up invites'

export const infoText =
  'A link that lets one new person make an account and a household of their own, even when sign-ups are invite only. It works once, for 14 days. If you enter an email, only that address can use it. To add someone to a household that exists, its owner invites them instead.'

export const makeLabel = 'Make a sign-up invite'

export const emailLabel = 'Email (optional)'

export const sendEmailLabel = 'Email the link'

export const submitLabel = 'Make invite'

export const linkLabel = 'Link'

export const copyLabel = 'Copy'

export const onceText = "Copy this link now. It won't be shown again."

export const formatSentNotice = (email: string) => `Sent to ${email}.`

export const notSentText = "The email didn't send. Copy the link instead."

export const formatInvitee = (email: string | null | undefined) => email ?? 'Anyone'

export const revokeLabel = 'Revoke'

export const formatRevokeAriaLabel = (email: string | null | undefined) => `Revoke the invite for ${formatInvitee(email)}`

export const emptyText = 'No open invites.'

export const loadFailedText = 'Could not load the sign-up invites. Check your connection and reload.'

export const formatInviteExpiry = (at: string) =>
  new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'short', year: 'numeric' })
