<script setup lang="ts">
import type { CookLogVerdictKind } from '@/api'
import AppAvatar from '@/ui/AppAvatar.vue'
import AppIcon from '@/ui/AppIcon.vue'
import { verdictMarks } from './verdictMarks'
import { describeVerdict } from './verdicts'

defineProps<{ name: string; verdict: CookLogVerdictKind; tone: number; large?: boolean }>()
</script>

<template>
  <span class="flex items-center gap-1.5">
    <AppAvatar small :class="large ? 'size-6.5!' : ''" :name="name" :tone="tone" />
    <AppIcon :name="verdictMarks[verdict].icon" class="size-[1.0625rem] shrink-0" :class="verdictMarks[verdict].ink" />
    <span class="sr-only">{{ describeVerdict(name, verdict) }}</span>
  </span>
</template>
