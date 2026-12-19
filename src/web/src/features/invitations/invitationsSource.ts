import { acceptInvitation, createInvitation, listInvitations, revokeInvitation, type HouseholdSummary } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

export interface OpenInvitation {
  id: string
  createdBy: string
  expiresAt: string
}

export async function loadInvitations(): Promise<OpenInvitation[]> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await listInvitations({ path: { householdId } })
  return data.map(({ id, createdBy, expiresAt }) => ({ id, createdBy, expiresAt }))
}

export async function makeInvitation(): Promise<{ id: string; token: string }> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await createInvitation({ path: { householdId } })
  return { id: data.id, token: data.token }
}

export async function withdrawInvitation(invitationId: string) {
  const householdId = await useHouseholdStore().resolve()
  await revokeInvitation({ path: { householdId, invitationId } })
}

export async function acceptToken(token: string): Promise<HouseholdSummary> {
  return (await acceptInvitation({ body: { token } })).data
}
