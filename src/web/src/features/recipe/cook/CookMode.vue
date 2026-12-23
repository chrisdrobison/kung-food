<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useMediaQuery } from '@/ui/useMediaQuery'
import CookedThisButton from '@/features/cookLog/CookedThisButton.vue'
import { useCookLog } from '@/features/cookLog/useCookLog'
import { readPlannedMeal } from './plannedMealQuery'
import IngredientAmount from '../IngredientAmount.vue'
import RecipeScale from '../RecipeScale.vue'
import { parseScale, isScale, splitStepIntoPieces, formatIngredientAmount, formatIngredientLabel, describeShownIngredient, weightNote, type Ingredient, type Recipe } from '../recipeModel'
import { formatFactor, computeServings, getServingsBase, formatServingsInput } from '../servings'
import { useRecipeViewSettings } from '../useRecipeViewSettings'
import { useWakeLock } from '../useWakeLock'
import { clearProgress, buildCookSteps, formatStepName, readProgress, parseStepFromQuery, splitStepIntoSegments, getSwipeDirection, writeProgress } from './cookSteps'
import { formatClock, getMillisecondsLeft, formatRange, formatSpokenDuration, buildTimerId, addArticle } from './cookTimers'
import CookTimerTray from './CookTimerTray.vue'
import { findStepTimes, type StepTime } from './stepTimes'
import { useCookTimers } from './useCookTimers'

const props = defineProps<{ recipe: Recipe; offline?: boolean }>()

const route = useRoute()
const router = useRouter()
const { scale, units, weightUnit } = useRecipeViewSettings(props.recipe.id)
if (isScale(route.query.scale)) scale.value = route.query.scale
const plannedMeal = computed(() => readPlannedMeal(route.query))
const forgetPlannedMeal = () => void router.replace({ query: { ...route.query, week: undefined, meal: undefined } })
const { unavailable: wakeUnavailable } = useWakeLock()
useCookLog(props.recipe.id, props.recipe.cookLog ?? null)
const reduceMotion = useMediaQuery('(prefers-reduced-motion: reduce)')

const steps = buildCookSteps(props.recipe)
const total = steps.length
const version = props.recipe.edits
const recipePath = `/recipes/${props.recipe.id}`

const kept = readProgress(props.recipe.id, version, total)
const current = ref(parseStepFromQuery(route.query.step, total) ?? kept?.step ?? 1)
const ticked = ref(new Set(kept?.ticked ?? []))
const panelOpen = ref(false)
const announcement = ref('')
const heading = ref<HTMLElement | null>(null)
const area = ref<HTMLElement | null>(null)
const root = ref<HTMLElement | null>(null)
let finished = false

const factor = computed(() => parseScale(scale.value))
const ingredients = computed(
  () => new Map(props.recipe.groups.flatMap((group) => group.ingredients).map((ingredient): [string, Ingredient] => [ingredient.id, ingredient])),
)
const formatLineAmount = (ingredient: Ingredient) => formatIngredientAmount(ingredient, factor.value, units.value, weightUnit.value)

const needsTasteAdjust = (ingredient: Ingredient) => describeShownIngredient(ingredient, factor.value, units.value, weightUnit.value).tasteAdjust
const isNotScaled = (ingredient: Ingredient) => describeShownIngredient(ingredient, factor.value, units.value, weightUnit.value).notScaled
const needsRichLabel = (ingredient: Ingredient) => describeShownIngredient(ingredient, factor.value, units.value, weightUnit.value).estimate || needsTasteAdjust(ingredient) || isNotScaled(ingredient)

const hasEstimate = (list: Ingredient[]) => list.some((ingredient) => describeShownIngredient(ingredient, factor.value, units.value, weightUnit.value).estimate)
const allIngredients = computed(() => props.recipe.groups.flatMap((group) => group.ingredients))

const entry = computed(() => steps[current.value - 1]!)
const pieces = computed(() => splitStepIntoPieces(entry.value.step))
const linked = computed(() => {
  const seen = new Set<string>()
  return entry.value.step.links.flatMap((link) => {
    const ingredient = ingredients.value.get(link.lineId)
    if (!ingredient || seen.has(ingredient.id)) return []
    seen.add(ingredient.id)
    return [ingredient]
  })
})

const scaleValue = computed(() => {
  const base = getServingsBase(props.recipe.yield)
  if (base && props.recipe.yield?.unit) return `${formatServingsInput(computeServings(base, factor.value))} ${props.recipe.yield.unit}`
  return formatFactor(factor.value)
})
const scaleOpen = ref(false)

const position = computed(() => `Step ${current.value} of ${total}`)

const stepName = (step: number) => formatStepName(steps, step)
const cookTimers = useCookTimers(props.recipe.id, version, stepName)
const times = computed(() => findStepTimes(entry.value.step.text))
const cut = computed(() => splitStepIntoSegments(pieces.value, times.value, (lineId) => ingredients.value.has(lineId)))

const findTimer = (time: StepTime) => cookTimers.find(buildTimerId({ step: current.value, start: time.start }))
const formatTimeLabel = (time: StepTime) => {
  const timer = findTimer(time)
  const spoken = formatSpokenDuration(time.seconds)
  if (timer) return `${spoken} timer ${timer.state}. Show it`
  const start = `Start ${addArticle(spoken)} timer`
  return time.upper === null ? start : `${start}, the lower end of ${formatRange(time.seconds, time.upper)}`
}

function focusTimer(id: string) {
  const row = root.value?.querySelector<HTMLElement>(`[data-timer-id="${id}"]`)
  row?.focus()
  row?.scrollIntoView?.({ block: 'nearest' })
}

function onTime(time: StepTime) {
  const { id, started } = cookTimers.start(current.value, time)
  if (!started) return focusTimer(id)
  announcement.value = `${stepName(current.value)} timer started for ${formatSpokenDuration(time.seconds)}`
}

async function onRemove(id: string) {
  cookTimers.remove(id)
  await nextTick()
  heading.value?.focus()
}

function persist() {
  if (finished) return
  writeProgress(props.recipe.id, version, { step: current.value, ticked: [...ticked.value] })
}

watch(
  current,
  async (step) => {
    persist()
    if (String(route.query.step) !== String(step) || route.query.scale !== undefined) await router.replace({ query: { ...route.query, scale: undefined, step: String(step) } })
  },
  { immediate: true },
)
watch(ticked, persist)
watch(scaleValue, (value) => {
  announcement.value = `Scale: ${value}`
})
watch(current, async () => {
  announcement.value = position.value
  await nextTick()
  heading.value?.focus()
  area.value?.scrollTo?.({ top: 0 })
})

const go = (to: number) => {
  if (to >= 1 && to <= total) current.value = to
}
const formatTimeLeft = (time: StepTime) => {
  const timer = findTimer(time)
  return timer ? formatClock(getMillisecondsLeft(timer, cookTimers.now.value)) : ''
}
const getTimerClass = (time: StepTime) => {
  const state = findTimer(time)?.state
  if (state === 'done') return 'bg-tone-good text-tone-good-ink ring-tone-good-line'
  if (state) return 'bg-tone-caution text-tone-caution-ink ring-tone-caution-line'
  return 'bg-sunken text-ink ring-line-strong'
}
const goToNextStep = () => go(current.value + 1)
const goToPreviousStep = () => go(current.value - 1)

function toggle(id: string, on: boolean) {
  const copy = new Set(ticked.value)
  if (on) copy.add(id)
  else copy.delete(id)
  ticked.value = copy
}

function finishCooking() {
  finished = true
  clearProgress(props.recipe.id)
  void router.push(recipePath)
}

function onKey(event: KeyboardEvent) {
  if (event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return
  if (event.key === 'Escape') {
    if (!panelOpen.value && !scaleOpen.value) void router.push(recipePath)
    return
  }
  if (panelOpen.value || scaleOpen.value) return
  const direction = { ArrowRight: 1, PageDown: 1, ArrowLeft: -1, PageUp: -1 }[event.key]
  if (!direction) return
  event.preventDefault()
  go(current.value + direction)
}

let touchStart: { x: number; y: number } | null = null
const onTouchStart = (event: TouchEvent) => {
  const touch = event.touches[0]
  touchStart = touch && event.touches.length === 1 ? { x: touch.clientX, y: touch.clientY } : null
}
const onTouchEnd = (event: TouchEvent) => {
  const touch = event.changedTouches[0]
  if (!touchStart || !touch) return
  const direction = getSwipeDirection(touch.clientX - touchStart.x, touch.clientY - touchStart.y)
  touchStart = null
  if (direction) go(current.value + direction)
}

onMounted(() => window.addEventListener('keydown', onKey, true))
onBeforeUnmount(() => window.removeEventListener('keydown', onKey, true))
</script>

<template>
  <div id="kf-night" ref="root" class="kf-night fixed inset-0 z-20 flex flex-col" data-cook-mode :data-motion="reduceMotion ? 'reduced' : 'full'">
    <header
      class="flex items-center gap-2 pt-[max(0.5rem,env(safe-area-inset-top))] pr-[max(0.75rem,env(safe-area-inset-right))] pl-[max(0.75rem,env(safe-area-inset-left))]"
    >
      <AppButton variant="quiet" label="Close" icon="lucide:x" :to="recipePath" />
      <p class="min-w-0 flex-1 truncate text-center text-sm text-ink-muted">{{ recipe.title }}</p>
      <AppButton variant="secondary" label="Ingredients" icon="lucide:list-checks" @click="panelOpen = true" />
    </header>
    <div
      role="progressbar"
      aria-label="Progress through the steps"
      :aria-valuemin="1"
      :aria-valuemax="total"
      :aria-valuenow="current"
      :aria-valuetext="position"
      class="mx-[max(0.75rem,env(safe-area-inset-left))] mt-2 h-1 rounded-full bg-sunken"
    >
      <div class="h-full rounded-full bg-primary" :style="{ width: `${(current / total) * 100}%` }" />
    </div>

    <div
      ref="area"
      class="min-h-0 flex-1 overflow-y-auto pr-[max(1rem,env(safe-area-inset-right))] pl-[max(1rem,env(safe-area-inset-left))]"
      data-cook-step-area
      @touchstart.passive="onTouchStart"
      @touchend.passive="onTouchEnd"
      @touchcancel.passive="touchStart = null"
    >
      <div :key="current" class="mx-auto max-w-[40rem] py-6" :class="{ 'kf-cook-in': !reduceMotion }">
        <p v-if="entry.group" class="mb-1 text-ink-muted" data-cook-group>{{ entry.group }}</p>
        <h2 ref="heading" tabindex="-1" class="mb-4 text-base font-semibold text-ink-muted outline-none" data-cook-heading>{{ position }}</h2>
        <p class="whitespace-pre-line" style="font-size: clamp(1.5rem, 1.1rem + 1.8vw, 2.25rem); line-height: 1.45" data-cook-text>
          <template v-for="(piece, at) in cut.segments" :key="at">
            <template v-if="piece.lineId && ingredients.has(piece.lineId)">
              <span data-step-link class="rounded-sm bg-sunken px-1 font-medium ring-1 ring-line">{{ piece.text }}</span>
              <span v-if="formatLineAmount(ingredients.get(piece.lineId)!)" data-inline-amount class="text-ink-muted"> (<IngredientAmount :ingredient="ingredients.get(piece.lineId)!" :factor="factor" :units="units" :weight-unit="weightUnit" /><span v-if="needsTasteAdjust(ingredients.get(piece.lineId)!)" data-taste-adjust>, taste and adjust</span><span v-if="isNotScaled(ingredients.get(piece.lineId)!)" data-not-scaled>, not scaled</span>)</span>
            </template>
            <button
              v-else-if="piece.time"
              type="button"
              data-time-button
              :data-timer-state="findTimer(piece.time)?.state ?? 'idle'"
              :aria-label="formatTimeLabel(piece.time)"
              class="-my-1 inline-flex min-h-11 items-center gap-1 rounded-md px-2 align-middle font-medium ring-1"
              :class="getTimerClass(piece.time)"
              @click="onTime(piece.time)"
            >
              <AppIcon name="lucide:timer" class="size-[0.9em] shrink-0" />{{ piece.text
              }}<span v-if="findTimer(piece.time)" data-time-left class="tabular-nums"> · {{ formatTimeLeft(piece.time) }}</span>
            </button>
            <template v-else>{{ piece.text }}</template>
          </template>
        </p>
        <section v-if="cut.unplaced.length > 0" class="mt-6 flex flex-wrap gap-2" aria-label="Timers for this step" data-step-times>
          <AppButton
            v-for="time in cut.unplaced"
            :key="time.start"
            class="min-h-14! text-lg"
            variant="secondary"
            icon="lucide:timer"
            :label="entry.step.text.slice(time.start, time.start + time.length)"
            :aria-label="formatTimeLabel(time)"
            data-step-time
            @click="onTime(time)"
          />
        </section>
        <section v-if="linked.length > 0" class="mt-8" aria-label="Ingredients for this step" data-step-ingredients>
          <ul class="divide-y divide-line text-lg">
            <li v-for="ingredient in linked" :key="ingredient.id" data-step-ingredient class="flex gap-3 py-2">
              <IngredientAmount data-amount class="w-28 shrink-0 font-medium tabular-nums" :ingredient="ingredient" :factor="factor" :units="units" :weight-unit="weightUnit" />
              <div>
                <span data-name>{{ formatIngredientLabel(ingredient) }}</span>
                <span v-if="needsTasteAdjust(ingredient)" data-taste-adjust class="block text-sm text-ink-muted">taste and adjust</span>
                <span v-if="isNotScaled(ingredient)" data-not-scaled class="block text-sm text-ink-muted">not scaled</span>
              </div>
            </li>
          </ul>
          <div v-if="hasEstimate(linked)" class="mt-1 flex justify-end">
            <AppInfo label="About estimated weights" portal="#kf-night"><p data-weight-note>{{ weightNote }}</p></AppInfo>
          </div>
        </section>
      </div>
      <div v-if="current === total" class="mx-auto max-w-[40rem] pb-4" data-cook-done>
        <CookedThisButton :recipe-id="recipe.id" :recipe-title="recipe.title" :scale="scale" :planned-meal="plannedMeal" :offline="offline" @saved="forgetPlannedMeal" portal="#kf-night" />
      </div>
      <div class="mx-auto max-w-[40rem] space-y-1 pb-4 text-sm text-ink-muted">
        <p v-if="wakeUnavailable" data-wake-note>This browser may let the screen sleep.</p>
      </div>
    </div>

    <p class="sr-only" role="status" aria-live="polite" data-cook-announcement>{{ announcement }}</p>
    <p class="sr-only" aria-live="assertive" aria-atomic="true" data-timer-announcement>{{ cookTimers.announcement.value }}</p>

    <CookTimerTray
      :rows="cookTimers.rows.value"
      :sound-on="cookTimers.soundOn.value"
      @pause="cookTimers.pauseTimer"
      @resume="cookTimers.resume"
      @add-minute="cookTimers.addMinute"
      @remove="onRemove"
      @go-to="go"
      @toggle-sound="cookTimers.toggleSound"
    />

    <footer
      class="grid grid-cols-2 gap-3 border-t border-line pt-3 pr-[max(0.75rem,env(safe-area-inset-right))] pb-[max(0.75rem,env(safe-area-inset-bottom))] pl-[max(0.75rem,env(safe-area-inset-left))]"
    >
      <AppButton
        class="col-span-2 min-h-14! text-lg"
        variant="secondary"
        :label="`Scale: ${scaleValue}`"
        data-scale-button
        @click="scaleOpen = true"
      />
      <AppButton class="min-h-14! text-lg" variant="secondary" label="Back" :disabled="current === 1" @click="goToPreviousStep" />
      <AppButton v-if="current < total" class="min-h-14! text-lg" label="Next" @click="goToNextStep" />
      <AppButton v-else class="min-h-14! text-lg" label="Finish" @click="finishCooking" />
    </footer>

    <AppSidePanel v-model:open="scaleOpen" title="Scale" portal="#kf-night">
      <RecipeScale v-model="scale" :recipe-yield="recipe.yield" :groups="recipe.groups" :step-groups="recipe.stepGroups" portal="#kf-night" large />
    </AppSidePanel>

    <AppSidePanel v-model:open="panelOpen" title="Ingredients" portal="#kf-night">
      <section
        v-for="group in recipe.groups"
        :key="group.id"
        :role="group.title ? 'group' : undefined"
        :aria-label="group.title || undefined"
        class="mb-4"
      >
        <h3 v-if="group.title" class="mb-1 font-semibold">{{ group.title }}</h3>
        <ul>
          <li v-for="ingredient in group.ingredients" :key="ingredient.id" data-cook-ingredient>
            <AppCheckbox
              :model-value="ticked.has(ingredient.id)"
              :label="`${formatLineAmount(ingredient)} ${formatIngredientLabel(ingredient)}`.trim()"
              @update:model-value="toggle(ingredient.id, $event === true)"
            >
              <template v-if="needsRichLabel(ingredient)" #label
                ><IngredientAmount :ingredient="ingredient" :factor="factor" :units="units" :weight-unit="weightUnit" /> {{ formatIngredientLabel(ingredient) }}<span v-if="needsTasteAdjust(ingredient)" data-taste-adjust class="text-sm text-ink-muted">, taste and adjust</span><span v-if="isNotScaled(ingredient)" data-not-scaled class="text-sm text-ink-muted">, not scaled</span></template
              >
            </AppCheckbox>
          </li>
        </ul>
      </section>
      <div v-if="hasEstimate(allIngredients)" class="flex justify-end">
        <AppInfo label="About estimated weights" portal="#kf-night"><p data-weight-note>{{ weightNote }}</p></AppInfo>
      </div>
    </AppSidePanel>
  </div>
</template>
