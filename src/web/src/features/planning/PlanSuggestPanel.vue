<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, shallowRef, toRaw, watch } from 'vue'
import type { ProposalNightRequest, ProposalPantryFirst, ProposalPickRequest, ProposalPreferenceDetail, ProposalPreferenceRequest, ProposedDayDetail, ProposedRecipeDetail, RecipeListItem, WeekPlanDetail, WeekProposalDetail, WeekWishesDetail, WishConflictKind } from '@/api'
import { checkModelAvailable } from '@/features/models/modelUsageSource'
import type { FitFacts } from '@/features/pantry/pantryFit'
import { usePantry } from '@/features/pantry/usePantry'
import { formatMinutes } from '@/features/recipe/servings'
import AppAvatar from '@/ui/AppAvatar.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppSelect from '@/ui/AppSelect.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import AppToggleChip from '@/ui/AppToggleChip.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import MealPicture from './MealPicture.vue'
import PlanShoppingStrip from './PlanShoppingStrip.vue'
import { describeShelfFit } from './planShelf'
import { formatConflict, buildPreferencesToSend, formatPreference } from './preferenceText'
import { getFailureMessage } from './planningSource'
import { formatDayInWords, formatShortDay, formatWeekdayNumber, listWeekDays } from './weekDates'

const props = defineProps<{
  week: WeekPlanDetail
  today: string
  online: boolean
  recipes: readonly RecipeListItem[]
  fits: ReadonlyMap<string, FitFacts> | null
  propose: (days: string[], without: string[], nights: ProposalNightRequest[], leftoversNights: number, preferences: ProposalPreferenceRequest[], pantryFirst: ProposalPantryFirst) => Promise<WeekProposalDetail>
  readWishes: (days: string[], text: string) => Promise<WeekWishesDetail>
  /** Plans the picks, with an Undo; says whether they were added. */
  add: (picks: ProposalPickRequest[], words: string) => Promise<boolean>
  focusAfterClose: () => HTMLElement | null | undefined
  chooseTone: (eaterId: string) => number
  /** The shopping list in one line at the foot; null when there is no list to show. */
  shopping: { line: string | null; count: number } | null
}>()
const open = defineModel<boolean>('open', { default: false })

const debounce = 400
const withoutLimit = 100
const wishLimit = 500

const days = computed(() => listWeekDays(props.week.week).filter((day) => day >= props.today))
const emptyDays = computed(() => days.value.filter((day) => !props.week.meals.some((meal) => meal.day === day)))
const chosen = ref<string[]>(emptyDays.value.slice(0, 1))
const listEveryoneIds = () => props.week.eaters.map((eater) => eater.id)
const eating = ref<string[]>(listEveryoneIds())
const time = ref('')
const times = [
  { label: 'Any time', value: '' },
  { label: '1 hr', value: '60' },
  { label: '45 min', value: '45' },
  { label: '30 min', value: '30' },
]

const leftoversAsked = ref('0')
const leftoversMax = computed(() => Math.max(Math.min(chosen.value.length - 1, 3), 0))
const leftoversOptions = computed(() => Array.from({ length: leftoversMax.value + 1 }, (_, count) => ({ label: count === 0 ? 'None' : String(count), value: String(count) })))
const leftoversCount = computed(() => Math.min(Number(leftoversAsked.value) || 0, leftoversMax.value))

const pantryChoices = [
  { label: 'Shop freely', value: 'off' },
  { label: 'Use the pantry', value: 'some' },
  { label: 'Avoid the store', value: 'most' },
]
const pantryFirst = ref<ProposalPantryFirst>('some')
const { pantry, load: loadPantry } = usePantry()
const pantryOffered = computed(() => (pantry.value?.locations ?? []).some((place) => place.stock.some((held) => held.state !== 'Out')))

const wishes = ref<ProposalPreferenceDetail[]>([])
/** The wishes as the last answer gave them back, which says which were met. */
const answered = shallowRef<ProposalPreferenceDetail[]>([])
const wishesOffered = ref(false)
const wishText = ref('')
const reading = ref(false)
const wishError = ref<string | null>(null)
useErrorToast(wishError, 'Could not read the wishes')
const wishesRead = ref(false)
const notUnderstood = ref<string[]>([])
const wishConflicts = ref<{ kind: WishConflictKind; members: ProposalPreferenceDetail[] }[]>([])
const wishedMinutes = ref<Record<string, number>>({})
const limitLines = computed(() => Object.entries(wishedMinutes.value))
const canRead = computed(() => wishText.value.trim().length > 0 && wishText.value.length <= wishLimit && chosen.value.length > 0 && !reading.value)
const standing = computed(() => wishConflicts.value.filter((conflict) => conflict.members.every((member) => wishes.value.some((wish) => toRaw(wish) === toRaw(member)))))
const nothingRead = computed(() => wishesRead.value && wishes.value.length === 0 && limitLines.value.length === 0 && notUnderstood.value.length === 0)
const findMet = (wish: ProposalPreferenceDetail) => answered.value.find((each) => formatPreference(each) === formatPreference(wish))?.met

const proposed = shallowRef<ProposedDayDetail[]>([])
/** Dishes shown since the options last changed, which Show others leaves out. */
const seen = ref<string[]>([])
const looking = ref(false)
const wishAdded = ref(false)
const error = ref<string | null>(null)
useErrorToast(error, 'Could not find meals')
const nothing = ref(false)
const noMore = ref(false)
const announcement = ref('')
const leftOut = ref(0)
const leftOutWords = computed(() =>
  leftOut.value === 1 ? '1 recipe was left out for a food someone does not eat.' : `${leftOut.value} recipes were left out for foods someone does not eat.`,
)
const adding = ref(false)

const listDishes = (entry: ProposedDayDetail): ProposedRecipeDetail[] => (entry.pick ? [entry.pick, ...entry.alternates] : [])
const shownDays = computed(() => (nothing.value ? [] : proposed.value.filter((entry) => !entry.leftovers)))
const fullDays = computed(() => shownDays.value.filter((entry) => entry.pick))
const listLeftoversOf = (day: string) => proposed.value.filter((entry) => entry.leftovers?.sourceDay === day)
const findListed = (recipeId: string) => props.recipes.find((recipe) => recipe.id === recipeId)
function describeDish(recipeId: string) {
  const minutes = findListed(recipeId)?.totalMinutes
  const fit = describeShelfFit(props.fits?.get(recipeId))
  return [...(minutes == null ? [] : [formatMinutes(Number(minutes))]), ...(fit ? [fit.words] : [])].join(' · ')
}

function buildNights(forDays: string[]): ProposalNightRequest[] {
  const all = eating.value.length === props.week.eaters.length
  return forDays.flatMap((day) => {
    const minutes = wishedMinutes.value[day] ?? (Number(time.value) || null)
    if (all && minutes === null) return []
    return [{ day, ...(all ? {} : { eaterIds: eating.value }), ...(minutes === null ? {} : { budgetMinutes: minutes }) }]
  })
}

let latest = 0
let timer: ReturnType<typeof setTimeout> | undefined

function request(forDays: string[], without: string[], leftoversNights: number) {
  return props.propose(
    forDays,
    without.slice(-withoutLimit),
    buildNights(forDays),
    leftoversNights,
    buildPreferencesToSend(wishes.value, forDays),
    pantryOffered.value ? pantryFirst.value : 'off',
  )
}

/** Asks for dishes for the chosen days; only the newest ask's answer is shown. */
async function ask(others: boolean) {
  clearTimeout(timer)
  const mine = ++latest
  const forDays = [...chosen.value]
  if (forDays.length === 0) return
  looking.value = true
  error.value = null
  announcement.value = 'Looking for dinners…'
  try {
    const leftovers = others ? proposed.value.filter((entry) => entry.leftovers).length : leftoversCount.value
    const answer = await request(forDays, others ? seen.value : [], leftovers)
    if (mine !== latest) return
    leftOut.value = Number(answer.leftOut) || 0
    const found = answer.days.some((entry) => entry.pick)
    noMore.value = others && !found
    nothing.value = !others && !found
    if (noMore.value) announcement.value = 'There are no other recipes to suggest.'
    else {
      proposed.value = answer.days
      answered.value = answer.preferences ?? []
      seen.value = [...new Set([...seen.value, ...answer.days.flatMap((entry) => listDishes(entry).map((dish) => dish.recipeId))])]
      announcement.value = found ? 'Showing suggested meals.' : 'There is no recipe to suggest.'
    }
  } catch (failure) {
    if (mine !== latest) return
    error.value = getFailureMessage(failure)
    announcement.value = ''
  } finally {
    if (mine === latest) looking.value = false
  }
}

/** Drops what is on its way and asks again shortly after an option changed. */
function scheduleAsk() {
  clearTimeout(timer)
  latest += 1
  seen.value = []
  noMore.value = false
  if (chosen.value.length === 0) {
    proposed.value = []
    nothing.value = false
    looking.value = false
    announcement.value = 'Choose a day.'
    return
  }
  looking.value = true
  announcement.value = 'Looking for dinners…'
  timer = setTimeout(() => void ask(false), debounce)
}

const sortDays = (list: string[]) => days.value.filter((day) => list.includes(day))

function toggleDay(day: string) {
  chosen.value = chosen.value.includes(day) ? chosen.value.filter((other) => other !== day) : sortDays([...chosen.value, day])
  scheduleAsk()
}

function chooseEveryEmptyDay() {
  chosen.value = [...emptyDays.value]
  scheduleAsk()
}

function toggleEater(id: string) {
  if (eating.value.includes(id) && eating.value.length === 1) return
  const next = eating.value.includes(id) ? eating.value.filter((other) => other !== id) : [...eating.value, id]
  eating.value = listEveryoneIds().filter((each) => next.includes(each))
  scheduleAsk()
}

function chooseTime(value: string) {
  if (time.value === value) return
  time.value = value
  scheduleAsk()
}

watch([leftoversAsked, pantryFirst], () => scheduleAsk())

async function readOutWishes() {
  if (!canRead.value) return
  reading.value = true
  wishError.value = null
  try {
    const answer = await props.readWishes(chosen.value, wishText.value.trim())
    wishes.value = answer.preferences
    notUnderstood.value = answer.notUnderstood
    wishConflicts.value = answer.conflicts.map((conflict) => ({ kind: conflict.kind, members: conflict.preferences.flatMap((at) => answer.preferences.slice(Number(at), Number(at) + 1)) }))
    wishedMinutes.value = Object.fromEntries(answer.nightLimits.filter((night) => days.value.includes(night.day)).map((night) => [night.day, Number(night.minutes)]))
    wishesRead.value = true
    scheduleAsk()
  } catch (failure) {
    wishError.value = getFailureMessage(failure)
  } finally {
    reading.value = false
  }
}

function dropWish(at: number) {
  wishes.value = wishes.value.filter((_, index) => index !== at)
  scheduleAsk()
}

function dropLimit(day: string) {
  wishedMinutes.value = Object.fromEntries(Object.entries(wishedMinutes.value).filter(([other]) => other !== day))
  scheduleAsk()
}

/** The dish on its day, and the leftovers nights it is cooked double for. */
function buildPicks(entry: ProposedDayDetail, dish: ProposedRecipeDetail): ProposalPickRequest[] {
  const eaterIds = entry.eaters.map((eater) => eater.id)
  return [
    { day: entry.day, recipeId: dish.recipeId, eaterIds, ...(Number(entry.scale) > 1 ? { scale: Number(entry.scale) } : {}) },
    ...listLeftoversOf(entry.day).map((other) => ({ day: other.day, recipeId: dish.recipeId, eaterIds: other.eaters.map((eater) => eater.id), leftovers: true })),
  ]
}

/** Takes the planned days and dishes out of what is shown, and asks again for a day with no dish left. */
async function dropPlanned(picks: ProposalPickRequest[]) {
  const planned = new Set(picks.map((pick) => pick.day))
  const used = new Set(picks.map((pick) => pick.recipeId))
  chosen.value = chosen.value.filter((day) => !planned.has(day))
  const emptied: string[] = []
  proposed.value = proposed.value
    .filter((entry) => !planned.has(entry.day))
    .map((entry) => {
      if (!entry.pick) return entry
      const [pick, ...alternates] = listDishes(entry).filter((dish) => !used.has(dish.recipeId))
      if (!pick) emptied.push(entry.day)
      return { ...entry, pick: pick ?? null, alternates }
    })
  if (emptied.length === 0) return
  const mine = latest
  try {
    const answer = await request(emptied, [...used], 0)
    if (mine !== latest) return
    proposed.value = proposed.value.map((entry) => answer.days.find((other) => other.day === entry.day) ?? entry)
  } catch (failure) {
    error.value = getFailureMessage(failure)
  }
}

async function plan(picks: ProposalPickRequest[], words: string) {
  if (adding.value || picks.length === 0) return
  adding.value = true
  try {
    if (await props.add(picks, words)) await dropPlanned(picks)
  } finally {
    adding.value = false
  }
}

const planDish = (entry: ProposedDayDetail, dish: ProposedRecipeDetail) => plan(buildPicks(entry, dish), `${dish.title} is planned for ${formatWeekdayNumber(entry.day)}.`)
const planAll = () =>
  plan(
    fullDays.value.flatMap((entry) => buildPicks(entry, entry.pick!)),
    `${fullDays.value.length} dinners are planned.`,
  )

const formatDouble = (day: string) => `Cook double: leftovers on ${listLeftoversOf(day).map((entry) => formatWeekdayNumber(entry.day)).join(', ')}.`

onMounted(async () => {
  void checkModelAvailable().then((available) => (wishesOffered.value = available))
  looking.value = chosen.value.length > 0
  await loadPantry()
  if (latest === 0) void ask(false)
})
onBeforeUnmount(() => {
  clearTimeout(timer)
  latest += 1
})
const wishBoxShown = computed(() => wishAdded.value || wishText.value !== '' || wishesRead.value)
</script>

<template>
  <AppSidePanel v-model:open="open" title="Suggest a dinner" beside :focus-after-close="focusAfterClose">
    <div class="space-y-4" data-suggest-panel>
      <p class="sr-only" role="status" aria-live="polite" data-suggest-announcement>{{ announcement }}</p>

      <section class="space-y-2">
        <h3 class="text-sm font-semibold text-ink-muted">Days</h3>
        <div role="group" aria-label="Days" class="flex flex-wrap gap-2">
          <AppToggleChip
            v-for="day in days"
            :key="day"
            :label="formatShortDay(day)"
            :pressed="chosen.includes(day)"
            :aria-label="formatDayInWords(day)"
            data-suggest-day-chip
            :data-day="day"
            @toggle="toggleDay(day)"
          />
          <AppButton v-if="emptyDays.length > 1" small variant="quiet" label="Every empty day" data-suggest-every @click="chooseEveryEmptyDay" />
        </div>
      </section>

      <section v-if="week.eaters.length > 1" class="space-y-2">
        <h3 class="text-sm font-semibold text-ink-muted">Who is eating</h3>
        <div role="group" aria-label="Who is eating" class="flex flex-wrap gap-2">
          <AppToggleChip
            v-for="eater in week.eaters"
            :key="eater.id"
            :label="eater.name"
            :pressed="eating.includes(eater.id)"
            data-suggest-eater
            :data-eater-id="eater.id"
            @toggle="toggleEater(eater.id)"
          >
            <template #leading><AppAvatar small :name="eater.name" :tone="chooseTone(eater.id)" /></template>
          </AppToggleChip>
        </div>
      </section>

      <section class="space-y-2">
        <h3 class="text-sm font-semibold text-ink-muted">Time to cook</h3>
        <div role="group" aria-label="Time to cook" class="flex flex-wrap gap-2">
          <AppToggleChip
            v-for="each in times"
            :key="each.value"
            :label="each.label"
            :pressed="time === each.value"
            data-suggest-time
            :data-minutes="each.value"
            @toggle="chooseTime(each.value)"
          />
        </div>
      </section>

      <div v-if="pantryOffered || chosen.length > 1" class="flex flex-wrap gap-3">
        <AppSelect v-if="pantryOffered" v-model="pantryFirst" label="Pantry" :options="pantryChoices" name="pantry-first" class="w-44" data-plan-suggest-pantry />
        <div v-if="chosen.length > 1" data-plan-suggest-leftovers>
          <AppSelect v-model="leftoversAsked" label="Leftovers nights" :options="leftoversOptions" name="leftovers-nights" class="w-36" />
        </div>
      </div>

      <AppButton v-if="wishesOffered && !wishBoxShown" small variant="quiet" icon="lucide:plus" label="Add a wish" data-plan-wish-add @click="wishAdded = true" />
      <div v-if="wishesOffered && wishBoxShown" class="space-y-2" data-plan-wishes>
        <AppTextarea v-model="wishText" label="Anything for this week?" :hint="`${wishText.length}/${wishLimit}`" :rows="2" name="wishes" data-plan-wishes-text />
        <AppButton small variant="secondary" label="Read" :loading="reading" :disabled="!canRead" data-plan-wishes-read @click="readOutWishes" />
        <template v-if="wishesRead">
          <p v-if="nothingRead" class="text-ink-muted" data-plan-wishes-nothing>Nothing was understood.</p>
          <ul v-if="wishes.length > 0 || limitLines.length > 0" class="space-y-1" aria-label="Understood" data-plan-wish-lines>
            <li v-for="(wish, at) in wishes" :key="`wish-${at}-${formatPreference(wish)}`" class="flex items-center gap-2" data-plan-wish :data-met="findMet(wish)">
              <AppIcon v-if="findMet(wish) !== undefined" :name="findMet(wish) ? 'lucide:check' : 'lucide:x'" class="size-4 shrink-0" aria-hidden="true" />
              <span class="min-w-0 flex-1 break-words"
                >{{ formatPreference(wish) }}<span v-if="findMet(wish) !== undefined" class="sr-only">{{ findMet(wish) ? ', met' : ', not met' }}</span></span
              >
              <AppButton small variant="quiet" label="Remove" class="shrink-0" :aria-label="`Remove ${formatPreference(wish)}`" data-plan-wish-drop @click="dropWish(at)" />
            </li>
            <li v-for="[day, minutes] in limitLines" :key="`limit-${day}`" class="flex items-center gap-2" data-plan-wish-limit :data-day="day">
              <span class="min-w-0 flex-1 break-words">{{ formatDayInWords(day) }}: {{ minutes }} minutes or less</span>
              <AppButton small variant="quiet" label="Remove" class="shrink-0" :aria-label="`Remove ${formatDayInWords(day)}: ${minutes} minutes or less`" data-plan-wish-limit-drop @click="dropLimit(day)" />
            </li>
          </ul>
          <p v-for="(conflict, at) in standing" :key="`conflict-${at}`" class="break-words" data-plan-wish-conflict>{{ formatConflict(conflict.kind, conflict.members) }}</p>
          <div v-if="notUnderstood.length > 0" class="space-y-1" data-plan-wish-unread>
            <p class="font-medium">Not understood</p>
            <ul class="space-y-0.5 text-ink-muted">
              <li v-for="part in notUnderstood" :key="part" class="break-words" data-plan-wish-part>“{{ part }}”</li>
            </ul>
          </div>
        </template>
      </div>

      <div class="space-y-4 border-t border-line pt-3" :class="looking ? 'opacity-60' : ''" :aria-busy="looking" data-suggest-results>
        <p v-if="chosen.length === 0" class="text-ink-muted">Choose a day.</p>
        <p v-if="nothing" data-suggest-empty>There is no recipe to suggest.</p>
        <p v-if="noMore" data-suggest-nomore>There are no other recipes to suggest.</p>
        <section v-for="entry in shownDays" :key="entry.day" class="space-y-2" data-suggest-day :data-day="entry.day">
          <h3 class="font-heading text-lg font-bold">{{ formatWeekdayNumber(entry.day) }}</h3>
          <p v-if="!entry.pick" class="text-sm text-ink-muted">No recipe is left for this day.</p>
          <ul v-else class="space-y-3">
            <li v-for="dish in listDishes(entry)" :key="dish.recipeId" class="flex items-start gap-3" data-suggest-dish :data-recipe-id="dish.recipeId">
              <span class="block h-14 w-18 shrink-0 overflow-hidden rounded-lg">
                <MealPicture :recipe-id="dish.recipeId" :title="dish.title" :photo="findListed(dish.recipeId)?.photo" />
              </span>
              <div class="min-w-0 flex-1">
                <p class="leading-snug font-semibold break-words" data-suggest-title>{{ dish.title }}</p>
                <p v-for="reason in dish.reasons" :key="reason" class="text-sm break-words text-ink-muted" data-suggest-reason>{{ reason }}</p>
                <p v-if="describeDish(dish.recipeId)" class="text-sm text-ink-muted">{{ describeDish(dish.recipeId) }}</p>
                <p v-if="listLeftoversOf(entry.day).length > 0" class="text-sm font-medium" data-suggest-double>{{ formatDouble(entry.day) }}</p>
              </div>
              <AppButton
                small
                variant="secondary"
                label="Add"
                class="shrink-0"
                :aria-label="`Add ${dish.title} on ${formatDayInWords(entry.day)}`"
                :disabled="!online || looking || adding"
                data-suggest-add
                @click="planDish(entry, dish)"
              />
            </li>
          </ul>
        </section>
        <p v-if="leftOut > 0 && chosen.length > 0" class="text-sm break-words text-ink-muted" data-plan-suggest-left-out :data-count="leftOut">{{ leftOutWords }}</p>
      </div>
    </div>
    <template #foot>
      <AppButton variant="secondary" label="Show others" :disabled="!online || looking || fullDays.length === 0" data-suggest-others @click="ask(true)" />
      <AppButton v-if="fullDays.length > 1" :label="`Add all ${fullDays.length}`" :disabled="!online || looking || adding" data-suggest-add-all @click="planAll" />
    </template>
    <template v-if="shopping" #strip>
      <PlanShoppingStrip :line="shopping.line" :count="shopping.count" />
    </template>
  </AppSidePanel>
</template>
