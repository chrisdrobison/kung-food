<script setup lang="ts">
import USlideover from '@nuxt/ui/components/Slideover.vue'

const open = defineModel<boolean>('open', { default: false })

defineProps<{ title: string; portal?: string }>()
</script>

<template>
  <USlideover
    v-model:open="open"
    :title="title"
    side="bottom"
    :portal="portal ?? true"
    :ui="{ content: 'mx-auto max-w-xl rounded-t-lg', close: 'kf-hit absolute! min-h-(--kf-control-sm) min-w-(--kf-control-sm)' }"
  >
    <template #body>
      <slot />
    </template>
  </USlideover>
</template>
