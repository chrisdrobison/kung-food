<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
import AppDragHandle from '@/ui/AppDragHandle.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu, { type MenuItem } from '@/ui/AppMenu.vue'
import { useMediaQuery } from '@/ui/useMediaQuery'

defineProps<{
  removeLabel: string
  canUp: boolean
  canDown: boolean
  menuLabel?: string
  menu?: MenuItem[]
  /** Present for an item that can be dragged. */
  grip?: { kind: string; label: string }
}>()

defineEmits<{ up: []; down: []; remove: []; done: [] }>()

const coarse = useMediaQuery('(pointer: coarse)')
</script>

<template>
  <div data-open-item class="-mx-3 rounded-xl bg-tint px-3 pt-2.5 pb-1" @keydown.esc.prevent="$emit('done')">
    <slot />
    <div class="mt-1 flex items-center gap-1 pointer-coarse:gap-2">
      <AppDragHandle v-if="coarse && grip" :kind="grip.kind" :aria-label="grip.label" />
      <AppIconButton icon="lucide:arrow-up" label="Move up" data-move="up" class="disabled:opacity-35" :disabled="!canUp" @click="$emit('up')" />
      <AppIconButton icon="lucide:arrow-down" label="Move down" data-move="down" class="disabled:opacity-35" :disabled="!canDown" @click="$emit('down')" />
      <AppIconButton icon="lucide:trash-2" :label="removeLabel" @click="$emit('remove')" />
      <AppMenu v-if="menu && menu.length > 0" :label="menuLabel!" :items="menu" />
      <AppButton class="ml-auto text-primary" variant="quiet" label="Done" @click="$emit('done')" />
    </div>
  </div>
</template>
