<script setup lang="ts">
import { computed, onBeforeUnmount, ref, shallowRef, watch } from 'vue'
import type { PlannedMealDetail, ShoppingListDetail, WeekAddedToShoppingListDetail, WeekPlanDetail } from '@/api'
import type { FitFacts } from '@/features/pantry/pantryFit'
import { formatFactor } from '@/features/recipe/servings'
import ShoppingAmount from '@/features/shopping/ShoppingAmount.vue'
import { formatAisleTitle, formatShownAmount, listRecipes } from '@/features/shopping/shoppingAmount'
import { readShoppingUnits } from '@/features/shopping/shoppingUnits'
import { createRational, ONE } from '@/kitchen/rational'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useAppToast } from '@/ui/useAppToast'
import { describeShelfFit } from './planShelf'
import { getFailureMessage, previewShopping, type ShoppingPreview } from './planningSource'
import { formatShortDay } from './weekDates'
import { formatAddedWords, formatLeftOutWords, formatThingCount, listMealsToPutOn, listShoppableMeals } from './weekShopping'

const props = defineProps<{
  week: WeekPlanDetail
  today: string
  online: boolean
  fits: ReadonlyMap<string, FitFacts> | null
  /** The household's list as it is, which says whose shares get replaced. */
  list: ShoppingListDetail | null
  /** The answer, or null when the change was not kept. */
  add: (mealIds: string[], leaveOutPantry: boolean, leftOut: string[]) => Promise<WeekAddedToShoppingListDetail | null>
  focusAfterClose: () => HTMLElement | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })

const debounce = 150
const system = readShoppingUnits()
const toast = useAppToast()

const meals = computed(() => listShoppableMeals(props.week))
const startsTicked = new Set(listMealsToPutOn(props.week, props.today).map((meal) => meal.id))
const choices = ref<Record<string, boolean>>({})
const isMealTicked = (id: string) => choices.value[id] ?? startsTicked.has(id)
const tickedMeals = computed(() => meals.value.filter((meal) => isMealTicked(meal.id)))

const leaveOut = ref(true)
const answer = shallowRef<ShoppingPreview | null>(null)
const reading = ref(true)
const failure = ref<string | null>(null)
const stocked = computed(() => answer.value?.stocked ?? false)

let latest = 0
let timer: ReturnType<typeof setTimeout> | undefined

/** Reads what the ticked dinners need; only the newest read counts. */
async function readThings() {
  clearTimeout(timer)
  const mine = ++latest
  reading.value = true
  failure.value = null
  try {
    const read = await previewShopping(
      props.week.week,
      tickedMeals.value.map((meal) => meal.id),
      leaveOut.value,
    )
    if (mine !== latest) return
    answer.value = read
  } catch (error) {
    if (mine !== latest) return
    failure.value = getFailureMessage(error)
  }
  reading.value = false
}

watch(
  () => JSON.stringify([tickedMeals.value.map((meal) => [meal.id, meal.scale.numerator, meal.scale.denominator]), leaveOut.value]),
  () => {
    // Closed, it keeps what it showed while it slides away.
    if (!open.value) return
    latest += 1
    reading.value = true
    failure.value = null
    clearTimeout(timer)
    timer = setTimeout(() => void readThings(), debounce)
  },
)
void readThings()
onBeforeUnmount(() => {
  clearTimeout(timer)
  latest += 1
})

const unticked = ref<Record<string, boolean>>({})
const groups = computed(() =>
  (answer.value?.things ?? []).map((group) => ({
    title: formatAisleTitle(group.aisle),
    things: group.things.map((thing) => ({
      key: thing.foodId ?? thing.lineIds[0]!,
      text: thing.text,
      lineIds: thing.lineIds,
      amount: formatShownAmount(thing.amount, system),
    })),
  })),
)
const things = computed(() => groups.value.flatMap((group) => group.things))
const count = computed(() => (tickedMeals.value.length === 0 ? 0 : things.value.filter((thing) => !unticked.value[thing.key]).length))

function formatDinnerDetail(meal: PlannedMealDetail) {
  const scale = createRational(BigInt(meal.scale.numerator), BigInt(meal.scale.denominator))
  const day = meal.day === props.today ? 'Tonight' : formatShortDay(meal.day)
  return scale.n === ONE.n && scale.d === ONE.d ? day : `${day} · ${formatFactor(scale)}`
}

function describeDinnerNeed(meal: PlannedMealDetail) {
  if (meal.shopped) return 'Added'
  if (stocked.value && !leaveOut.value) return ''
  return describeShelfFit(props.fits?.get(meal.recipeId!))?.words ?? ''
}

const leftOutWords = computed(() => (tickedMeals.value.length === 0 ? '' : formatLeftOutWords(answer.value?.leftOut ?? [])))
const replacedTitles = computed(() => {
  const onList = new Set((props.list?.aisles ?? []).flatMap((group) => group.items.flatMap((item) => listRecipes(item).map((recipe) => recipe.id))))
  return [...new Map(tickedMeals.value.filter((meal) => onList.has(meal.recipeId!)).map((meal) => [meal.recipeId!, meal.title ?? ''])).values()]
})

const adding = ref(false)
const addOff = computed(() => !props.online || reading.value || failure.value !== null || count.value === 0)

async function addThings() {
  if (addOff.value || adding.value) return
  adding.value = true
  const added = count.value
  try {
    const done = await props.add(
      tickedMeals.value.map((meal) => meal.id),
      stocked.value && leaveOut.value,
      things.value.filter((thing) => unticked.value[thing.key]).flatMap((thing) => thing.lineIds),
    )
    if (!done) return
    open.value = false
    toast.say(formatAddedWords(added))
  } finally {
    adding.value = false
  }
}
</script>

<template>
  <AppSidePanel v-model:open="open" title="Shop for this week" beside :focus-after-close="focusAfterClose">
    <div class="space-y-5" data-plan-shop-dialog>
      <section class="space-y-1.5">
        <h3 class="text-sm font-semibold">Dinners</h3>
        <ul class="divide-y divide-line border-y border-line">
          <li v-for="meal in meals" :key="meal.id" class="py-1.5">
            <AppCheckbox
              :model-value="isMealTicked(meal.id)"
              :label="meal.title ?? ''"
              :data-meal-id="meal.id"
              data-plan-shop-meal
              @update:model-value="choices[meal.id] = $event"
            >
              <template #label>
                <span class="flex w-full items-center gap-3">
                  <span class="min-w-0 flex-1 leading-snug">
                    <span class="block font-semibold break-words">{{ meal.title }}</span>
                    <span class="sr-only">, </span>
                    <span class="block font-normal text-ink-muted">{{ formatDinnerDetail(meal) }}</span>
                  </span>
                  <span class="shrink-0 font-normal text-ink-muted">{{ describeDinnerNeed(meal) }}</span>
                </span>
              </template>
            </AppCheckbox>
          </li>
          <li v-if="stocked" class="flex items-center gap-1 py-1.5" data-plan-shop-pantry>
            <AppCheckbox v-model="leaveOut" label="Leave out what we have" />
            <AppInfo label="About leaving out what we have"
              ><p>So you do not buy what you already have. Foods in your pantry stay off the list. So do staples such as salt and oil, unless your pantry says they are out. It does not check that you have enough.</p></AppInfo
            >
          </li>
        </ul>
      </section>

      <p v-if="meals.length === 0 || tickedMeals.length === 0" class="text-ink-muted">Choose a dinner.</p>
      <div v-else-if="failure" class="space-y-3">
        <AppAlert title="Could not read what to buy">{{ failure }}</AppAlert>
        <AppButton variant="secondary" label="Try again" data-plan-shop-retry @click="readThings" />
      </div>
      <p v-else-if="!answer" class="text-ink-muted" aria-busy="true">Reading what to buy…</p>
      <div v-else :class="reading ? 'opacity-60' : ''" :aria-busy="reading" class="space-y-3" data-plan-shop-things>
        <p v-if="things.length === 0">You have everything.</p>
        <section v-else class="space-y-2">
          <h3 class="text-sm font-semibold">To buy</h3>
          <div v-for="group in groups" :key="group.title">
            <h4 class="py-1 font-sans text-sm font-normal text-ink-muted">{{ group.title }}</h4>
            <ul class="divide-y divide-line border-t border-line">
              <li v-for="thing in group.things" :key="thing.key" class="py-1">
                <AppCheckbox
                  :model-value="!unticked[thing.key]"
                  :label="thing.text"
                  data-plan-shop-thing
                  @update:model-value="unticked[thing.key] = !$event"
                >
                  <template #label>
                    <span class="flex w-full items-baseline gap-3">
                      <span class="min-w-0 flex-1 font-normal [overflow-wrap:anywhere]">{{ thing.text }}</span>
                      <template v-if="thing.amount.text">
                        <span class="sr-only">, </span>
                        <ShoppingAmount :amount="thing.amount" class="max-w-[55%] shrink-0 text-right font-normal text-ink-muted tabular-nums" />
                      </template>
                    </span>
                  </template>
                </AppCheckbox>
              </li>
            </ul>
          </div>
        </section>
      </div>

      <div v-if="leftOutWords || replacedTitles.length > 0" class="space-y-1 text-sm text-ink-muted">
        <p v-if="leftOutWords" class="break-words" data-plan-shop-left-out>{{ leftOutWords }}</p>
        <p v-if="replacedTitles.length > 0" class="break-words" data-plan-shop-replaces>Already on the list and replaced: {{ replacedTitles.join(', ') }}.</p>
      </div>
    </div>

    <template #foot>
      <AppButton
        class="flex-1"
        :label="count === 0 ? 'Add things' : `Add ${formatThingCount(count)}`"
        :loading="adding"
        :disabled="addOff"
        data-plan-shop-confirm
        @click="addThings"
      />
      <AppButton variant="secondary" label="Cancel" @click="open = false" />
    </template>
  </AppSidePanel>
</template>
