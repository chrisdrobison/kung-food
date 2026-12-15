import { endOAuthConnection, listOAuthConnections, type OAuthConnectionDetail } from '@/api'

export async function loadConnections(): Promise<OAuthConnectionDetail[]> {
  return (await listOAuthConnections()).data
}

export async function endConnection(connectionId: string): Promise<void> {
  await endOAuthConnection({ path: { connectionId } })
}
