import { formatDay } from '@/features/cookbookSharing/sharingText'

export const joinPath = '/households/join'

/** The link an owner hands on: the token follows `#`, so no server is sent it when the page opens. */
export const buildInvitationLink = (token: string, origin: string) => `${origin}${joinPath}#${token}`

export const formatInvitationLine = (from: string | null, expiresAt: string) =>
  `${from ? `Link from ${from}` : 'Link'}, works until ${formatDay(expiresAt)}`

export const invitedHeading = 'You’re invited to join a household'

export const invitedLine = 'Share recipes, the week’s plan and the shopping list.'

export const onceLine = 'It works once, for 7 days. You will not see it again.'
