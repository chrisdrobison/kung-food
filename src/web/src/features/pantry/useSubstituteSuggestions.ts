import { computed, ref, shallowRef, watch, type Ref } from 'vue'
import type { RecipePantryFitDetail } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { checkModelAvailable } from '@/features/models/modelUsageSource'
import { getFailureMessage, loadSubstituteSuggestions } from './pantrySource'

/** What a model suggested for the lines of one recipe to buy. Kept only while the page is open, and only asked for when the member presses the button. */
export function useSubstituteSuggestions(recipeId: string, fit: Ref<RecipePantryFitDetail | null | undefined>) {
  const online = useOnline()
  const modelOffered = ref(false)
  const asking = ref(false)
  const answered = ref(false)
  const refusal = ref<string | null>(null)
  const suggestions = shallowRef(new Map<string, { foods: string[]; sentence: string | null }>())

  const anyToBuy = computed(() => fit.value?.lines.some((line) => line.fit === 'ToBuy') ?? false)
  const offered = computed(() => anyToBuy.value && modelOffered.value && online.value)

  let checked = false
  watch(
    anyToBuy,
    async (now) => {
      if (!now || checked) return
      checked = true
      modelOffered.value = await checkModelAvailable()
    },
    { immediate: true },
  )

  async function ask() {
    if (asking.value) return
    asking.value = true
    refusal.value = null
    try {
      const answer = await loadSubstituteSuggestions(recipeId)
      suggestions.value = new Map(answer.suggestions.map((suggestion) => [suggestion.lineId, { foods: suggestion.foods, sentence: suggestion.sentence ?? null }]))
      answered.value = true
    } catch (error) {
      refusal.value = getFailureMessage(error)
    } finally {
      asking.value = false
    }
  }

  return { offered, asking, ask, suggestions, none: computed(() => answered.value && suggestions.value.size === 0 && refusal.value === null), refusal }
}
