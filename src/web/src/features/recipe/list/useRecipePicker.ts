import { computed, onBeforeUnmount, ref, shallowRef, watch, type Ref } from 'vue'
import type { RecipeListItem } from '@/api'
import { useRecipeList } from '../useRecipes'
import { useRecipeSearch } from './useRecipeSearch'

export const pickerSearchMaxLength = 200
const searchPause = 250

/** The household's recipes for a dialog that chooses one: read when it opens, filtered by a search the member types. */
export function useRecipePicker(open: Ref<boolean>) {
  // Only read while the dialog is open, so it always shows the household's recipes as they are now.
  const everyRecipe = shallowRef<ReturnType<typeof useRecipeList> | null>(null)
  watch(
    open,
    (now) => {
      if (now) everyRecipe.value = useRecipeList()
    },
    { immediate: true },
  )

  const draft = ref('')
  const text = ref('')
  let timer: ReturnType<typeof setTimeout> | undefined
  watch(draft, (next) => {
    clearTimeout(timer)
    timer = setTimeout(() => (text.value = next.trim()), searchPause)
  })
  onBeforeUnmount(() => clearTimeout(timer))

  watch(open, (now) => {
    if (now) return
    clearTimeout(timer)
    draft.value = text.value = ''
  })

  const search = useRecipeSearch(text)

  const all = computed(() => everyRecipe.value?.data.value ?? [])
  const rows = computed<RecipeListItem[]>(() => (text.value ? (search.results.value ?? []) : all.value))
  const loading = computed(() => (text.value ? search.searching.value && !search.results.value : everyRecipe.value?.status.value === 'loading'))
  const loadFailure = computed(() =>
    text.value ? search.failure.value : everyRecipe.value?.status.value === 'failed' ? everyRecipe.value.failure.value : null,
  )

  /** Whether `rows` answer what is typed now. */
  const settled = computed(() => draft.value.trim() === text.value && !search.searching.value)

  return { draft, text, rows, loading, loadFailure, settled }
}
