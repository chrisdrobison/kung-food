<script setup lang="ts">
import AppIcon from '@/ui/AppIcon.vue'

defineProps<{
  /** What a held recipe would add, or what is still to put on the list. */
  line: string | null
  count: number
}>()
</script>

<template>
  <div class="flex items-center gap-3" data-plan-list>
    <AppIcon name="lucide:shopping-cart" class="size-5 shrink-0" aria-hidden="true" />
    <div class="flex min-w-0 flex-1 flex-wrap items-baseline gap-x-3">
      <span class="font-semibold">Shopping</span>
      <span class="text-sm text-ink-muted" data-plan-list-line>{{ line }}</span>
    </div>
    <span class="font-heading text-[1.625rem] leading-none font-extrabold tabular-nums" data-plan-list-count>{{ count }}</span>
  </div>
</template>
