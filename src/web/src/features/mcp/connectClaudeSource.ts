import { listAccessTokens, makeAccessToken, revokeAccessToken, type AccessTokenDetail, type MadeAccessToken } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

export async function loadTokens(): Promise<AccessTokenDetail[]> {
  const householdId = await useHouseholdStore().resolve()
  return (await listAccessTokens({ path: { householdId } })).data
}

export async function makeToken(name: string, permissions: string[]): Promise<MadeAccessToken> {
  const householdId = await useHouseholdStore().resolve()
  return (await makeAccessToken({ path: { householdId }, body: { name, permissions } })).data
}

export async function revokeToken(tokenId: string): Promise<void> {
  const householdId = await useHouseholdStore().resolve()
  await revokeAccessToken({ path: { householdId, tokenId } })
}
