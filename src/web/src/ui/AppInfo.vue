<script setup lang="ts">
import UButton from '@nuxt/ui/components/Button.vue'
import UPopover from '@nuxt/ui/components/Popover.vue'

defineOptions({ inheritAttrs: false })

defineProps<{ label: string; portal?: string }>()
</script>

<template>
  <UPopover
    :portal="portal ?? true"
    :content="{ side: 'bottom', align: 'start', sideOffset: 4, collisionPadding: 8 }"
    :ui="{ content: 'w-80 max-w-[calc(100vw-1rem)] p-3 text-ink' }"
  >
    <UButton
      v-bind="$attrs"
      data-info
      icon="lucide:info"
      :aria-label="label"
      color="neutral"
      variant="ghost"
      size="md"
      :ui="{ leadingIcon: 'size-(--kf-icon)' }"
      class="kf-hit min-h-(--kf-control-sm) min-w-(--kf-control-sm) shrink-0 justify-center text-ink-muted"
    />
    <template #content>
      <div data-info-content class="space-y-2 text-sm">
        <slot />
      </div>
    </template>
  </UPopover>
</template>
