import { listAccessTokens, makeAccessToken, revokeAccessToken, type AccessTokenDetail, type AccessTokenPermission, type MadeAccessToken } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

export async function loadTokens(): Promise<AccessTokenDetail[]> {
  const householdId = await useHouseholdStore().resolve()
  return (await listAccessTokens({ path: { householdId } })).data
}

export async function makeToken(name: string, permission: AccessTokenPermission): Promise<MadeAccessToken> {
  const householdId = await useHouseholdStore().resolve()
  return (await makeAccessToken({ path: { householdId }, body: { name, permission } })).data
}

export async function revokeToken(tokenId: string): Promise<void> {
  const householdId = await useHouseholdStore().resolve()
  await revokeAccessToken({ path: { householdId, tokenId } })
}
