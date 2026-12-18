<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import type { NewPlannedMeal, PlannedMealDetail, WeekPlanDetail } from '@/api'
import CalendarFeedDialog from '@/features/calendar/CalendarFeedDialog.vue'
import { useOnline } from '@/features/export/useOnline'
import { conflictsLimit } from '@/features/household/foodLimits'
import PlanAddDialog from '@/features/planning/PlanAddDialog.vue'
import PlanLeftoversDialog from '@/features/planning/PlanLeftoversDialog.vue'
import PlannedMealRow from '@/features/planning/PlannedMealRow.vue'
import PlanShoppingButton from '@/features/planning/PlanShoppingButton.vue'
import PlanSuggestButton from '@/features/planning/PlanSuggestButton.vue'
import { loadWeek, needsConnection } from '@/features/planning/planningSource'
import { offlineNoteId, shopNoteId, shopReason, suggestNoteId, suggestReason, waitingIn, waitingWords } from '@/features/planning/plannedMeals'
import { usePlanWeek } from '@/features/planning/usePlanWeek'
import { useShoppingList } from '@/features/shopping/useShoppingList'
import { addDays, dayInWords, dayShort, isDate, isMonday, localDate, mondayOf, weekDays, weekInWords } from '@/features/planning/weekDates'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu from '@/ui/AppMenu.vue'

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
const feedOpen = ref(false)
const heading = ref<HTMLElement | null>(null)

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

async function goToThisWeek() {
  await go(thisWeek.value)
  await nextTick()
  heading.value?.focus()
}

const suggestWhy = computed(() => (week.value && online.value ? suggestReason(week.value, today.value) : null))
const shopWhy = computed(() => (week.value && online.value ? shopReason(week.value) : null))

async function addMeal(meal: NewPlannedMeal) {
  const kept = await add(meal)
  if (kept) await focusAdd(meal.day)
  return kept
}

// The list the page holds for /shopping is older than what the server has now, so it is read again.
async function shopWeek(mealIds: string[], leaveOutPantry: boolean) {
  const answer = await shop(mealIds, leaveOutPantry)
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
    <div class="flex flex-wrap items-center justify-between gap-x-4 gap-y-2">
      <div class="flex min-w-0 items-center gap-1" data-plan-week :data-week="monday">
        <h1 ref="heading" tabindex="-1" class="mr-1 text-xl font-semibold outline-none" data-plan-week-title>
          <span class="sr-only">Plan, </span>{{ weekInWords(monday) }}
        </h1>
        <AppIconButton icon="lucide:chevron-left" label="Previous week" data-plan-prev @click="go(addDays(monday, -7))" />
        <AppIconButton icon="lucide:chevron-right" label="Next week" data-plan-next @click="go(addDays(monday, 7))" />
        <AppButton v-if="monday !== thisWeek" variant="quiet" label="This week" data-plan-this-week @click="goToThisWeek" />
      </div>
      <div class="flex items-center gap-2" data-plan-actions>
        <template v-if="week && status === 'ready'">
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
          <PlanShoppingButton v-model:open="shopOpen" :week="week" :today="today" :online="online" :add="shopWeek" :problem="problem" />
        </template>
        <AppMenu label="More for the plan" :items="[{ label: 'Calendar feed', icon: 'lucide:calendar-days', data: { 'data-plan-calendar': '' }, onSelect: () => (feedOpen = true) }]" />
      </div>
    </div>

    <p v-if="!online && status !== 'ready'" :id="offlineNoteId" class="mt-3 text-ink-muted" data-plan-offline>{{ needsConnection }}</p>

    <template v-else>
      <p v-if="status === 'loading'" class="mt-3 text-ink-muted">Loading the plan…</p>
      <div v-else-if="status === 'failed'" class="mt-3 max-w-xl space-y-3">
        <AppAlert title="Could not load the plan" data-plan-problem>{{ problem }}</AppAlert>
        <AppButton variant="secondary" label="Try again" @click="load" />
      </div>

      <div v-else-if="week" class="mt-3 space-y-3">
        <p v-if="!online" :id="offlineNoteId" class="text-sm text-ink-muted" data-plan-offline>Offline: this is the week as last read, and changing it needs a connection.</p>
        <div v-if="suggestWhy || shopWhy" class="space-y-0.5 text-sm text-ink-muted">
          <p v-if="suggestWhy" :id="suggestNoteId" data-plan-suggest-reason>{{ suggestWhy }}</p>
          <p v-if="shopWhy" :id="shopNoteId" data-plan-shop-reason>{{ shopWhy }}</p>
        </div>
        <AppAlert v-if="problem && !adding && !leftovers && !shopOpen && !suggestOpen" class="max-w-xl" data-plan-problem>{{ problem }}</AppAlert>
        <p
          v-if="waitingThis + waitingLast > 0"
          class="max-w-2xl rounded-md bg-sunken px-3 py-2 text-sm xl:max-w-none"
          data-plan-waiting
          :data-count="waitingThis + waitingLast"
        >
          {{ waitingWords(waitingThis, waitingLast) }}
          <RouterLink
            v-if="waitingLast > 0"
            :to="{ name: 'plan', params: { week: previousMonday } }"
            class="inline-flex min-h-(--kf-target) items-center underline"
            data-plan-waiting-last-week
            >Go to last week</RouterLink
          >
        </p>

        <ol class="grid max-w-2xl divide-y divide-line xl:max-w-none xl:grid-cols-[repeat(7,minmax(0,1fr))] xl:divide-x xl:divide-y-0 xl:rounded-lg xl:border xl:border-line" data-plan-days>
          <li
            v-for="day in days"
            :key="day"
            class="grid grid-cols-[minmax(0,1fr)_auto] items-center gap-x-2 py-3 max-xl:first:pt-0 xl:flex xl:min-w-0 xl:flex-col xl:items-stretch xl:gap-0 xl:p-2 xl:first:rounded-l-lg xl:last:rounded-r-lg"
            :class="day === today ? 'xl:bg-accent-soft' : ''"
            data-plan-day
            :data-date="day"
            :data-today="day === today ? 'true' : undefined"
          >
            <h2
              class="col-start-1 row-start-1 min-w-0 font-semibold xl:mb-2"
              :class="day === today ? 'text-primary xl:text-accent-soft-ink' : ''"
            >
              <span class="xl:sr-only">{{ dayInWords(day) }}</span>
              <span class="max-xl:hidden" aria-hidden="true">{{ dayShort(day) }}</span>
              <span v-if="day === today" class="ml-1 text-sm font-normal" data-plan-today>Today</span>
            </h2>
            <ul v-if="mealsOf(day).length > 0" class="col-span-2 row-start-2 mt-2 space-y-3 xl:mt-0 xl:flex-1 [&>li+li]:border-t [&>li+li]:border-line [&>li+li]:pt-3">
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
            <div v-else class="xl:flex-1" />
            <AppButton
              class="col-start-2 row-start-1 xl:mt-2 xl:w-full"
              variant="quiet"
              icon="lucide:plus"
              label="Add"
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

    <CalendarFeedDialog v-if="feedOpen" v-model:open="feedOpen" />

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
