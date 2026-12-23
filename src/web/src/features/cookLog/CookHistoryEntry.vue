<script setup lang="ts">
import { computed } from 'vue'
import type { CookLogEntryDetail } from '@/api'
import type { RecipeYield } from '@/features/recipe/recipeModel'
import { verdictMarks } from '@/features/recipe/verdictMarks'
import { getTodayDate } from '@/features/planning/weekDates'
import AppAvatar from '@/ui/AppAvatar.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppMenu from '@/ui/AppMenu.vue'
import { describeMadeAmount, formatCookDate, formatDateInWords } from './cookLog'

const props = defineProps<{ entry: CookLogEntryDetail; recipeYield?: RecipeYield; blocked: boolean; readTone: (eaterId: string) => number }>()
const emit = defineEmits<{ edit: []; remove: [] }>()

const made = computed(() => describeMadeAmount(props.recipeYield, props.entry.scale))
const menuName = computed(() => `More for the cook on ${formatDateInWords(props.entry.cookedOn)}`)
</script>

<template>
  <li class="px-5 py-4" data-cook-log-entry :data-entry-id="entry.id">
    <div class="flex items-center gap-2">
      <div class="flex min-w-0 flex-wrap items-baseline gap-x-2">
        <h3 class="text-[1.1875rem]" data-cook-date>{{ formatCookDate(entry.cookedOn, getTodayDate()) }}</h3>
        <span v-if="made" class="text-sm text-ink-muted" data-cook-made>{{ made }}</span>
      </div>
      <span class="ml-auto shrink-0">
        <AppMenu
          :label="menuName"
          :items="[
            { label: 'Edit', icon: 'lucide:pencil', disabled: blocked, data: { 'data-cook-log-edit': '' }, onSelect: () => emit('edit') },
            { label: 'Delete', icon: 'lucide:trash-2', danger: true, disabled: blocked, data: { 'data-cook-log-delete': '' }, onSelect: () => emit('remove') },
          ]"
        >
          <template #trigger><AppIconButton icon="lucide:ellipsis" :label="menuName" data-cook-log-menu /></template>
        </AppMenu>
      </span>
    </div>
    <p v-if="entry.note" class="mt-1 break-words whitespace-pre-line" data-cook-note>{{ entry.note }}</p>
    <ul v-if="entry.verdicts.length > 0" class="mt-1">
      <li v-for="verdict in entry.verdicts" :key="verdict.eaterId" class="flex min-h-8.5 items-center gap-2 text-[0.9375rem]" data-entry-verdict>
        <AppAvatar small class="size-6.5!" :name="verdict.eaterName" :tone="readTone(verdict.eaterId)" />
        <span class="min-w-0 flex-1 break-words">{{ verdict.eaterName }}<span v-if="verdict.note" class="text-ink-muted"> · {{ verdict.note }}</span></span>
        <span class="flex shrink-0 items-center gap-1.5 font-semibold" :class="verdictMarks[verdict.verdict].ink">
          <AppIcon :name="verdictMarks[verdict.verdict].icon" class="size-[1.0625rem]" aria-hidden="true" />{{ verdict.verdict }}
        </span>
      </li>
    </ul>
  </li>
</template>
