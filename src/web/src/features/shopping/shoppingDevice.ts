import type { ShoppingListDetail } from '@/api'
import { getOfflineEpoch, readOffline, writeOffline } from '@/features/offline/offlineStore'
import type { QueuedShoppingChange } from './shoppingQueue'

/** The list as the device last had it, and when it was last read from or changed on the server. */
export interface DeviceCopy {
  list: ShoppingListDetail
  syncedAt: string
}

const buildCopyKey = (householdId: string) => `shopping:${householdId}`
const buildQueueKey = (householdId: string) => `shopping-queue:${householdId}`

export const readCopy = (householdId: string) => readOffline<DeviceCopy>(buildCopyKey(householdId))
export const readQueue = (householdId: string) => readOffline<QueuedShoppingChange[]>(buildQueueKey(householdId))
export const writeCopy = (householdId: string, copy: DeviceCopy, since = getOfflineEpoch()) => writeOffline(buildCopyKey(householdId), copy, since)
export const writeQueue = (householdId: string, queue: QueuedShoppingChange[], since = getOfflineEpoch()) =>
  writeOffline(buildQueueKey(householdId), queue, since)
