<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, useTemplateRef, watch } from 'vue'
import type { PantryLocationDetail, PantryStockDetail } from '@/api'
import { useMediaQuery } from '@/ui/useMediaQuery'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCombobox from '@/ui/AppCombobox.vue'
import { useAppToast } from '@/ui/useAppToast'
import PantryAddPlaces from './PantryAddPlaces.vue'
import { buildAddOptions, findStartOption, type AddOption } from './pantryAdd'
import { isSameStock } from './pantryFoods'
import { useFoodSearch } from './useFoodSearch'
import { usePantry } from './usePantry'

const PLACE_KEY = 'kf-pantry-put-in'

const props = defineProps<{
  locations: PantryLocationDetail[]
  locked: boolean
  /** Runs a change of the pantry, holding the page's controls while it is on its way. */
  run: (action: () => Promise<boolean>) => Promise<boolean>
}>()
/** Done or Escape put away the box that filled a phone's screen. */
const emit = defineEmits<{ closed: [] }>()

const { problem, stockFood, setState, revert } = usePantry()
const toast = useAppToast()
const combobox = useTemplateRef<{ focus: (quietly?: boolean) => void; blur: () => void }>('combobox')
const holder = useTemplateRef<HTMLElement>('holder')

const readRememberedPlace = () => {
  try {
    return localStorage.getItem(PLACE_KEY) ?? ''
  } catch {
    return ''
  }
}
const place = ref(readRememberedPlace())
watch(place, (value) => {
  try {
    localStorage.setItem(PLACE_KEY, value)
  } catch {
    // The choice then lasts only until the page closes.
  }
})
const chosen = computed(() => props.locations.find((location) => location.id === place.value) ?? props.locations[0])

const text = ref('')
const open = ref(false)
const { found, problem: searchProblem, isCurrent, retry, waitForCurrent } = useFoodSearch(text)
const options = computed(() => buildAddOptions(found.value ?? [], isCurrent.value ? text.value : null, props.locations, chosen.value?.id ?? ''))
const start = computed(() => findStartOption(options.value))
const nothing = 'No food by that name.'
const message = computed(() => searchProblem.value ?? (isCurrent.value && found.value && options.value.length === 0 ? nothing : undefined))
const status = computed(() => {
  if (!open.value || !isCurrent.value) return ''
  const count = options.value.length
  if (count === 0) return found.value ? nothing : ''
  return `${count} to pick. Use the up and down arrows and Enter.`
})

// Under 768 px the box has no place in the page, and fills the screen while its field is in use.
const wide = useMediaQuery('(min-width: 48rem)')
const engaged = ref(false)
const full = computed(() => engaged.value && !wide.value)
const frame = ref<{ top?: string; height?: string }>({})
let focusingQuietly = false

function engage() {
  if (!focusingQuietly) engaged.value = true
}

/** Puts focus in the field without opening the list or filling a phone's screen. */
function focus() {
  focusingQuietly = true
  combobox.value?.focus(true)
  focusingQuietly = false
}

/** Opens a phone's full screen with focus in its field. iOS shows the keyboard only when this all happens inside the tap. */
function openFull() {
  holder.value?.removeAttribute('inert')
  engaged.value = true
  combobox.value?.focus()
}

function close() {
  engaged.value = false
  open.value = false
  combobox.value?.blur()
  emit('closed')
}

/** Sizes the full screen to what the keyboard leaves in view. */
function fitToViewport() {
  const view = window.visualViewport
  frame.value = view ? { top: `${view.offsetTop}px`, height: `${view.height}px` } : {}
}

function releaseScreen() {
  document.documentElement.style.overflow = ''
  window.visualViewport?.removeEventListener('resize', fitToViewport)
  window.visualViewport?.removeEventListener('scroll', fitToViewport)
}

watch(full, (now) => {
  if (!now) return releaseScreen()
  document.documentElement.style.overflow = 'hidden'
  fitToViewport()
  window.visualViewport?.addEventListener('resize', fitToViewport)
  window.visualViewport?.addEventListener('scroll', fitToViewport)
})
onBeforeUnmount(() => {
  if (full.value) releaseScreen()
})

/** Takes back the last change. Answers with why when it could not. */
type Undo = () => Promise<string | null>

interface Said {
  message: string
  undo?: Undo
}

/** The last change, told in the full screen, where the keyboard would cover a toast. */
const said = ref<Said | null>(null)
const refusal = ref<string | null>(null)
let toastId: string | number | undefined

function tell(words: string, undo?: Undo) {
  if (full.value) {
    said.value = { message: words, undo }
    return
  }
  said.value = null
  toast.takeUndo()
  if (toastId !== undefined) toast.take(toastId)
  if (undo) toast.offerUndo(words, undo)
  else toastId = toast.say(words)
}

async function save(action: () => Promise<boolean>) {
  refusal.value = null
  const saved = await props.run(action)
  if (!saved) refusal.value = problem.value
  return saved
}

/** The full screen's Undo, told on its line. */
async function undoInPlace(undo: Undo) {
  said.value = null
  refusal.value = null
  const failure = await undo()
  if (failure) refusal.value = failure
  else tell('Undone.')
}

let saving = false

/** Finds the stock a save added. The server may keep typed words under a food's name, and another device may have added something too. */
function findAddedStock(locationId: string, before: ReadonlySet<string>, wanted: { foodId?: string; name: string }): PantryStockDetail | undefined {
  const added = props.locations.find((location) => location.id === locationId)?.stock.filter((held) => !before.has(held.id)) ?? []
  return added.find((held) => isSameStock(held, wanted)) ?? added[0]
}

async function pick({ name, foodId, stock, action }: AddOption) {
  const where = chosen.value
  if (!where || saving || props.locked) return
  place.value = where.id
  if (action === 'Already here') return tell(`${name} is already in ${where.name}.`)
  const typed = text.value
  const before = new Set(where.stock.map((held) => held.id))
  saving = true
  try {
    if (!(await save(() => (stock ? setState(stock.id, 'Have') : stockFood(where.id, foodId ? { foodId } : { name }))))) return
    if (text.value === typed) text.value = ''
    if (stock) tell(`Restocked ${name} in ${where.name}.`, () => revert(stock.id, stock.state))
    else {
      const added = findAddedStock(where.id, before, { foodId, name })
      tell(`Added ${added?.name ?? name} to ${where.name}.`, added && (() => revert(added.id, undefined)))
    }
    await nextTick()
    focus()
  } finally {
    saving = false
  }
}

let awaited: string | null = null

/** Enter with no row active: once the results for the text are in, picks what would be active. */
async function pickExactWhenFound() {
  const typed = text.value
  if (!typed.trim() || isCurrent.value || awaited === typed) return
  awaited = typed
  const current = await waitForCurrent()
  if (awaited === typed) awaited = null
  const named = options.value[start.value]
  if (current && open.value && named) await pick(named)
}

watch(text, (value) => {
  awaited = null
  refusal.value = null
  if (value) engage()
})

defineExpose({ focus, openFull })
</script>

<template>
  <div ref="holder" :class="wide ? 'min-w-0' : full ? 'contents' : 'sr-only'" :inert="!wide && !full ? true : undefined" data-pantry-add>
    <div
      :class="full ? 'fixed inset-0 z-30 flex flex-col bg-ground px-[max(1rem,env(safe-area-inset-left))] pt-[max(0.75rem,env(safe-area-inset-top))] pb-[env(safe-area-inset-bottom)]' : ''"
      :style="full ? frame : undefined"
      :data-full="full ? '' : undefined"
      data-pantry-add-box
    >
      <AppCombobox
        ref="combobox"
        v-model="text"
        v-model:open="open"
        label="Add an item"
        placeholder="Add an item"
        :icon="full ? 'lucide:search' : 'lucide:plus'"
        hide-label
        clear-label="Clear the food search"
        :maxlength="100"
        :inline="full"
        :options="options"
        :option-key="(option: AddOption) => option.key"
        :start="start"
        :stale="!isCurrent"
        :message="message"
        @pick="pick"
        @submit="pickExactWhenFound"
        @focus="engage"
        @leave="engaged = false"
        @escape="full && close()"
      >
        <template v-if="full && locations.length > 1" #before>
          <PantryAddPlaces :model-value="chosen?.id" :locations="locations" @update:model-value="place = $event!" />
        </template>
        <template v-if="!full && locations.length > 1" #top>
          <PantryAddPlaces :model-value="chosen?.id" :locations="locations" @update:model-value="place = $event!" />
        </template>
        <template v-if="full" #trailing>
          <AppButton variant="quiet" label="Done" data-pantry-add-done @click="close" />
        </template>
        <template v-if="full" #between>
          <div class="flex items-center justify-between gap-2" :class="said ? '' : 'sr-only'">
            <p role="status" class="min-w-0 break-words" data-pantry-add-said>{{ said?.message }}</p>
            <AppButton v-if="said?.undo" variant="secondary" label="Undo" data-pantry-add-undo @mousedown.prevent @click="undoInPlace(said.undo)" />
          </div>
          <p v-if="refusal" class="text-tone-bad-ink" data-pantry-add-problem>{{ refusal }}</p>
        </template>
        <template #option="{ option }">
          <div class="flex w-full items-center gap-3" data-pantry-food-result :data-food-id="option.foodId" :data-own-item="option.foodId ? undefined : ''" :data-pantry-typed="option.typed ? '' : undefined">
            <span class="min-w-0 flex-1 break-words">
              <span data-pantry-result-part>{{ option.typed ? `“${option.name}”` : option.name }}</span>
              <span v-if="option.note" class="ml-2 text-sm text-ink-muted" data-pantry-result-part>{{ option.note }}</span>
            </span>
            <span class="shrink-0 text-sm font-medium" :class="option.action === 'Already here' ? 'text-ink-muted' : 'text-primary'" data-pantry-result-part>{{ option.action }}</span>
          </div>
        </template>
        <template #message>
          <div v-if="searchProblem" class="space-y-2" data-pantry-search-failed>
            <AppAlert tone="caution">{{ searchProblem }}</AppAlert>
            <AppButton variant="secondary" label="Try again" @mousedown.prevent @click="retry" />
          </div>
          <p v-else class="text-ink-muted" data-pantry-food-nothing>{{ message }}</p>
        </template>
      </AppCombobox>
      <p role="status" class="sr-only" data-pantry-add-status>{{ status }}</p>
    </div>
  </div>
</template>
