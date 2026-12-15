import { permissionWords } from './connectClaudeText'

export { permissionWords, serverAddress } from './connectClaudeText'

export const connectionsTitle = 'Connections'
export const connectionsExplanation = 'Apps you signed in to Kung Food.'
export const signInTitle = 'Connect by signing in'
export const signInSentence = 'In Claude, add a custom connector with this address, then sign in.'
export const noConnections = 'No app is connected.'
export const householdLeft = 'A household you left'

export const callsItselfWords = (name: string) => `Calls itself ${name}`
export const householdWords = (name: string | null | undefined) => `In ${name ?? householdLeft.toLowerCase()}`
export const allowedWords = (at: string) => `Allowed on ${new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' })}`
export const grantWords = (permissions: readonly string[]) => permissionWords(permissions)

export const aboutConnections = [
  'A connection lets an app use a household as you, with what you allowed, until you end it.',
  'Ending a connection stops it at once. The app has to sign in again to come back.',
  'The name an app gives itself can be anyone’s, so go by its address.',
]
