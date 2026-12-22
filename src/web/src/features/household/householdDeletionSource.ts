import { deleteOwnHousehold, dismissHouseholdDeletionNotice, getHouseholdDeletionPreview, listHouseholdDeletionNotices } from '@/api'

export const loadHouseholdDeletionPreview = async (householdId: string) => (await getHouseholdDeletionPreview({ path: { householdId } })).data

export const deleteHousehold = (householdId: string, name: string) => deleteOwnHousehold({ path: { householdId }, body: { name } })

export const loadDeletionNotices = async () => (await listHouseholdDeletionNotices()).data

export const dismissDeletionNotice = (id: string) => dismissHouseholdDeletionNotice({ path: { id } })
