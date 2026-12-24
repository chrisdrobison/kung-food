import { describePermissions } from './connectClaudeText'

export { buildServerAddress } from './connectClaudeText'

export const householdLeft = 'a household you left'

/** What an app may do and where: "Read only, in The Robins". */
export const describeConnection = (permissions: readonly string[], householdName: string | null | undefined) =>
  `${describePermissions(permissions)}, in ${householdName ?? householdLeft}`

export const needsConnection = 'Connected apps need a connection.'

export const connectSteps = ['Copy the address below.', 'Add it as a connector in the app’s settings.', 'Sign in to Kung Food when it asks.']

export const aboutConnections = [
  'Connect Claude or ChatGPT to ask about your recipes, plan meals or fill the shopping list by chatting.',
  'Apps you connect are listed here. Each acts as you, within what you allowed, until you end the connection or leave it unused for 30 days.',
]
