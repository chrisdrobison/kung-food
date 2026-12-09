<script setup lang="ts">
import { computed } from 'vue'
import AppIcon from './AppIcon.vue'
import { initialsOf } from './initials'

const props = defineProps<{ name?: string | null }>()
const initials = computed(() => initialsOf(props.name))
</script>

<template>
  <span
    aria-hidden="true"
    class="inline-flex size-7 shrink-0 items-center justify-center rounded-full bg-primary text-xs font-semibold text-inverted"
  >
    <template v-if="initials">{{ initials }}</template>
    <AppIcon v-else name="lucide:user-round" class="size-4" />
  </span>
</template>
