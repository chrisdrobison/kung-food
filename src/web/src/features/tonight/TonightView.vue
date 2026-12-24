<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import type { NewPlannedMeal, PantryUseRowDetail, PlannedMealDetail } from '@/api'
import CookLogDialog from '@/features/cookLog/CookLogDialog.vue'
import { formatScaleText } from '@/features/cookLog/cookLog'
import PantryUseButtons from '@/features/pantry/PantryUseButtons.vue'
import PantryUseRows from '@/features/pantry/PantryUseRows.vue'
import { usePantryUse } from '@/features/pantry/usePantryUse'
import PlanAddDialog from '@/features/planning/PlanAddDialog.vue'
import PlanLeftoversDialog from '@/features/planning/PlanLeftoversDialog.vue'
import { compareByPlace, getMealName } from '@/features/planning/plannedMeals'
import { formatDayInWords, getMonday } from '@/features/planning/weekDates'
import { chooseToneAfter } from '@/features/recipe/verdicts'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import LeftoversGoDialog from '@/features/planning/LeftoversGoDialog.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useMediaQuery } from '@/ui/useMediaQuery'
import AccountAvatarLink from './AccountAvatarLink.vue'
import HowWasIt from './HowWasIt.vue'
import MealRow from './MealRow.vue'
import NextDays from './NextDays.vue'
import ToBuyList from './ToBuyList.vue'
import TonightHeader from './TonightHeader.vue'
import UseSoonList from './UseSoonList.vue'
import { countToBuy, listUseSoon } from './tonight'
import { useTonight } from './useTonight'

const tonight = useTonight()
const { today, status, failure, offline, working, weeks, eaters, people, dinner, others, nextDays, mealToAsk, suggested, suggestedRecipe, noRecipes, pantry, shoppingList } = tonight

const roomy = useMediaQuery('(min-width: 40rem)')
const desktop = useMediaQuery('(min-width: 64rem)')
const phone = computed(() => !roomy.value)
const root = ref<HTMLElement | null>(null)

const readTone = (eaterId: string) =>
  chooseToneAfter(
    people.value,
    eaters.value.map((eater) => eater.id),
    eaterId,
  )
const useSoon = computed(() => (!offline.value && pantry.value ? listUseSoon(pantry.value, today.value) : null))
const toBuy = computed(() => (shoppingList.value ? countToBuy(shoppingList.value) : null))
const describeAsked = (meal: PlannedMealDetail) => `${getMealName(meal)}, ${formatDayInWords(meal.day)}`

/** Where a meal is being chosen for, and the meal it replaces. */
interface Choice {
  day: string
  old?: PlannedMealDetail
}
const picking = ref<Choice | null>(null)
const leftovers = ref<Choice | null>(null)
const confirming = ref<PlannedMealDetail | null>(null)

/** The week of a choice, without the meal being replaced and its leftovers. */
function readWeekFor({ day, old }: Choice) {
  const week = weeks.value[getMonday(day)]
  return week && old ? { ...week, meals: week.meals.filter((meal) => meal.id !== old.id && meal.leftoversOf !== old.id) } : week
}

const keep = (choice: Choice, meal: NewPlannedMeal) => (choice.old ? tonight.swap(choice.old, meal) : tonight.add(meal))

const leftoverDays = computed(() =>
  Object.values(weeks.value)
    .flatMap((week) => week.meals)
    .filter((meal) => meal.leftoversOf === confirming.value?.id)
    .sort(compareByPlace)
    .map((meal) => formatDayInWords(meal.day)),
)

/** Opens the choice of another dinner, asking first when the meal has leftovers. */
function startSwap() {
  const meal = dinner.value!
  if ((meal.leftoverIds?.length ?? 0) > 0) confirming.value = meal
  else picking.value = { day: meal.day, old: meal }
}

function confirmSwap() {
  const old = confirming.value!
  confirming.value = null
  picking.value = { day: old.day, old }
}

/** The next question's heading or row, else the page's heading. */
const findNextFocus = () => root.value?.querySelector<HTMLElement>('[data-how-heading], [data-how-row]') ?? root.value?.querySelector<HTMLElement>('h1')

async function focusNext() {
  await nextTick()
  findNextFocus()?.focus()
}

const pantryUse = usePantryUse()
const leftOpen = ref(false)

async function finishAnswer(left: PantryUseRowDetail[]) {
  await tonight.load()
  if (left.length === 0) return focusNext()
  pantryUse.begin(left)
  leftOpen.value = true
}

async function skipInline(meal: PlannedMealDetail) {
  if (await tonight.skip(meal)) await focusNext()
}

// The phone's sheet holds on to its meal, which is answered before the sheet is closed.
const asked = ref<PlannedMealDetail | null>(null)
const sheetOpen = ref(false)

function openSheet() {
  asked.value = mealToAsk.value!
  sheetOpen.value = true
}

async function reloadAfterSheet() {
  await tonight.load()
  if (!sheetOpen.value) await focusNext()
}
</script>

<template>
  <div ref="root" class="relative" data-tonight>
    <AccountAvatarLink v-if="!desktop" class="absolute top-4 right-4 z-10" />

    <div v-if="status !== 'ready'" class="max-w-xl space-y-3 px-5 pt-20 pb-6 lg:px-10 lg:pt-10">
      <h1 tabindex="-1" class="text-title font-semibold outline-none">Tonight</h1>
      <p v-if="status === 'loading'" class="text-ink-muted">Loading the plan…</p>
      <template v-else>
        <AppAlert>{{ failure }}</AppAlert>
        <AppButton variant="secondary" label="Try again" @click="tonight.load" />
      </template>
    </div>

    <template v-else>
      <TonightHeader
        :today="today"
        :meal="dinner"
        :week="getMonday(today)"
        :eaters="eaters"
        :fit="tonight.dinnerFit.value"
        :may-have-steps="tonight.mayHaveSteps.value"
        :suggested="suggested"
        :suggested-recipe="suggestedRecipe"
        :no-recipes="noRecipes"
        :offline="offline"
        :working="working"
        :phone="phone"
        :read-tone="readTone"
        @swap="startSwap"
        @plan="tonight.planSuggested"
        @another="tonight.suggestAnother"
        @choose="picking = { day: today }"
      />

      <div class="flex flex-col px-5 pb-6 sm:gap-8.5 sm:px-6 sm:pt-7.5 sm:pb-10 lg:px-10">
        <div v-if="others.length > 0" data-tonight-also>
          <div v-for="meal in others" :key="meal.id" class="flex border-t border-line py-3">
            <MealRow :meal="meal" label="Also today" />
          </div>
        </div>

        <NextDays :days="nextDays" :phone="phone" :offline="offline || working" @add="(day) => (picking = { day })" />

        <div :class="phone ? 'flex flex-col' : 'grid grid-cols-[repeat(auto-fit,minmax(16.25rem,1fr))] gap-10'">
          <UseSoonList v-if="useSoon" :foods="useSoon.foods" :more="useSoon.more" :phone="phone" />
          <ToBuyList v-if="toBuy && !phone" :total="toBuy.total" :types="toBuy.types" :phone="false" />
          <template v-if="mealToAsk">
            <button
              v-if="phone"
              type="button"
              class="flex min-h-13 cursor-pointer items-center justify-between gap-3 border-t border-line py-2 text-left disabled:cursor-default disabled:opacity-60"
              :disabled="offline || working"
              data-how-row
              @click="openSheet"
            >
              <span class="min-w-0"><span class="block font-semibold">How was it?</span><span class="block text-sm break-words text-ink-muted">{{ describeAsked(mealToAsk) }}</span></span>
              <AppIcon name="lucide:chevron-right" class="size-5 shrink-0 text-ink-muted" aria-hidden="true" />
            </button>
            <HowWasIt
              v-else
              :key="mealToAsk.id"
              :meal="mealToAsk"
              :week="getMonday(mealToAsk.day)"
              :subtitle="describeAsked(mealToAsk)"
              :offline="offline"
              :working="working"
              :read-tone="readTone"
              @answered="finishAnswer"
              @skip="skipInline(mealToAsk)"
            />
          </template>
          <ToBuyList v-if="toBuy && phone" :total="toBuy.total" :types="toBuy.types" phone />
        </div>
      </div>
    </template>

    <LeftoversGoDialog
      v-if="confirming"
      :title="`Swap ${getMealName(confirming)}?`"
      :days="leftoverDays"
      confirm-label="Swap"
      confirm-hook="data-swap-confirm-yes"
      @keep="confirming = null"
      @confirm="confirmSwap"
    />
    <PlanAddDialog
      v-if="picking"
      :open="true"
      :day="picking.day"
      :title="picking.old ? `Swap ${getMealName(picking.old)}` : undefined"
      :meals="readWeekFor(picking)?.meals ?? []"
      :add="(meal) => keep(picking!, meal)"
      @leftovers="((leftovers = picking), (picking = null))"
      @update:open="(now) => !now && (picking = null)"
    />
    <PlanLeftoversDialog
      v-if="leftovers && readWeekFor(leftovers)"
      :open="true"
      :week="readWeekFor(leftovers)!"
      :day="leftovers.day"
      :add="(meal) => keep(leftovers!, meal)"
      @update:open="(now) => !now && (leftovers = null)"
    />
    <CookLogDialog
      v-if="asked"
      :key="asked.id"
      v-model:open="sheetOpen"
      :recipe-id="asked.recipeId!"
      :recipe-title="describeAsked(asked)"
      :scale="formatScaleText(asked.scale)"
      :cooked-on="asked.day"
      :eater-ids="asked.eaterIds"
      :planned-meal="{ week: getMonday(asked.day), mealId: asked.id }"
      :skip="() => tonight.skip(asked!)"
      :focus-after-close="findNextFocus"
      @saved="reloadAfterSheet"
    />
    <AppSidePanel v-model:open="leftOpen" title="What is left?" description="Changes your pantry." :focus-after-close="findNextFocus">
      <PantryUseRows :form="pantryUse" />
      <template #foot>
        <PantryUseButtons :form="pantryUse" @close="leftOpen = false" />
      </template>
    </AppSidePanel>
  </div>
</template>
