<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import type { NewPlannedMeal, PlannedMealDetail, WeekPlanDetail } from '@/api'
import CalendarFeedSection from '@/features/calendar/CalendarFeedSection.vue'
import { useOnline } from '@/features/export/useOnline'
import { conflictsLimit } from '@/features/household/foodLimits'
import PlanAddDialog from '@/features/planning/PlanAddDialog.vue'
import PlanLeftoversDialog from '@/features/planning/PlanLeftoversDialog.vue'
import PlannedMealRow from '@/features/planning/PlannedMealRow.vue'
import PlanShoppingButton from '@/features/planning/PlanShoppingButton.vue'
import PlanSuggestButton from '@/features/planning/PlanSuggestButton.vue'
import { loadWeek, needsConnection } from '@/features/planning/planningSource'
import { waitingIn, waitingWords } from '@/features/planning/plannedMeals'
import { usePlanWeek } from '@/features/planning/usePlanWeek'
import { useShoppingList } from '@/features/shopping/useShoppingList'
import { addDays, addedWords, dayInWords, isDate, isMonday, localDate, mondayOf, weekDays, weekInWords } from '@/features/planning/weekDates'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'

const route = useRoute()
const router = useRouter()
const online = useOnline()

const asked = computed(() => {
  const week = route.params.week
  return typeof week === 'string' ? week : undefined
})
const today = ref(localDate())
const monday = computed(() => {
  if (asked.value === undefined || !isDate(asked.value)) return mondayOf(today.value)
  return mondayOf(asked.value)
})
const thisWeek = computed(() => mondayOf(today.value))
const days = computed(() => weekDays(monday.value))

const { week, status, problem, load, refresh, add, edit, place, remove, skip, shop, propose, readWishes, accept } = usePlanWeek(monday)
const shopping = useShoppingList()
const shopOpen = ref(false)
const suggestOpen = ref(false)

const adding = ref<string | null>(null)
const leftovers = ref<{ day?: string; source?: PlannedMealDetail } | null>(null)
const root = ref<HTMLElement | null>(null)

// A week that is not a Monday, or not a date, is the week of that date, or the current one.
watch(
  [asked, monday],
  () => {
    if (asked.value !== undefined && (!isDate(asked.value) || !isMonday(asked.value)))
      void router.replace({ name: 'plan', params: { week: monday.value } })
  },
  { immediate: true },
)

// The week before the current one, read only to count the meals still waiting for an answer there.
const previous = ref<WeekPlanDetail | null>(null)
const previousMonday = computed(() => addDays(thisWeek.value, -7))
const waitingThis = computed(() => (monday.value === thisWeek.value ? waitingIn(week.value, today.value) : 0))
const waitingLast = computed(() => (monday.value === thisWeek.value ? waitingIn(previous.value, today.value) : 0))

async function loadPrevious() {
  previous.value = null
  if (monday.value !== thisWeek.value || !online.value) return
  const asked = monday.value
  try {
    const read = await loadWeek(previousMonday.value)
    if (asked === monday.value) previous.value = read
  } catch {
    // Without it the banner counts this week only and says so.
  }
}

watch(shopOpen, (now) => now && (problem.value = null))
watch(suggestOpen, (now) => now && (problem.value = null))
watch(monday, () => {
  if (!online.value) return
  void load()
  void loadPrevious()
})
watch(online, (now) => {
  if (now && status.value !== 'ready') void load()
  if (now) void loadPrevious()
})
onMounted(() => {
  today.value = localDate()
  if (online.value) {
    void load()
    void loadPrevious()
  }
})

const mealsOf = (day: string) =>
  (week.value?.meals ?? []).filter((meal) => meal.day === day).sort((a, b) => Number(a.position) - Number(b.position))

const go = (target: string) => router.push({ name: 'plan', params: { week: target } })

async function addMeal(meal: NewPlannedMeal) {
  const kept = await add(meal)
  if (kept) await focusAdd(meal.day)
  return kept
}

// The list the page holds for /shopping is older than what the server has now, so it is read again.
async function shopWeek(mealIds: string[]) {
  const answer = await shop(mealIds)
  if (answer && shopping.list.value) void shopping.refresh()
  return answer
}

async function focusAdd(day: string) {
  await nextTick()
  root.value?.querySelector<HTMLElement>(`[data-plan-day][data-date="${day}"] [data-plan-add]`)?.focus()
}

async function afterTaken(day: string, action: () => Promise<boolean>) {
  const kept = await action()
  if (kept) await focusAdd(day)
  return kept
}
</script>

<template>
  <div ref="root" class="p-4 md:p-6" data-plan-page>
    <h1 class="text-2xl font-semibold">Plan</h1>
    <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />

    <div class="mt-4 flex flex-wrap items-center gap-2" data-plan-week :data-week="monday">
      <AppButton variant="secondary" label="Previous week" data-plan-prev @click="go(addDays(monday, -7))" />
      <p class="min-w-0 flex-1 text-center text-lg font-semibold" data-plan-week-title>{{ weekInWords(monday) }}</p>
      <AppButton variant="secondary" label="Next week" data-plan-next @click="go(addDays(monday, 7))" />
      <AppButton
        variant="quiet"
        label="This week"
        :disabled="monday === thisWeek"
        data-plan-this-week
        @click="go(thisWeek)"
      />
    </div>

    <p v-if="!online && status !== 'ready'" class="mt-4 text-ink-muted" data-plan-offline>{{ needsConnection }}</p>

    <template v-else>
      <p v-if="status === 'loading'" class="mt-4 text-ink-muted">Loading the plan…</p>
      <div v-else-if="status === 'failed'" class="mt-4 space-y-3 sm:max-w-xl">
        <AppAlert title="Could not load the plan" data-plan-problem>{{ problem }}</AppAlert>
        <AppButton variant="secondary" label="Try again" @click="load" />
      </div>

      <div v-else-if="week" class="mt-4 space-y-4 sm:max-w-xl">
        <p v-if="!online" class="text-ink-muted" data-plan-offline>Offline: this is the week as last read, and changing it needs a connection.</p>
        <AppAlert v-if="problem && !adding && !leftovers && !shopOpen && !suggestOpen" data-plan-problem>{{ problem }}</AppAlert>
        <p v-if="week.meals.length === 0" class="text-ink-muted" data-plan-empty>Nothing is planned this week.</p>
        <div v-if="waitingThis + waitingLast > 0" class="space-y-1 rounded-lg border border-primary p-3" data-plan-waiting :data-count="waitingThis + waitingLast">
          <p>{{ waitingWords(waitingThis, waitingLast) }}</p>
          <RouterLink
            v-if="waitingLast > 0"
            :to="{ name: 'plan', params: { week: previousMonday } }"
            class="inline-flex min-h-11 items-center underline"
            data-plan-waiting-last-week
            >Go to last week</RouterLink
          >
        </div>
        <div class="flex flex-wrap items-start gap-x-4 gap-y-3">
          <PlanShoppingButton v-model:open="shopOpen" :week="week" :today="today" :online="online" :add="shopWeek" :problem="problem" />
          <PlanSuggestButton
            v-model:open="suggestOpen"
            :week="week"
            :today="today"
            :online="online"
            :propose="(days, without, nights, locked, leftoversNights, preferences, pantryFirst) => propose(days, today, without, nights, locked, leftoversNights, preferences, pantryFirst)"
            :read-wishes="readWishes"
            :accept="accept"
            :problem="problem"
          />
        </div>
        <p v-if="week.addedToShoppingAt" class="text-ink-muted" data-plan-shopped>Added to the shopping list on {{ addedWords(week.addedToShoppingAt) }}.</p>

        <ol class="grid gap-4">
          <li
            v-for="day in days"
            :key="day"
            class="space-y-2 rounded-lg border p-3"
            :class="day === today ? 'border-primary' : 'border-line'"
            data-plan-day
            :data-date="day"
            :data-today="day === today ? 'true' : undefined"
          >
            <h2 class="text-lg font-semibold">
              {{ dayInWords(day) }}
              <span v-if="day === today" class="ml-1 text-sm font-normal text-ink-muted" data-plan-today>Today</span>
            </h2>
            <ul v-if="mealsOf(day).length > 0" class="grid gap-2">
              <PlannedMealRow
                v-for="meal in mealsOf(day)"
                :key="meal.id"
                :meal="meal"
                :week="week"
                :problem="problem"
                :edit="(changes) => edit(meal.id, changes)"
                :place="(target, position) => afterTaken(day, () => place(meal.id, target, position))"
                :remove="() => afterTaken(day, () => remove(meal.id))"
                :skip="(skipped) => skip(meal.id, skipped, today)"
                :today="today"
                @answered="refresh"
                @leftovers="((problem = null), (leftovers = { source: meal }))"
                :online="online"
              />
            </ul>
            <AppButton
              variant="secondary"
              label="Add a meal"
              :aria-label="`Add a meal on ${dayInWords(day)}`"
              :disabled="!online"
              data-plan-add
              @click="((problem = null), (adding = day))"
            />
          </li>
        </ol>
        <p v-if="week.householdAvoidsFoods" class="text-sm text-ink-muted" data-plan-conflicts-limit>{{ conflictsLimit }}</p>
      </div>
    </template>

    <CalendarFeedSection class="mt-8 sm:max-w-xl" />

    <PlanAddDialog
      v-if="adding"
      :open="true"
      :day="adding"
      :meals="week?.meals ?? []"
      :add="addMeal"
      :problem="problem"
      @leftovers="((problem = null), (leftovers = { day: adding! }), (adding = null))"
      @update:open="(now) => !now && (adding = null)"
    />
    <PlanLeftoversDialog
      v-if="leftovers && week"
      :open="true"
      :week="week"
      :source="leftovers.source"
      :day="leftovers.day"
      :add="addMeal"
      :problem="problem"
      @update:open="(now) => !now && (leftovers = null)"
    />
  </div>
</template>
