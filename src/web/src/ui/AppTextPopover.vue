<script setup lang="ts">
import UPopover from '@nuxt/ui/components/Popover.vue'

defineOptions({ inheritAttrs: false })
</script>

<template>
  <UPopover
    :content="{ side: 'bottom', align: 'start', sideOffset: 4, collisionPadding: 8 }"
    :ui="{ content: 'max-w-[min(20rem,calc(100vw-1rem))] p-3 text-ink' }"
  >
    <button
      v-bind="$attrs"
      type="button"
      class="inline cursor-pointer text-left font-semibold text-primary underline decoration-dotted underline-offset-4 print:font-normal print:text-inherit print:no-underline"
    ><slot /></button>
    <template #content>
      <div data-text-popover-content class="space-y-2 text-sm">
        <slot name="content" />
      </div>
    </template>
  </UPopover>
</template>
