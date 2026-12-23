<script setup lang="ts">
import { computed } from 'vue'
import AppIcon from './AppIcon.vue'
import { getInitials } from './initials'

const props = defineProps<{ name?: string | null; small?: boolean }>()
const initials = computed(() => getInitials(props.name))
</script>

<template>
  <span
    aria-hidden="true"
    class="inline-flex shrink-0 items-center justify-center rounded-full bg-mark font-bold text-mark-ink"
    :class="small ? 'size-5.5 text-[0.625rem]' : 'size-8 text-xs'"
  >
    <template v-if="initials">{{ initials }}</template>
    <AppIcon v-else name="lucide:user-round" class="size-4" />
  </span>
</template>
