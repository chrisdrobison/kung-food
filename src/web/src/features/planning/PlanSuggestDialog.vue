<script setup lang="ts">
import { computed, onMounted, ref, toRaw } from 'vue'
import { RouterLink } from 'vue-router'
import type { ProposalLockRequest, ProposalNightRequest, ProposalPantryFirst, ProposalPickRequest, ProposalPreferenceDetail, ProposalPreferenceRequest, ProposedDayDetail, WeekPlanDetail, WeekProposalDetail, WeekWishesDetail, WishConflictKind } from '@/api'
import { modelIsAvailable } from '@/features/models/modelUsageSource'
import { usePantry } from '@/features/pantry/usePantry'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppSelect from '@/ui/AppSelect.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import AppToggleChip from '@/ui/AppToggleChip.vue'
import { conflictWords, preferencesToSend, preferenceWords } from './preferenceWords'
import { failureMessage } from './planningSource'
import { dayInWords, weekDays } from './weekDates'

const props = defineProps<{
  week: WeekPlanDetail
  today: string
  propose: (days: string[], without: string[], nights: ProposalNightRequest[], locked: ProposalLockRequest[], leftoversNights: number, preferences: ProposalPreferenceRequest[], pantryFirst: ProposalPantryFirst) => Promise<WeekProposalDetail>
  /** Reads the member's own words into preferences; when left out, the wish box is not offered. */
  readWishes?: (days: string[], text: string) => Promise<WeekWishesDetail>
  /** Whether the meals were added. */
  accept: (picks: ProposalPickRequest[]) => Promise<boolean>
  problem?: string | null
}>()
const open = defineModel<boolean>('open', { default: false })

const withoutLimit = 100
const days = computed(() => weekDays(props.week.week).filter((day) => day >= props.today))
const mealsOn = (day: string) => props.week.meals.filter((meal) => meal.day === day).length
const mealsWords = (day: string) => {
  const count = mealsOn(day)
  return count === 1 ? '1 meal planned' : `${count} meals planned`
}

const ticked = ref<Record<string, boolean>>(Object.fromEntries(days.value.map((day) => [day, mealsOn(day) === 0])))
const chosen = computed(() => days.value.filter((day) => ticked.value[day]))

const limits = [
  { label: 'Any', value: '' },
  { label: '30 minutes', value: '30' },
  { label: '45 minutes', value: '45' },
  { label: '60 minutes', value: '60' },
]
const everyone = () => props.week.eaters.map((eater) => eater.id)
const eating = ref<Record<string, string[]>>(Object.fromEntries(days.value.map((day) => [day, everyone()])))
const limit = ref<Record<string, string>>(Object.fromEntries(days.value.map((day) => [day, ''])))

const limitOptions = (day: string) => {
  const given = limit.value[day]
  return given && !limits.some((option) => option.value === given) ? [...limits, { label: `${given} minutes`, value: given }] : limits
}

function toggleEater(day: string, id: string) {
  const now = eating.value[day] ?? []
  if (now.includes(id) && now.length === 1) return
  const next = now.includes(id) ? now.filter((other) => other !== id) : [...now, id]
  eating.value[day] = props.week.eaters.map((eater) => eater.id).filter((each) => next.includes(each))
}

const leftoversAsked = ref('0')
const leftoversMax = computed(() => Math.min(chosen.value.length - 1, 3))
const leftoversOptions = computed(() => Array.from({ length: Math.max(leftoversMax.value, 0) + 1 }, (_, count) => ({ label: count === 0 ? 'None' : String(count), value: String(count) })))
const leftoversCount = computed(() => Math.min(Number(leftoversAsked.value) || 0, Math.max(leftoversMax.value, 0)))

const pantryChoices = [
  { label: 'Shop freely', value: 'off' },
  { label: 'Use the pantry', value: 'some' },
  { label: 'Avoid the store', value: 'most' },
]
const pantryFirst = ref<ProposalPantryFirst>('off')
const { pantry, load: loadPantry } = usePantry()
const pantryOffered = computed(() => (pantry.value?.locations ?? []).some((place) => place.stock.some((held) => held.state !== 'Out')))

function nightsFor(forDays: string[]): ProposalNightRequest[] {
  return forDays.flatMap((day) => {
    const ids = eating.value[day] ?? everyone()
    const minutes = Number(limit.value[day]) || null
    const all = ids.length === props.week.eaters.length
    if (all && minutes === null) return []
    return [{ day, ...(all ? {} : { eaterIds: ids }), ...(minutes === null ? {} : { budgetMinutes: minutes }) }]
  })
}

function nightWords(entry: ProposedDayDetail) {
  const parts = []
  if (entry.eaters.length < props.week.eaters.length) parts.push(entry.eaters.map((eater) => eater.name).join(', '))
  if (entry.budgetMinutes != null) parts.push(`${entry.budgetMinutes} minutes or less`)
  return parts.join(' · ')
}

const proposed = ref<ProposedDayDetail[] | null>(null)
const seen = ref<string[]>([])
const working = ref(false)
const error = ref<string | null>(null)
const nothing = ref(false)
const noMore = ref(false)
const announcement = ref('')
const leftOut = ref(0)
const leftOutLimit = 'only recognised ingredient lines are checked.'
const leftOutWords = computed(() =>
  leftOut.value === 1
    ? `1 recipe was left out for a food someone does not eat; ${leftOutLimit}`
    : `${leftOut.value} recipes were left out for foods someone does not eat; ${leftOutLimit}`,
)

const kept = ref<Record<string, boolean>>({})
const wishes = ref<ProposalPreferenceDetail[]>([])

const wishLimit = 500
const wishesOffered = ref(false)
const wishText = ref('')
const reading = ref(false)
const wishError = ref<string | null>(null)
const wishesRead = ref(false)
const notUnderstood = ref<string[]>([])
const wishConflicts = ref<{ kind: WishConflictKind; members: ProposalPreferenceDetail[] }[]>([])
const wishedMinutes = ref<Record<string, number>>({})
const canRead = computed(() => wishText.value.trim().length > 0 && wishText.value.length <= wishLimit && chosen.value.length > 0 && !reading.value)
const standing = computed(() => wishConflicts.value.filter((conflict) => conflict.members.every((member) => wishes.value.some((wish) => toRaw(wish) === toRaw(member)))))
const limitLines = computed(() => Object.entries(wishedMinutes.value).filter(([day, minutes]) => limit.value[day] === String(minutes)))
const nothingRead = computed(() => wishesRead.value && wishes.value.length === 0 && limitLines.value.length === 0 && notUnderstood.value.length === 0)

onMounted(async () => {
  void loadPantry()
  if (props.readWishes) wishesOffered.value = await modelIsAvailable()
})

async function readOutWishes() {
  if (!props.readWishes || !canRead.value) return
  reading.value = true
  wishError.value = null
  try {
    const answer = await props.readWishes(chosen.value, wishText.value.trim())
    for (const day of Object.keys(wishedMinutes.value)) if (limit.value[day] === String(wishedMinutes.value[day])) limit.value[day] = ''
    wishes.value = answer.preferences
    notUnderstood.value = answer.notUnderstood
    wishConflicts.value = answer.conflicts.map((conflict) => ({ kind: conflict.kind, members: conflict.preferences.flatMap((at) => answer.preferences.slice(Number(at), Number(at) + 1)) }))
    wishedMinutes.value = {}
    for (const night of answer.nightLimits) {
      if (!days.value.includes(night.day)) continue
      limit.value[night.day] = String(night.minutes)
      wishedMinutes.value[night.day] = Number(night.minutes)
    }
    wishesRead.value = true
    announcement.value = 'Wishes read.'
  } catch (failure) {
    wishError.value = failureMessage(failure)
  } finally {
    reading.value = false
  }
}

function dropWish(at: number) {
  wishes.value = wishes.value.filter((_, index) => index !== at)
}

function dropLimit(day: string) {
  limit.value[day] = ''
  delete wishedMinutes.value[day]
}

const picks = computed<ProposalPickRequest[]>(() =>
  (proposed.value ?? []).flatMap((entry) => {
    const eaterIds = entry.eaters.map((eater) => eater.id)
    if (entry.pick) return [{ day: entry.day, recipeId: entry.pick.recipeId, eaterIds, ...(Number(entry.scale) > 1 ? { scale: Number(entry.scale) } : {}) }]
    if (entry.leftovers) return [{ day: entry.day, recipeId: entry.leftovers.recipeId, eaterIds, leftovers: true }]
    return []
  }),
)

async function ask(forDays: string[], others: boolean) {
  if (working.value || forDays.length === 0) return
  working.value = true
  error.value = null
  announcement.value = 'Looking for meals…'
  try {
    const locked: ProposalLockRequest[] = (proposed.value ?? []).flatMap((entry) => (entry.pick && kept.value[entry.day] ? [{ day: entry.day, recipeId: entry.pick.recipeId }] : []))
    const leftovers = others ? (proposed.value ?? []).filter((entry) => entry.leftovers).length : leftoversCount.value
    const choosing = forDays.filter((day) => !locked.some((keep) => keep.day === day))
    const answer = await props.propose(forDays, seen.value.slice(-withoutLimit), nightsFor(forDays), locked, leftovers, preferencesToSend(wishes.value, choosing), pantryOffered.value ? pantryFirst.value : 'off')
    leftOut.value = Number(answer.leftOut) || 0
    const found = answer.days.some((entry) => entry.pick)
    if (!found) {
      if (others) noMore.value = true
      else nothing.value = true
      announcement.value = others ? 'No other recipes to suggest.' : 'There is no recipe to suggest.'
      return
    }
    noMore.value = false
    nothing.value = false
    proposed.value = answer.days
    wishes.value = answer.preferences ?? wishes.value
    kept.value = Object.fromEntries(answer.days.map((entry) => [entry.day, entry.locked]))
    const shown = answer.days.flatMap((entry) => [entry.pick, ...entry.alternates]).flatMap((recipe) => (recipe ? [recipe.recipeId] : []))
    seen.value = [...new Set([...seen.value, ...shown])]
    announcement.value = others ? 'Showing other meals.' : 'Showing suggested meals.'
  } catch (failure) {
    error.value = failureMessage(failure)
    announcement.value = ''
  } finally {
    working.value = false
  }
}

const suggest = () => ask(chosen.value, false)
const suggestOthers = () => ask((proposed.value ?? []).map((entry) => entry.day), true)

function use(entry: ProposedDayDetail, at: number) {
  const picked = entry.pick
  const chosenRecipe = entry.alternates[at]
  if (!picked || !chosenRecipe) return
  entry.pick = chosenRecipe
  entry.alternates = entry.alternates.map((recipe, index) => (index === at ? picked : recipe))
  for (const other of proposed.value ?? []) {
    if (other.leftovers?.recipeId === picked.recipeId) other.leftovers = { ...other.leftovers, recipeId: chosenRecipe.recipeId, title: chosenRecipe.title }
  }
  announcement.value = `${chosenRecipe.title} is now suggested for ${dayInWords(entry.day)}.`
}

function leaveOut(entry: ProposedDayDetail) {
  const source = entry.pick?.recipeId
  proposed.value = (proposed.value ?? []).filter((other) => other.day !== entry.day && !(source && other.leftovers?.recipeId === source))
  announcement.value = `${dayInWords(entry.day)} was left out.`
}

const adding = ref(false)
async function confirm() {
  if (adding.value || picks.value.length === 0) return
  adding.value = true
  try {
    if (await props.accept(picks.value)) open.value = false
  } finally {
    adding.value = false
  }
}
</script>

<template>
  <AppDialog v-model:open="open" title="Suggest meals" description="Nothing is added until you say so.">
    <div class="space-y-3" data-plan-suggest-dialog>
      <p class="sr-only" role="status" aria-live="polite" data-plan-suggest-announcement>{{ announcement }}</p>

      <template v-if="!proposed">
        <p v-if="week.eaters.length > 1" class="text-ink-muted">Tap a name to take them off a day.</p>
        <ul class="divide-y divide-line">
          <li v-for="day in days" :key="day" :data-day="day" data-plan-suggest-day>
            <AppCheckbox v-model="ticked[day]" :label="mealsOn(day) > 0 ? `${dayInWords(day)} (${mealsWords(day)})` : dayInWords(day)" />
            <div v-if="ticked[day]" class="flex flex-wrap items-end gap-x-3 gap-y-2 pb-3 pl-8" data-plan-suggest-night>
              <div
                v-if="week.eaters.length > 1"
                role="group"
                :aria-label="`Eating on ${dayInWords(day)}`"
                class="flex flex-wrap gap-1.5 pointer-coarse:gap-3"
                data-plan-suggest-eaters
              >
                <AppToggleChip
                  v-for="eater in week.eaters"
                  :key="eater.id"
                  :label="eater.name"
                  :pressed="(eating[day] ?? []).includes(eater.id)"
                  :data-eater-id="eater.id"
                  data-plan-suggest-eater
                  @toggle="toggleEater(day, eater.id)"
                />
              </div>
              <AppSelect v-model="limit[day]" label="Time" :options="limitOptions(day)" :name="`limit-${day}`" class="w-36" data-plan-suggest-limit />
            </div>
          </li>
        </ul>
        <div v-if="chosen.length > 1" class="space-y-1" data-plan-suggest-leftovers>
          <AppSelect v-model="leftoversAsked" label="Leftovers nights" :options="leftoversOptions" name="leftovers-nights" class="w-44" />
          <p v-if="leftoversCount > 0" class="text-ink-muted">Each eats an earlier meal again.</p>
        </div>
        <AppSelect v-if="pantryOffered" v-model="pantryFirst" label="Pantry" :options="pantryChoices" name="pantry-first" class="w-44" data-plan-suggest-pantry />
        <div v-if="wishesOffered" class="space-y-2" data-plan-wishes>
          <AppTextarea v-model="wishText" label="Anything for this week?" :hint="`${wishText.length}/${wishLimit}`" :rows="2" name="wishes" data-plan-wishes-text />
          <AppButton variant="secondary" label="Read" :loading="reading" :disabled="!canRead" data-plan-wishes-read @click="readOutWishes" />
          <AppAlert v-if="wishError" title="Could not read the wishes" data-plan-wishes-problem>{{ wishError }}</AppAlert>
          <template v-if="wishesRead">
            <p v-if="nothingRead" class="text-ink-muted" data-plan-wishes-nothing>Nothing was understood.</p>
            <ul v-if="wishes.length > 0 || limitLines.length > 0" class="space-y-1" aria-label="Understood" data-plan-wish-lines>
              <li v-for="(wish, at) in wishes" :key="`wish-${at}-${preferenceWords(wish)}`" class="flex items-center justify-between gap-2" data-plan-wish>
                <span class="min-w-0 break-words">{{ preferenceWords(wish) }}</span>
                <AppButton variant="quiet" label="Remove" class="shrink-0" :aria-label="`Remove ${preferenceWords(wish)}`" data-plan-wish-drop @click="dropWish(at)" />
              </li>
              <li v-for="[day, minutes] in limitLines" :key="`limit-${day}`" class="flex items-center justify-between gap-2" data-plan-wish-limit :data-day="day">
                <span class="min-w-0 break-words">{{ dayInWords(day) }}: {{ minutes }} minutes or less</span>
                <AppButton variant="quiet" label="Remove" class="shrink-0" :aria-label="`Remove ${dayInWords(day)}: ${minutes} minutes or less`" data-plan-wish-limit-drop @click="dropLimit(day)" />
              </li>
            </ul>
            <p v-for="(conflict, at) in standing" :key="`conflict-${at}`" class="break-words" data-plan-wish-conflict>{{ conflictWords(conflict.kind, conflict.members) }}</p>
            <div v-if="notUnderstood.length > 0" class="space-y-1" data-plan-wish-unread>
              <p class="font-medium">Not understood</p>
              <ul class="space-y-0.5 text-ink-muted">
                <li v-for="part in notUnderstood" :key="part" class="break-words" data-plan-wish-part>“{{ part }}”</li>
              </ul>
            </div>
          </template>
        </div>
        <p v-if="working" class="text-ink-muted" data-plan-suggest-loading>Looking for meals…</p>
        <p v-if="nothing" class="break-words" data-plan-suggest-empty>
          There is no recipe to suggest.
        </p>
        <p v-if="nothing && leftOut > 0" class="break-words" data-plan-suggest-left-out :data-count="leftOut">{{ leftOutWords }}</p>
      </template>

      <template v-else>
        <p v-if="working" class="text-ink-muted" data-plan-suggest-loading>Looking for other meals…</p>
        <p v-if="noMore" class="break-words" data-plan-suggest-nomore>There are no other recipes to suggest.</p>
        <p v-if="proposed.length === 0" class="text-ink-muted">Every day was left out.</p>
        <p v-if="leftOut > 0" class="break-words text-ink-muted" data-plan-suggest-left-out :data-count="leftOut">{{ leftOutWords }}</p>
        <ul v-if="wishes.length > 0" class="space-y-1" aria-label="Your wishes" data-plan-preferences>
          <li v-for="(wish, at) in wishes" :key="at" class="flex items-center gap-2" data-plan-preference :data-met="wish.met">
            <AppIcon :name="wish.met ? 'lucide:check' : 'lucide:x'" class="size-4 shrink-0" aria-hidden="true" />
            <span class="break-words">{{ preferenceWords(wish) }}<span class="sr-only">{{ wish.met ? ', met' : ', not met' }}</span></span>
          </li>
        </ul>
        <section v-for="entry in proposed" :key="entry.day" class="space-y-2" data-plan-proposed-day :data-day="entry.day">
          <div class="flex items-start justify-between gap-2">
            <div class="min-w-0">
              <h3 class="font-semibold">{{ dayInWords(entry.day) }}</h3>
              <p v-if="nightWords(entry)" class="break-words text-sm text-ink-muted" data-plan-proposed-night>{{ nightWords(entry) }}</p>
            </div>
            <div class="flex shrink-0 items-center gap-1 pointer-coarse:gap-2">
              <AppToggleChip
                v-if="entry.pick"
                label="Keep"
                :pressed="kept[entry.day] ?? false"
                :aria-label="`Keep ${entry.pick.title} on ${dayInWords(entry.day)}`"
                data-plan-proposed-keep
                @toggle="kept[entry.day] = !kept[entry.day]"
              />
              <AppButton
                variant="quiet"
                label="Leave out"
                :aria-label="entry.pick ? `Leave out ${entry.pick.title} on ${dayInWords(entry.day)}` : entry.leftovers ? `Leave out leftovers on ${dayInWords(entry.day)}` : `Leave out ${dayInWords(entry.day)}`"
                data-plan-proposed-drop
                @click="leaveOut(entry)"
              />
            </div>
          </div>
          <div v-if="entry.leftovers" class="space-y-1" data-plan-proposed-leftovers :data-recipe-id="entry.leftovers.recipeId">
            <p class="break-words font-medium">Leftovers of {{ entry.leftovers.title }}</p>
            <p class="break-words text-sm text-ink-muted">Cooked {{ dayInWords(entry.leftovers.sourceDay) }}.</p>
          </div>
          <div v-if="entry.pick" class="space-y-1" data-plan-proposed-pick :data-recipe-id="entry.pick.recipeId">
            <RouterLink :to="`/recipes/${entry.pick.recipeId}`" class="inline-flex min-h-(--kf-target) items-center break-words font-medium underline" @click="open = false">{{
              entry.pick.title
            }}</RouterLink>
            <ul class="space-y-0.5 text-sm text-ink-muted">
              <li v-for="reason in entry.pick.reasons" :key="reason" class="break-words" data-plan-proposed-reason>{{ reason }}</li>
              <li v-if="Number(entry.scale) > 1" data-plan-proposed-double>Cook double for the leftovers.</li>
            </ul>
          </div>
          <p v-else-if="!entry.leftovers" class="text-ink-muted" data-plan-proposed-none>No recipe is left for this day.</p>
          <ul v-if="entry.alternates.length > 0" class="space-y-2 border-l-2 border-line pl-3">
            <li
              v-for="(alternate, at) in entry.alternates"
              :key="alternate.recipeId"
              class="flex flex-wrap items-center justify-between gap-2"
              data-plan-proposed-alternate
              :data-recipe-id="alternate.recipeId"
            >
              <div class="min-w-0 flex-1 text-sm">
                <p class="break-words">{{ alternate.title }}</p>
                <p v-if="alternate.reasons.length > 0" class="break-words text-ink-muted">{{ alternate.reasons.join('. ') }}</p>
              </div>
              <AppButton
                variant="secondary"
                label="Use this"
                :aria-label="`Use ${alternate.title} on ${dayInWords(entry.day)}`"
                data-plan-proposed-use
                @click="use(entry, at)"
              />
            </li>
          </ul>
        </section>
      </template>

      <AppAlert v-if="error" title="Could not find meals" data-plan-problem>{{ error }}</AppAlert>
      <AppAlert v-if="problem && proposed" title="Could not add the meals" data-plan-problem>
        <p v-for="line in problem.split('\n')" :key="line" class="break-words">{{ line }}</p>
      </AppAlert>
    </div>
    <template #actions>
      <AppButton variant="secondary" label="Cancel" @click="open = false" />
      <template v-if="!proposed">
        <AppButton label="Suggest" :loading="working" :disabled="chosen.length === 0" data-plan-suggest-go @click="suggest" />
      </template>
      <template v-else>
        <AppButton variant="secondary" label="Suggest others" :disabled="working || proposed.length === 0" data-plan-suggest-others @click="suggestOthers" />
        <AppButton label="Add to the plan" :loading="adding" :disabled="picks.length === 0 || working" data-plan-suggest-accept @click="confirm" />
      </template>
    </template>
  </AppDialog>
</template>
