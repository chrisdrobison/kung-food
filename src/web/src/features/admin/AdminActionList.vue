<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink, type RouteLocationRaw } from 'vue-router'
import type { AdminActionEntry } from '@/api'
import { buildSentence, nameAdmins, readDeletionDetails } from './adminActivityText'
import { formatDayAndTime } from './adminDateText'

const props = defineProps<{
  entries: AdminActionEntry[]
  /** Where pressing an admin or a target leads: the log filtered by it. */
  buildLink: (filter: { admin?: string; target?: string }) => RouteLocationRaw
}>()

const names = computed(() => nameAdmins(props.entries))
const rows = computed(() => props.entries.map((entry) => ({ entry, sentence: buildSentence(entry), details: readDeletionDetails(entry) })))
</script>

<template>
  <ul class="border-t border-line">
    <li v-for="{ entry, sentence, details } in rows" :key="entry.id" class="flex flex-wrap items-baseline justify-between gap-x-4 border-b border-line py-3" data-action>
      <p class="min-w-0 [overflow-wrap:anywhere]" data-sentence>
        <RouterLink class="kf-hit font-semibold hover:underline" :to="buildLink({ admin: entry.adminAccountId })">{{ names.get(entry.adminAccountId) }}</RouterLink>
        {{ sentence.before }}
        <RouterLink class="kf-hit font-semibold text-primary underline" :to="buildLink({ target: entry.targetId })">{{ sentence.target }}</RouterLink>
        {{ sentence.after }}
        <span v-if="details" class="text-ink-muted">({{ details }})</span>
      </p>
      <time class="text-sm text-ink-muted" :datetime="entry.at">{{ formatDayAndTime(entry.at) }}</time>
    </li>
  </ul>
</template>
