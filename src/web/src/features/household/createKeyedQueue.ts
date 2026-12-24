/** Makes a queue that runs the jobs given for one key one after another; a failed job does not stop the next. */
export function createKeyedQueue() {
  const tails = new Map<string, Promise<unknown>>()

  return function queue<T>(key: string, job: () => Promise<T>): Promise<T> {
    const result = (tails.get(key) ?? Promise.resolve()).then(job)
    tails.set(
      key,
      result.catch(() => undefined),
    )
    return result
  }
}
