<script setup lang="ts">
import { computed } from 'vue'
import UDropdownMenu from '@nuxt/ui/components/DropdownMenu.vue'
import type { DropdownMenuItem } from '@nuxt/ui'
import AppIconButton from './AppIconButton.vue'
import type { AppIconName } from './icons'

export interface MenuItem {
  label: string
  icon?: AppIconName
  danger?: boolean
  disabled?: boolean
  to?: string
  onSelect?: () => void
}

const props = defineProps<{ label: string; items: MenuItem[]; portal?: string }>()

const entries = computed<DropdownMenuItem[]>(() => {
  const toEntry = (item: MenuItem): DropdownMenuItem => ({
    label: item.label,
    icon: item.icon,
    to: item.to,
    disabled: item.disabled,
    color: item.danger ? 'error' : undefined,
    onSelect: item.onSelect ? () => item.onSelect?.() : undefined,
  })
  const plain = props.items.filter((item) => !item.danger).map(toEntry)
  const danger = props.items.filter((item) => item.danger).map(toEntry)
  return plain.length > 0 && danger.length > 0 ? [...plain, { type: 'separator' }, ...danger] : [...plain, ...danger]
})
</script>

<template>
  <UDropdownMenu
    :items="entries"
    :portal="portal ?? true"
    :content="{ align: 'end', sideOffset: 4, collisionPadding: 8 }"
    :ui="{
      content: 'min-w-44',
      item: 'min-h-8 pointer-coarse:min-h-11 items-center px-2 text-sm pointer-coarse:text-base',
      itemLeadingIcon: 'size-4',
    }"
  >
    <slot name="trigger"><AppIconButton icon="lucide:ellipsis" :label="label" /></slot>
  </UDropdownMenu>
</template>
