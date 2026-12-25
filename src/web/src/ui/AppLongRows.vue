<script setup lang="ts" generic="T extends { id: string }">
import { computed, getCurrentInstance, onBeforeUnmount, onMounted, onUpdated, shallowRef, watch, type FunctionalComponent, type VNode } from 'vue'
import { ROWS_DRAWN_FIRST } from './drawnFirst'
import { recallRows } from './rowMemory'

const props = withDefaults(
  defineProps<{
    items: readonly T[]
    /** What a row that is not drawn says. */
    label: (item: T) => string
    /** Attributes a row needs even when it is not drawn. */
    attributes?: (item: T) => Record<string, unknown>
    /** How many rows are drawn at once; `shareDrawnFirst` shares them among a page's lists. */
    first?: number
    /** A row that is always drawn. */
    keep?: string | null
    /** The name to remember the rows' heights under, so going back to the page finds the same place. */
    remember?: string
    /** While it answers true no row is drawn or taken down. */
    pause?: () => boolean
  }>(),
  { first: ROWS_DRAWN_FIRST, attributes: undefined, keep: null, remember: undefined, pause: undefined },
)
const slots = defineSlots<{
  /** One `li`. The list element around the rows must hold nothing else. */
  default: (props: { item: T }) => VNode[]
}>()

const nearView = '1500px'
const pauseCheck = 200

/** A component of its own, so that drawing one row does not draw the others again. */
const DrawnRow: FunctionalComponent<{ item: T; draw: (props: { item: T }) => VNode[] }> = ({ item, draw }) => {
  const nodes = draw({ item })
  return nodes.length === 1 ? nodes[0] : nodes
}
DrawnRow.props = ['item', 'draw']

const memory = recallRows(props.remember)
const near = shallowRef<ReadonlySet<string>>(new Set())
const everyRow = computed(() => props.items.length <= props.first)
const isDrawn = (id: string) => everyRow.value || near.value.has(id) || id === props.keep

watch(
  () => props.items,
  (items) => {
    const listed = new Set(items.map((item) => item.id))
    near.value = new Set([...items.slice(0, props.first).map((item) => item.id), ...[...near.value].filter((id) => listed.has(id))])
  },
  { immediate: true },
)

const getHeight = (id: string) => memory.heights.get(id) ?? memory.usual.value
const holdRoom = (id: string) => {
  const height = getHeight(id)
  return height === null || height === undefined ? undefined : { minHeight: `${height}px` }
}

const instance = getCurrentInstance()!
const findList = () => (instance.proxy?.$el as Node | undefined)?.parentElement ?? null

/** The box the rows scroll in, or null for the page. */
function findScrollBox(from: Element) {
  for (let el: Element | null = from; el && el !== document.body && el !== document.documentElement; el = el.parentElement) {
    const { overflowX, overflowY } = getComputedStyle(el)
    if (/auto|scroll/.test(overflowX + overflowY)) return el
  }
  return null
}

let rowsObserver: IntersectionObserver | undefined
let widthObserver: ResizeObserver | undefined
let resume: ReturnType<typeof setTimeout> | undefined
let late: IntersectionObserverEntry[] = []
const watched = new Map<Element, string>()

function rememberHeight(id: string, height: number) {
  if (height > 0) memory.heights.set(id, height)
}

function redraw(entries: IntersectionObserverEntry[]) {
  late.push(...entries)
  clearTimeout(resume)
  if (props.pause?.()) {
    resume = setTimeout(() => redraw([]), pauseCheck)
    return
  }
  const next = new Set(near.value)
  for (const { target, isIntersecting, boundingClientRect } of late) {
    const id = watched.get(target)
    if (!id) continue
    if (isIntersecting) next.add(id)
    else if (next.has(id) && !target.contains(document.activeElement)) {
      rememberHeight(id, boundingClientRect.height)
      next.delete(id)
    }
  }
  late = []
  near.value = next
}

function watchRows() {
  const list = findList()
  if (!list) return
  if (everyRow.value) {
    rowsObserver?.disconnect()
    rowsObserver = undefined
    watched.clear()
    return
  }
  rowsObserver ??= new IntersectionObserver(redraw, { root: findScrollBox(list), rootMargin: nearView })
  const present = new Set<Element>()
  props.items.forEach((item, at) => {
    const row = list.children[at]
    if (!row) return
    present.add(row)
    if (watched.has(row)) return
    watched.set(row, item.id)
    rowsObserver!.observe(row)
  })
  for (const row of watched.keys()) {
    if (present.has(row)) continue
    rowsObserver.unobserve(row)
    watched.delete(row)
  }
}

/** Forgets the heights when the list has another width, and takes the usual height from the rows that are drawn. */
function measureRows() {
  const width = findList()?.clientWidth ?? 0
  if (width === 0 || width === memory.width) return
  const heights = [...watched].filter(([, id]) => isDrawn(id)).map(([row]) => row.getBoundingClientRect().height)
  if (heights.length === 0) return
  memory.width = width
  memory.heights.clear()
  memory.usual.value = heights.reduce((sum, height) => sum + height, 0) / heights.length
}

onMounted(() => {
  watchRows()
  widthObserver = new ResizeObserver(measureRows)
  const list = findList()
  if (list) widthObserver.observe(list)
})
onUpdated(watchRows)
onBeforeUnmount(() => {
  clearTimeout(resume)
  for (const [row, id] of watched) if (isDrawn(id)) rememberHeight(id, row.getBoundingClientRect().height)
  rowsObserver?.disconnect()
  widthObserver?.disconnect()
})
</script>

<template>
  <template v-for="item in items" :key="item.id">
    <DrawnRow v-if="isDrawn(item.id)" :item="item" :draw="slots.default" />
    <li v-else class="min-h-16 overflow-hidden text-sm text-ink-muted" v-bind="attributes?.(item)" :style="holdRoom(item.id)" data-row-not-drawn>{{ label(item) }}</li>
  </template>
</template>
