import { formatShortDay } from './adminDateText'

export const heading = 'Open invites'

export const infoLabel = 'About sign-up invites'

export const infoText =
  'A link that lets one new person make an account and a household of their own, even when sign-ups are invite only. It works once, for 14 days. If you enter an email, only that address can use it. To add someone to a household that exists, its owner invites them instead.'

export const makeLabel = 'Make an invite'

export const panelSentence = 'One new person can use it, for 14 days. They get a household of their own.'

export const emailLabel = 'Email (optional)'

export const emailPlaceholder = 'name@example.com'

export const sendEmailLabel = 'Email the link'

export const submitLabel = 'Make the link'

export const formatLinkLabel = (email: string) => `Link for ${email || 'anyone'}`

export const copyLabel = 'Copy'

export const doneLabel = 'Done'

export const onceText = "Copy this link now. It won't be shown again."

export const formatSentNotice = (email: string) => `Sent to ${email}.`

export const notSentText = "The email didn't send. Copy the link instead."

export const formatUnsentNotice = (email: string) => `The email to ${email} didn't send. Cancel the invite and make a new one.`

export const formatInvitee = (email: string | null | undefined) => email ?? 'Anyone'

export const formatInviteTerms = (invite: { expiresAt: string; madeBy: string }) => `Works until ${formatShortDay(invite.expiresAt)}, made by ${invite.madeBy}`

export const cancelLabel = 'Cancel'

export const formatCancelAriaLabel = (email: string | null | undefined) => `Cancel the invite for ${email ?? 'anyone'}`

export const emptyText = 'No open invites.'

export const loadFailedText = 'Could not load the sign-up invites. Check your connection and reload.'
