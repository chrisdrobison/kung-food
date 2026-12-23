import { computed, shallowRef } from 'vue'
import { useCookLog } from '@/features/cookLog/useCookLog'
import { readKeptRecipeList } from './recipeSource'
import { chooseToneAfter, listPeople, type Person } from './verdicts'

/** Each person's colour as the recipe list gives it, from the list kept on this device, else from the recipe's own verdicts. */
export function useVerdictTones(recipeId: string, listShownIds: () => readonly string[]) {
  const listed = shallowRef<Person[]>([])
  void readKeptRecipeList().then((list) => (listed.value = listPeople(list ?? [])))
  const { summary } = useCookLog(recipeId)
  const people = computed(() => (listed.value.length > 0 ? listed.value : (summary.value?.verdicts ?? []).map((verdict) => ({ id: verdict.eaterId, name: verdict.eaterName }))))
  return (eaterId: string) => chooseToneAfter(people.value, listShownIds(), eaterId)
}
