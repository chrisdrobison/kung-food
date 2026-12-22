<script setup lang="ts">
import Sortable from 'sortablejs'
import { onBeforeUnmount, onMounted, ref } from 'vue'
import type { SortMove } from './sortable'

const props = withDefaults(defineProps<{ kind: string; listId: string; tag?: 'div' | 'ul' | 'ol' }>(), { tag: 'div' })
const emit = defineEmits<{ move: [move: SortMove] }>()

const root = ref<HTMLElement | null>(null)
let sortable: Sortable | undefined
let reducedMotion: MediaQueryList | undefined
let next: Node | null = null

const getAnimationDuration = () => (reducedMotion?.matches ? 0 : 150)
const syncAnimation = () => sortable?.option('animation', getAnimationDuration())

onMounted(() => {
  const el = root.value
  if (!el) return
  reducedMotion = window.matchMedia?.('(prefers-reduced-motion: reduce)')
  reducedMotion?.addEventListener?.('change', syncAnimation)
  sortable = Sortable.create(el, {
    group: props.kind,
    handle: `[data-sort-handle="${props.kind}"]`,
    draggable: `[data-sort-kind="${props.kind}"]`,
    forceFallback: true,
    fallbackOnBody: true,
    fallbackTolerance: 4,
    emptyInsertThreshold: 16,
    animation: getAnimationDuration(),
    ghostClass: 'kf-sort-ghost',
    fallbackClass: 'kf-sort-drag',
    onStart: (event) => {
      next = event.item.nextSibling
    },
    onEnd: (event) => {
      event.from.insertBefore(event.item, next)
      next = null
      const index = event.newDraggableIndex
      if (index === undefined) return
      if (event.from === event.to && index === event.oldDraggableIndex) return
      emit('move', {
        id: event.item.dataset.sortId ?? '',
        from: event.from.dataset.sortList ?? '',
        to: event.to.dataset.sortList ?? '',
        index,
      })
    },
  })
})

onBeforeUnmount(() => {
  reducedMotion?.removeEventListener?.('change', syncAnimation)
  sortable?.destroy()
})
</script>

<template>
  <component :is="tag" ref="root" :data-sort-list="listId">
    <slot />
  </component>
</template>

<style>
.kf-sort-ghost {
  background-color: var(--kf-sunken);
  outline: 2px dashed var(--kf-line-strong);
  outline-offset: -2px;
}

.kf-sort-ghost > * {
  opacity: 0.4;
}

.kf-sort-drag {
  background-color: var(--kf-surface);
  border-radius: var(--kf-radius);
  box-shadow: 0 0 0 2px var(--kf-primary);
  cursor: grabbing;
}
</style>
