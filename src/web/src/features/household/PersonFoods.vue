<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, useTemplateRef, watch } from 'vue'
import type { EaterDetail, FoodExclusionKind, FoundFoodDetail } from '@/api'
import { toFailure } from '@/features/recipe/recipeSource'
import AppButton from '@/ui/AppButton.vue'
import AppChip from '@/ui/AppChip.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import { useAppToast } from '@/ui/useAppToast'
import { findFoods } from './eaterFoodsSource'
import { maxFoodsPerEater } from './foodLimits'
import type { KeptFood, PersonChanges } from './usePersonChanges'

const props = defineProps<{ eater: EaterDetail; changes: PersonChanges; blocked: boolean; focusSearch?: boolean }>()

const toast = useAppToast()
const root = useTemplateRef<HTMLElement>('root')
const text = ref('')
const found = ref<FoundFoodDetail[] | null>(null)
const searching = ref(false)
const announcement = ref('')

const lists = computed(() => [
  { title: 'Allergies', hook: { 'data-eater-allergies': '' }, tone: 'bad' as const, foods: props.eater.foods.filter((food) => food.kind === 'Allergy') },
  { title: 'Does not eat', hook: { 'data-eater-avoids': '' }, tone: 'caution' as const, foods: props.eater.foods.filter((food) => food.kind === 'Avoids') },
])
const full = computed(() => props.eater.foods.length >= maxFoodsPerEater)
const findKind = (id: string) => props.eater.foods.find((food) => food.food === id)?.kind

let pending: AbortController | undefined
let timer: ReturnType<typeof setTimeout> | undefined

function stopSearch() {
  clearTimeout(timer)
  pending?.abort()
  searching.value = false
}

watch(text, (value) => {
  stopSearch()
  found.value = null
  if (!value.trim()) return
  searching.value = true
  timer = setTimeout(async () => {
    const mine = (pending = new AbortController())
    try {
      const answer = await findFoods(value.trim(), mine.signal)
      if (!mine.signal.aborted) found.value = answer
    } catch (error) {
      if (!mine.signal.aborted) toast.fail(toFailure(error).message, 'Could not search the foods')
    } finally {
      if (!mine.signal.aborted) searching.value = false
    }
  }, 250)
})

onBeforeUnmount(stopSearch)

const focusSearchField = () => root.value?.querySelector<HTMLInputElement>('input[type="search"]')?.focus()

onMounted(async () => {
  if (!props.focusSearch) return
  await nextTick()
  focusSearchField()
})

const buildFailureTitle = (name: string) => `Could not change the foods ${name} does not eat`

const placeFood = (foods: KeptFood[], food: string, kind: FoodExclusionKind) =>
  foods.some((kept) => kept.food === food) ? foods.map((kept) => (kept.food === food ? { food, kind } : kept)) : [...foods, { food, kind }]

async function add(food: FoundFoodDetail, kind: FoodExclusionKind) {
  const { id, name } = props.eater
  const searched = text.value
  try {
    if (!(await props.changes.changeFoods(id, (foods) => placeFood(foods, food.id, kind)))) return
  } catch (error) {
    toast.fail(toFailure(error).message, buildFailureTitle(name))
    return
  }
  announcement.value = `${food.name} was added for ${name}.`
  if (text.value !== searched) return
  text.value = ''
  await nextTick()
  if (full.value) findRemoveButtons().at(-1)?.focus()
  else focusSearchField()
}

const findRemoveButtons = () => [...(root.value?.querySelectorAll<HTMLButtonElement>('[data-eater-food-remove]') ?? [])]

async function takeOff(food: string, foodName: string, kind: FoodExclusionKind) {
  const { id, name } = props.eater
  const at = lists.value.flatMap((list) => list.foods).findIndex((kept) => kept.food === food)
  let removed = kind
  try {
    const taken = await props.changes.changeFoods(id, (foods) => {
      const kept = foods.find((each) => each.food === food)
      if (!kept) return null
      removed = kept.kind
      return foods.filter((each) => each.food !== food)
    })
    if (!taken) return
  } catch (error) {
    toast.fail(toFailure(error).message, buildFailureTitle(name))
    return
  }
  toast.offerUndo(`Removed ${foodName} for ${name}.`, async () => {
    let listed = false
    try {
      await props.changes.changeFoods(id, (foods) => {
        listed = true
        return foods.some((kept) => kept.food === food && kept.kind === removed) ? null : placeFood(foods, food, removed)
      })
      return listed ? null : `${name} is no longer listed here.`
    } catch (error) {
      return toFailure(error).message
    }
  })
  await nextTick()
  focusAfterTakingOff(at)
}

/** Keeps focus in the panel once the pressed chip is gone. */
function focusAfterTakingOff(at: number) {
  const active = document.activeElement
  if (!root.value || (active && !active.contains(root.value))) return
  const buttons = findRemoveButtons()
  const next = buttons[Math.min(at, buttons.length - 1)]
  if (next) next.focus()
  else focusSearchField()
}
</script>

<template>
  <div ref="root" class="space-y-4">
    <p class="sr-only" role="status" aria-live="polite" data-eater-foods-announcement>{{ announcement }}</p>

    <div v-for="list in lists" :key="list.title" v-bind="list.hook">
      <h3 class="mb-1.5 text-[0.9375rem] font-bold">{{ list.title }}</h3>
      <p v-if="list.foods.length === 0" class="text-ink-muted">None</p>
      <ul v-else class="flex flex-wrap gap-2">
        <li v-for="food in list.foods" :key="food.food" class="max-w-full" data-eater-food :data-food="food.food" :data-kind="food.kind">
          <AppChip
            :label="food.name"
            :tone="list.tone"
            :remove-label="`Remove ${food.name} for ${eater.name}`"
            :remove-disabled="blocked"
            :remove-attrs="{ 'data-eater-food-remove': '' }"
            @remove="takeOff(food.food, food.name, food.kind)"
          />
        </li>
      </ul>
    </div>

    <p v-if="full" class="text-ink-muted [overflow-wrap:anywhere]" data-eater-foods-full>
      {{ eater.name }} has {{ maxFoodsPerEater }} foods, the most allowed. Remove one to add another.
    </p>
    <div v-else-if="!blocked" class="space-y-2">
      <AppSearchField v-model="text" label="Add a food" placeholder="Try walnuts" :maxlength="100" clear-label="Clear the food search" @clear="text = ''" />
      <p v-if="searching" class="text-ink-muted" data-eater-food-searching>Looking for foods…</p>
      <p v-else-if="found && found.length === 0" class="text-ink-muted" data-eater-food-nothing>The catalogue has no food by that name.</p>
      <ul v-if="found?.length" class="divide-y divide-line" data-eater-food-results>
        <li v-for="food in found" :key="food.id" class="flex flex-wrap items-center justify-between gap-2 py-1.5" data-eater-food-result :data-food="food.id">
          <span class="min-w-0 [overflow-wrap:anywhere]">{{ food.name }}</span>
          <span class="ml-auto flex gap-2">
            <AppButton
              variant="secondary"
              small
              label="Allergy"
              :aria-label="`Add ${food.name} for ${eater.name} as an allergy`"
              :disabled="findKind(food.id) === 'Allergy'"
              data-eater-food-add-allergy
              @click="add(food, 'Allergy')"
            />
            <AppButton
              variant="secondary"
              small
              label="Does not eat"
              :aria-label="`Add ${food.name} for ${eater.name} as a food they do not eat`"
              :disabled="findKind(food.id) === 'Avoids'"
              data-eater-food-add-avoids
              @click="add(food, 'Avoids')"
            />
          </span>
        </li>
      </ul>
    </div>

    <p class="text-[0.9375rem] text-ink-muted">Recipes with these foods show a warning.</p>
  </div>
</template>
