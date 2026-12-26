<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import type { PantryUseRowDetail } from '@/api'
import { describeMadeAmount, parseScaleFraction } from '@/features/cookLog/cookLog'
import { useCookLog } from '@/features/cookLog/useCookLog'
import { useCookLogForm } from '@/features/cookLog/useCookLogForm'
import { useOnline } from '@/features/export/useOnline'
import { formatNotInHouse } from '@/features/pantry/pantryFit'
import { usePantryUse } from '@/features/pantry/usePantryUse'
import { useRecipeFit } from '@/features/pantry/useRecipeFit'
import AppButton from '@/ui/AppButton.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useMediaQuery } from '@/ui/useMediaQuery'
import RecipePicture from '../photo/RecipePicture.vue'
import { isScale, parseScale, type Ingredient, type Recipe } from '../recipeModel'
import { describeCookScale } from '../servings'
import { useRecipeViewSettings } from '../useRecipeViewSettings'
import { useWakeLock } from '../useWakeLock'
import { chooseCloseAddress } from './closeAddress'
import CookHow from './CookHow.vue'
import CookIngredients from './CookIngredients.vue'
import CookLeft from './CookLeft.vue'
import CookOtherTimers from './CookOtherTimers.vue'
import CookProgress from './CookProgress.vue'
import CookReady from './CookReady.vue'
import CookScale from './CookScale.vue'
import CookStage from './CookStage.vue'
import CookStepView from './CookStepView.vue'
import { buildCookSteps, clearProgress, nameStepTimer, parseStepFromQuery, readProgress, writeProgress } from './cookSteps'
import { formatSpokenDuration } from './cookTimers'
import { describeNextStep } from './nextStep'
import { readPlannedMeal } from './plannedMealQuery'
import type { StepTime } from './stepTimes'
import { useCookTimers } from './useCookTimers'

const props = defineProps<{ recipe: Recipe; offline?: boolean }>()

/** 0 is Get ready, then the steps from 1, then the two questions after the cooking. */
type Stage = number | 'how' | 'left'

const route = useRoute()
const router = useRouter()
const { scale, units, weightUnit } = useRecipeViewSettings(props.recipe.id)
if (isScale(route.query.scale)) scale.value = route.query.scale
const { unavailable: wakeUnavailable } = useWakeLock()
const { summary, refreshAfterChange } = useCookLog(props.recipe.id, props.recipe.cookLog ?? null)
const reduceMotion = useMediaQuery('(prefers-reduced-motion: reduce)')
const wide = useMediaQuery('(min-width: 64rem)')
const online = useOnline()
const blocked = computed(() => !!props.offline || !online.value)

const steps = buildCookSteps(props.recipe)
const total = steps.length
const version = props.recipe.edits
const closeAddress = chooseCloseAddress(window.history.state?.back, `/recipes/${props.recipe.id}`)
const groups = props.recipe.groups
const ingredients = new Map(groups.flatMap((group) => group.ingredients).map((ingredient): [string, Ingredient] => [ingredient.id, ingredient]))

const kept = readProgress(props.recipe.id, version, total)
const current = ref<Stage>(parseStepFromQuery(route.query.step, total) ?? kept?.step ?? 0)
const ticked = ref(new Set(kept?.ticked ?? []))
const panelOpen = ref(false)
const announcement = ref('')
const root = ref<HTMLElement | null>(null)
/** Whether the cook was saved or left for later, after which no place is kept. */
let finished = false

const factor = computed(() => parseScale(scale.value))
const scaleWords = computed(() => describeCookScale(props.recipe.yield, factor.value))
const stepNumber = computed(() => (typeof current.value === 'number' && current.value > 0 ? current.value : null))
const entry = computed(() => (stepNumber.value ? steps[stepNumber.value - 1]! : null))
const stepLines = computed(() => {
  const ids = new Set(entry.value?.step.links.flatMap((link) => link.lineIds))
  return [...ids].flatMap((id) => ingredients.get(id) ?? [])
})
const inStep = computed(() => new Set(stepLines.value.map((ingredient) => ingredient.id)))
const nextLine = computed(() => (stepNumber.value && stepNumber.value < total ? describeNextStep(steps[stepNumber.value]!.step.text) : ''))
const asking = computed(() => current.value === 'how' || current.value === 'left')
const position = computed(() => {
  if (current.value === 'how') return 'How was it?'
  if (current.value === 'left') return 'What is left?'
  return current.value === 0 ? 'Get ready' : `Step ${current.value} of ${total}`
})

const fit = useRecipeFit(props.recipe.id, blocked)
const notInHouse = computed(() => (blocked.value || !fit.value ? '' : formatNotInHouse(fit.value.missing)))

const stepName = (step: number) => nameStepTimer(steps, (id) => ingredients.has(id), step)
const cookTimers = useCookTimers(props.recipe.id, version, stepName)
const stepTimers = computed(() => cookTimers.rows.value.filter((row) => row.step === stepNumber.value && row.state !== 'done'))
const otherTimers = computed(() => cookTimers.rows.value.filter((row) => !stepTimers.value.includes(row)))

const focusOn = async (selector: string) => {
  await nextTick()
  root.value?.querySelector<HTMLElement>(selector)?.focus()
}
const focusHeading = () => focusOn('[data-cook-heading]')

function startTimer(time: StepTime) {
  const step = stepNumber.value!
  const done = cookTimers.rows.value.find((row) => row.step === step && row.start === time.start && row.state === 'done')
  if (done) cookTimers.remove(done.id)
  const { id } = cookTimers.start(step, time)
  announcement.value = `${cookTimers.rows.value.find((row) => row.id === id)!.name} timer started for ${formatSpokenDuration(time.seconds)}`
  void focusOn(`[data-cook-timer][data-timer-id="${id}"]`)
}

function cancelTimer(id: string) {
  const start = cookTimers.find(id)?.start
  cookTimers.remove(id)
  void focusOn(`[data-time-start="${start}"]`)
}

function dismissTimer(id: string) {
  cookTimers.remove(id)
  void focusHeading()
}

function addMinute(id: string) {
  cookTimers.addMinute(id)
  void focusOn(`[data-cook-timer][data-timer-id="${id}"]`)
}

function persist() {
  if (finished || typeof current.value !== 'number') return
  writeProgress(props.recipe.id, version, { step: current.value, ticked: [...ticked.value] })
}

watch(
  current,
  async (stage) => {
    persist()
    if (typeof stage !== 'number') return
    const step = stage === 0 ? undefined : String(stage)
    if (route.query.step !== step || route.query.scale !== undefined) await router.replace({ query: { ...route.query, scale: undefined, step } })
  },
  { immediate: true },
)
watch(ticked, persist)
watch(scaleWords, (words) => {
  announcement.value = `Scale: ${words}`
})
watch(current, () => {
  announcement.value = position.value
  void focusHeading()
})

const go = (to: number) => {
  if (to >= 0 && to <= total) current.value = to
}
const move = (direction: number) => {
  if (typeof current.value === 'number') go(current.value + direction)
}

function toggle(id: string, on: boolean) {
  const copy = new Set(ticked.value)
  if (on) copy.add(id)
  else copy.delete(id)
  ticked.value = copy
}

const leave = () => void router.push(closeAddress)

function forgetProgress() {
  finished = true
  clearProgress(props.recipe.id)
}

const form = useCookLogForm(() => ({ recipeId: props.recipe.id, scale: scale.value, plannedMeal: readPlannedMeal(route.query) }))
const pantryUse = usePantryUse()
const madeWords = computed(() => {
  const fraction = parseScaleFraction(scale.value)
  return [props.recipe.title, fraction && describeMadeAmount(props.recipe.yield, fraction)].filter(Boolean).join(', ')
})

function finishCooking() {
  // A cook already saved is not asked about again.
  if (finished) return leave()
  // A household already read keeps the form, so the scale may have changed since.
  form.scaleInput = scale.value
  current.value = 'how'
}

async function finishSave(left: PantryUseRowDetail[]) {
  forgetProgress()
  await router.replace({ query: { ...route.query, week: undefined, meal: undefined } })
  if (left.length === 0) return leave()
  pantryUse.begin(left)
  current.value = 'left'
}

function chooseLater() {
  forgetProgress()
  leave()
}

const isOverlayOpen = () => panelOpen.value || !!root.value?.querySelector('[role="dialog"], [role="menu"], [role="listbox"]')

function handleKey(event: KeyboardEvent) {
  if (event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return
  if (asking.value || isOverlayOpen()) return
  if (event.key === 'Escape') return leave()
  const direction = { ArrowRight: 1, PageDown: 1, ArrowLeft: -1, PageUp: -1 }[event.key]
  if (!direction || (event.target as Element).closest?.('input, textarea, select, [role="radiogroup"]')) return
  event.preventDefault()
  move(direction)
}

onMounted(() => window.addEventListener('keydown', handleKey, true))
onBeforeUnmount(() => window.removeEventListener('keydown', handleKey, true))
</script>

<template>
  <div id="kf-night" ref="root" class="kf-night fixed inset-0 z-20 flex flex-col lg:flex-row" data-cook-mode :data-motion="reduceMotion ? 'reduced' : 'full'">
    <template v-if="wide">
      <div v-if="asking" class="relative w-85 shrink-0">
        <RecipePicture class="absolute inset-0" :recipe-id="recipe.id" :title="recipe.title" :photo="recipe.photo" />
        <AppIconButton full class="absolute top-4 left-4 rounded-full bg-ground text-ink shadow-md" icon="lucide:x" label="Close cook mode" :to="closeAddress" />
      </div>
      <aside v-else class="flex w-85 shrink-0 flex-col border-r border-line bg-surface">
        <div class="flex items-center gap-2 px-3 pt-[max(0.75rem,env(safe-area-inset-top))] pb-2">
          <AppIconButton full icon="lucide:x" label="Close cook mode" :to="closeAddress" />
          <p class="min-w-0 flex-1 truncate font-heading text-xl font-bold">{{ recipe.title }}</p>
        </div>
        <div class="min-h-0 flex-1 overflow-y-auto px-6 pb-6">
          <CookScale v-model:scale="scale" v-model:units="units" v-model:weight-unit="weightUnit" class="mb-3" :recipe="recipe" />
          <CookIngredients :groups="groups" :factor="factor" :units="units" :weight-unit="weightUnit" :ticked="ticked" :in-step="inStep" @toggle="toggle" />
        </div>
      </aside>
    </template>

    <div class="flex min-h-0 min-w-0 flex-1 flex-col">
      <header
        v-if="!wide"
        class="flex items-center gap-2 pt-[max(0.5rem,env(safe-area-inset-top))] pr-[max(0.5rem,env(safe-area-inset-right))] pl-[max(0.5rem,env(safe-area-inset-left))]"
      >
        <AppIconButton full icon="lucide:x" label="Close cook mode" :to="closeAddress" />
        <template v-if="stepNumber">
          <CookProgress class="flex-1" :step="stepNumber" :total="total" />
          <AppIconButton full icon="lucide:list-checks" label="All ingredients" @click="panelOpen = true" />
        </template>
      </header>
      <div v-else-if="stepNumber" class="mx-auto w-full max-w-[51.25rem] px-5 pt-9">
        <CookProgress :step="stepNumber" :total="total" />
      </div>

      <CookHow
        v-if="current === 'how'"
        :form="form"
        :recipe-id="recipe.id"
        :subtitle="madeWords"
        :blocked="blocked"
        :wide="wide"
        :animated="!reduceMotion"
        :refresh="refreshAfterChange"
        @saved="finishSave"
        @later="chooseLater"
      >
        <template #timers>
          <CookOtherTimers :rows="otherTimers" @go-to="go" @add-minute="addMinute" @dismiss="dismissTimer" />
        </template>
      </CookHow>
      <CookLeft v-else-if="current === 'left'" :form="pantryUse" :wide="wide" :animated="!reduceMotion" @close="leave">
        <template #timers>
          <CookOtherTimers :rows="otherTimers" @go-to="go" @add-minute="addMinute" @dismiss="dismissTimer" />
        </template>
      </CookLeft>
      <CookStage v-else :content="current" :animated="!reduceMotion" @swipe="move">
        <CookReady v-if="current === 0" :recipe="recipe" :not-in-house="notInHouse" :cook-log="summary">
          <div v-if="!wide" class="mt-4 border-t border-line pt-3">
            <CookScale v-model:scale="scale" v-model:units="units" v-model:weight-unit="weightUnit" :recipe="recipe" />
            <h2 class="mt-4 mb-1 text-xl">Get these out</h2>
            <CookIngredients :groups="groups" :factor="factor" :units="units" :weight-unit="weightUnit" :ticked="ticked" @toggle="toggle" />
          </div>
        </CookReady>
        <CookStepView
          v-else
          :entry="entry!"
          :step="stepNumber!"
          :total="total"
          :ingredients="ingredients"
          :listed="wide ? [] : stepLines"
          :factor="factor"
          :units="units"
          :weight-unit="weightUnit"
          :timers="stepTimers"
          :sound-on="cookTimers.soundOn.value"
          @start="startTimer"
          @pause="cookTimers.pauseTimer"
          @resume="cookTimers.resume"
          @add-minute="addMinute"
          @cancel="cancelTimer"
          @toggle-sound="cookTimers.toggleSound"
        />
        <p v-if="wakeUnavailable" class="mt-4 text-sm text-ink-muted" data-wake-note>This browser may let the screen sleep.</p>
        <template #timers>
          <CookOtherTimers :rows="otherTimers" @go-to="go" @add-minute="addMinute" @dismiss="dismissTimer" />
        </template>
        <template #foot>
          <div v-if="current === 0" class="flex items-center gap-5">
            <AppButton class="min-h-15! flex-1 text-lg lg:flex-none lg:px-16!" label="Start cooking" icon="lucide:flame" @click="go(1)" />
            <p v-if="wide" class="text-ink-muted">Tick things off as you get them out.</p>
          </div>
          <div v-else class="flex flex-wrap items-center gap-x-3.5 gap-y-2">
            <p v-if="nextLine" class="line-clamp-1 w-full text-ink-muted lg:order-last lg:line-clamp-2 lg:w-auto lg:flex-1 [@media(max-height:479px)]:hidden" data-next-line>{{ nextLine }}</p>
            <AppButton class="min-h-14! min-w-16 text-lg lg:min-h-17! lg:px-6!" variant="secondary" icon="lucide:chevron-left" @click="move(-1)">
              <span :class="wide ? '' : 'sr-only'">Back</span>
            </AppButton>
            <AppButton v-if="current !== total" class="min-h-14! flex-1 text-lg lg:min-h-17! lg:w-55 lg:flex-none" label="Next" @click="move(1)" />
            <AppButton v-else class="min-h-14! flex-1 text-lg lg:min-h-17! lg:w-55 lg:flex-none" label="Finish" @click="finishCooking" />
          </div>
        </template>
      </CookStage>
    </div>

    <p class="sr-only" role="status" aria-live="polite" data-cook-announcement>{{ announcement }}</p>
    <p class="sr-only" aria-live="assertive" aria-atomic="true" data-timer-announcement>{{ cookTimers.announcement.value }}</p>

    <AppSidePanel v-model:open="panelOpen" title="All ingredients" portal="#kf-night">
      <CookScale v-model:scale="scale" v-model:units="units" v-model:weight-unit="weightUnit" class="mb-3" :recipe="recipe" />
      <CookIngredients :groups="groups" :factor="factor" :units="units" :weight-unit="weightUnit" :ticked="ticked" @toggle="toggle" />
    </AppSidePanel>
  </div>
</template>
