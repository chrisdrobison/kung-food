import { joinWithAnd } from '@/features/text/joinWithAnd'

const appNames: Record<string, string> = { 'claude.ai': 'Claude', 'chatgpt.com': 'ChatGPT' }

/** Names an app by the address it proved, never by the name it gives itself. */
export const nameApp = (clientHost: string) => (Object.hasOwn(appNames, clientHost) ? appNames[clientHost]! : clientHost)

/** "Claude, ChatGPT and 2 tokens", or "None". */
export function describeConnectedApps(clientHosts: readonly string[], tokens: number): string {
  const apps = [...new Set(clientHosts.map(nameApp))]
  const counted = tokens === 0 ? [] : [tokens === 1 ? '1 token' : `${tokens} tokens`]
  return joinWithAnd([...apps, ...counted]) || 'None'
}
