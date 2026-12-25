import { reactive, ref, shallowRef } from 'vue'
import { toFailure } from '@/features/recipe/recipeSource'

/** A value read from the server, kept by the page. An answer that arrives after a reset or a later read is dropped. */
export function useReading<T>(read: () => Promise<T>) {
  const value = shallowRef<T | null>(null)
  const failure = ref<string | null>(null)
  let turn = 0

  async function load() {
    const mine = ++turn
    failure.value = null
    try {
      const answer = await read()
      if (mine === turn) value.value = answer
    } catch (error) {
      if (mine === turn) failure.value = toFailure(error).message
    }
  }

  function reset() {
    turn++
    value.value = null
    failure.value = null
  }

  return reactive({ value, failure, load, reset })
}
