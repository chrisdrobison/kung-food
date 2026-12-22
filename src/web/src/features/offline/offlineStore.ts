const databaseName = 'kung-food-offline'
const storeName = 'entries'
const ownerKey = 'owner'

let epoch = 0
const clearedListeners = new Set<() => void>()
let queue: Promise<unknown> = Promise.resolve()

const runInTurn = <T>(work: () => Promise<T>) => {
  const next = queue.then(work, work)
  queue = next.catch(() => undefined)
  return next
}

function open() {
  return new Promise<IDBDatabase>((resolve, reject) => {
    if (typeof indexedDB === 'undefined') return reject(new Error('IndexedDB is not available.'))
    const request = indexedDB.open(databaseName, 1)
    request.onupgradeneeded = () => request.result.createObjectStore(storeName)
    request.onsuccess = () => resolve(request.result)
    request.onerror = () => reject(request.error)
  })
}

async function transact<T>(mode: IDBTransactionMode, use: (store: IDBObjectStore) => IDBRequest<T>) {
  const database = await open()
  try {
    return await new Promise<T>((resolve, reject) => {
      const request = use(database.transaction(storeName, mode).objectStore(storeName))
      request.onsuccess = () => resolve(request.result)
      request.onerror = () => reject(request.error)
    })
  } finally {
    database.close()
  }
}

/** Changes whenever the stored data is cleared. A write that began before a change is dropped. */
export const getOfflineEpoch = () => epoch

export const readOffline = <T>(key: string) =>
  runInTurn(async () => {
    try {
      return (await transact('readonly', (store) => store.get(key))) as T | undefined
    } catch {
      return undefined
    }
  })

/** Every value whose key starts with the prefix, in key order. */
export const readOfflineWithPrefix = <T>(prefix: string) =>
  runInTurn(async () => {
    try {
      return (await transact('readonly', (store) => store.getAll(IDBKeyRange.bound(prefix, `${prefix}\uffff`)))) as T[]
    } catch {
      return [] as T[]
    }
  })

export const writeOffline = (key: string, value: unknown, since = epoch) =>
  runInTurn(async () => {
    if (since !== epoch) return
    try {
      await transact('readwrite', (store) => store.put(value, key))
    } catch {
      // Without storage the app still works online.
    }
  })

export const removeOffline = (key: string, since = epoch) =>
  runInTurn(async () => {
    if (since !== epoch) return
    try {
      await transact('readwrite', (store) => store.delete(key))
    } catch {
      // Nothing was stored.
    }
  })

/** Calls `listener` whenever everything kept was removed, so a feature can drop what it holds in memory. Returns how to stop. */
export function onOfflineCleared(listener: () => void) {
  clearedListeners.add(listener)
  return () => clearedListeners.delete(listener)
}

/** Removes everything kept for offline use. Call on sign-out. */
export function clearOffline() {
  epoch++
  for (const listener of [...clearedListeners]) listener()
  return runInTurn(async () => {
    try {
      await transact('readwrite', (store) => store.clear())
    } catch {
      // Nothing was stored.
    }
  })
}

/** Keeps one account's data on the device: another account's data is removed first. */
export function bindOfflineAccount(accountId: string) {
  return runInTurn(async () => {
    try {
      const owner = await transact('readonly', (store) => store.get(ownerKey))
      if (owner === accountId) return
      if (owner !== undefined) {
        epoch++
        for (const listener of [...clearedListeners]) listener()
        await transact('readwrite', (store) => store.clear())
      }
      await transact('readwrite', (store) => store.put(accountId, ownerKey))
    } catch {
      // Nothing was stored.
    }
  })
}
