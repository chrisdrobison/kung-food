export interface Read<T> {
  value: T | null
  failure: string | null
}

export type ReadState = 'ready' | 'offline' | 'failed' | 'loading'

export function findReadState(read: Read<unknown>, online: boolean): ReadState {
  if (read.value !== null) return 'ready'
  if (!online) return 'offline'
  return read.failure ? 'failed' : 'loading'
}

/** A row's value: the value read, or why there is none. */
export function describeReading<T>(read: Read<T>, online: boolean, format: (value: T) => string): string {
  const state = findReadState(read, online)
  if (state === 'ready') return format(read.value!)
  return { offline: 'Needs a connection', failed: 'Could not load', loading: 'Loading…' }[state]
}
