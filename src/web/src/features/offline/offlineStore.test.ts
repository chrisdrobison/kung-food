import 'fake-indexeddb/auto'
import { beforeEach, describe, expect, it } from 'vitest'
import { bindOfflineAccount, clearOffline, getOfflineEpoch, readOffline, writeOffline } from './offlineStore'

beforeEach(async () => {
  await clearOffline()
})

describe('what is kept for offline use', () => {
  it('reads back what was written', async () => {
    await writeOffline('recipes:h1', [{ id: 'a' }])
    expect(await readOffline('recipes:h1')).toEqual([{ id: 'a' }])
    expect(await readOffline('recipes:other')).toBeUndefined()
  })

  it('is removed by clearing', async () => {
    await writeOffline('k', 1)
    await clearOffline()
    expect(await readOffline('k')).toBeUndefined()
  })

  it('ignores a write that began before a clear', async () => {
    const since = getOfflineEpoch()
    await clearOffline()
    await writeOffline('k', 1, since)
    expect(await readOffline('k')).toBeUndefined()
  })

  it('keeps a write that began before the same account was bound', async () => {
    await bindOfflineAccount('ann')
    const since = getOfflineEpoch()
    await bindOfflineAccount('ann')
    await writeOffline('k', 1, since)
    expect(await readOffline('k')).toBe(1)
  })

  it('keeps a write that began before the first account was bound', async () => {
    const since = getOfflineEpoch()
    await bindOfflineAccount('ann')
    await writeOffline('k', 1, since)
    expect(await readOffline('k')).toBe(1)
  })

  it('keeps the data of the same account and removes it for another', async () => {
    await bindOfflineAccount('ann')
    await writeOffline('k', 'ann data')
    await bindOfflineAccount('ann')
    expect(await readOffline('k')).toBe('ann data')
    await bindOfflineAccount('bob')
    expect(await readOffline('k')).toBeUndefined()
  })
})
