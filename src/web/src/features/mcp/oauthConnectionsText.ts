import { describePermissions } from './connectClaudeText'

export { buildServerAddress } from './connectClaudeText'

export const connectionsTitle = 'Connections'
export const signInSentence = 'In Claude’s settings, add a custom connector, paste the connector address and sign in to Kung Food. ChatGPT is similar.'
export const householdLeft = 'a household you left'

/** What an app may do and where: "Read only, in The Robins". */
export const describeConnection = (permissions: readonly string[], householdName: string | null | undefined) =>
  `${describePermissions(permissions)}, in ${householdName ?? householdLeft}`

export const aboutConnections = [
  'Connect Claude or ChatGPT to ask about your recipes, plan meals or fill the shopping list by chatting.',
  'Apps you connect are listed here. Each acts as you, within what you allowed, until you end the connection or leave it unused for 30 days.',
]
