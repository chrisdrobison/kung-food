<script setup lang="ts">
import { useId } from 'vue'

defineProps<{ title: string; line?: string | null; left: number }>()

const headingId = useId()
</script>

<template>
  <section class="min-w-0" :aria-labelledby="headingId" data-shopping-group :data-group="title">
    <div class="mb-1 flex min-h-11 items-center gap-3">
      <slot name="picture" />
      <div class="min-w-0 flex-1">
        <h2 :id="headingId" class="text-[1.375rem] leading-[1.12] break-words" data-shopping-group-title>{{ title }}</h2>
        <p v-if="line" class="mt-0.5 text-sm text-ink-muted" data-shopping-day>{{ line }}</p>
      </div>
      <span class="shrink-0 text-sm text-ink-muted" data-shopping-left>{{ left }} left</span>
    </div>
    <ul class="divide-y divide-line border-t border-line">
      <slot />
    </ul>
  </section>
</template>
