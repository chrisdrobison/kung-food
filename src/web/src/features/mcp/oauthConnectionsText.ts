import { describePermissions } from './connectClaudeText'

export { buildServerAddress } from './connectClaudeText'

export const connectionsTitle = 'Connections'
export const signInSentence = 'In Claude, add a custom connector with this address, then sign in.'
export const householdLeft = 'a household you left'

/** What an app may do and where: "Read only, in The Robins". */
export const describeConnection = (permissions: readonly string[], householdName: string | null | undefined) =>
  `${describePermissions(permissions)}, in ${householdName ?? householdLeft}`

export const aboutConnections = [
  'A connection lets an app use a household as you, with what you allowed, until you end it.',
  'Ending a connection stops it at once. The app has to sign in again to come back.',
  'The name an app gives itself can be anyone’s, so go by its address.',
]
