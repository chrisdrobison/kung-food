import { ref, shallowRef } from 'vue'
import { type Failure, failureOf } from '@/features/recipe/recipeSource'
import { type CookbookContents, type CookbookSummary, loadCookbook, loadCookbooks } from './cookbookSource'

function useRead<T>(load: () => Promise<T>) {
  const status = ref<'loading' | 'ready' | 'failed'>('loading')
  const data = shallowRef<T | null>(null)
  const failure = ref<Failure | null>(null)

  async function run() {
    status.value = 'loading'
    try {
      data.value = await load()
      status.value = 'ready'
    } catch (error) {
      failure.value = failureOf(error)
      status.value = 'failed'
    }
  }

  void run()
  return { status, data, failure, retry: run }
}

/** The household's cookbooks by name. Read from the server every time. */
export const useCookbookList = () => useRead<CookbookSummary[]>(loadCookbooks)

/** One cookbook with its recipes in order. Read from the server every time. */
export const useCookbookRead = (cookbookId: string) => useRead<CookbookContents>(() => loadCookbook(cookbookId))
