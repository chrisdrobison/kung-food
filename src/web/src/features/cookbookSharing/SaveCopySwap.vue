<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'

/**
 * Holds a control that saves a copy and the one that opens it, which takes its place: a press that comes at once after a save is
 * ignored, and focus stays on the control.
 */
const props = defineProps<{ copyId: string | null; saving: boolean; save: () => Promise<unknown> }>()
defineSlots<{ default: (props: { press: () => void }) => unknown }>()

const root = ref<HTMLElement | null>(null)

// The second press of a double tap would open the copy.
let pressed = false
let ignoreUntil = 0
watch(
  () => props.copyId,
  (now, before) => pressed && now && !before && (ignoreUntil = Date.now() + 600),
)

function ignoreEarlyPress(event: MouseEvent) {
  if (props.copyId && Date.now() < ignoreUntil) event.preventDefault()
}

async function saveAndKeepFocus() {
  if (props.saving) return
  pressed = true
  const focused = !!root.value?.contains(document.activeElement)
  await props.save()
  await nextTick()
  const active = document.activeElement
  // The control is off while it saves, and another takes its place: both would drop the focus, to the page or to the panel around it.
  if (focused && root.value && (!active || active.contains(root.value) || root.value.contains(active))) root.value.querySelector<HTMLElement>('a, button')?.focus()
}
</script>

<template>
  <span ref="root" class="inline-flex" @click.capture="ignoreEarlyPress">
    <slot :press="saveAndKeepFocus" />
  </span>
</template>
