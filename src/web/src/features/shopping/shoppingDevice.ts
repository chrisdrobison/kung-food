import type { ShoppingListDetail } from '@/api'
import { offlineEpoch, readOffline, writeOffline } from '@/features/offline/offlineStore'
import type { Queued } from './shoppingQueue'

/** The list as the device last had it, and when it was last read from or changed on the server. */
export interface DeviceCopy {
  list: ShoppingListDetail
  syncedAt: string
}

const copyKey = (householdId: string) => `shopping:${householdId}`
const queueKey = (householdId: string) => `shopping-queue:${householdId}`

export const readCopy = (householdId: string) => readOffline<DeviceCopy>(copyKey(householdId))
export const readQueue = (householdId: string) => readOffline<Queued[]>(queueKey(householdId))
export const writeCopy = (householdId: string, copy: DeviceCopy, since = offlineEpoch()) => writeOffline(copyKey(householdId), copy, since)
export const writeQueue = (householdId: string, queue: Queued[], since = offlineEpoch()) =>
  writeOffline(queueKey(householdId), queue, since)
