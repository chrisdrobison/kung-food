<script setup lang="ts">
import { computed } from 'vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import { useRecipeHistory } from './useRecipeHistory'

const props = defineProps<{ recipeId: string }>()

const { status, failure, title, entries, notice, confirming, working, ask, cancel, restore, retry } = useRecipeHistory(props.recipeId)
const notFound = computed(() => failure.value?.kind === 'notFound')

const when = (savedAt: string) => new Date(savedAt).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' })
</script>

<template>
  <div class="p-4 md:p-6">
    <div class="flex items-start justify-between gap-3">
      <h1 class="text-2xl font-semibold">
        {{ status === 'failed' ? (notFound ? 'Recipe not found' : 'Could not load the history') : title ? `History of ${title}` : 'History' }}
      </h1>
      <AppButton variant="secondary" label="Back to recipe" :to="`/recipes/${recipeId}`" />
    </div>
    <div class="mt-2 h-1 w-12 rounded-full bg-highlight" />

    <p v-if="status === 'loading'" class="mt-4 text-ink-muted">Loading history…</p>

    <p v-else-if="notFound" class="mt-4 text-ink-muted">There is no recipe at this address.</p>

    <div v-else-if="status === 'failed'" class="mt-4 space-y-3 sm:max-w-xl">
      <AppAlert>{{ failure?.message }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>

    <div v-else class="mt-4 space-y-4 sm:max-w-2xl">
      <AppAlert v-if="notice" :tone="notice.tone">{{ notice.message }}</AppAlert>

      <p v-if="entries.length === 0" class="text-ink-muted">
        No versions are kept for this recipe yet. Each save from now on becomes a version here.
      </p>

      <ol v-else class="grid gap-3">
        <li v-for="entry in entries" :key="entry.version" data-version class="rounded-lg border border-line bg-surface p-4">
          <div class="flex flex-wrap items-baseline justify-between gap-x-3">
            <h2 class="text-lg font-semibold">Version {{ entry.version }} <span v-if="entry.current" class="ml-1 text-sm font-normal text-ink-muted">Current</span></h2>
            <p class="text-sm text-ink-muted">
              Saved by <span data-saved-by>{{ entry.savedBy }}</span> on <time :datetime="entry.savedAt">{{ when(entry.savedAt) }}</time>
            </p>
          </div>

          <p v-if="entry.changes === null" class="mt-2 text-ink-muted">The first version that was kept.</p>
          <p v-else-if="entry.changes.status === 'loading'" class="mt-2 text-ink-muted">Loading changes…</p>
          <p v-else-if="entry.changes.status === 'failed'" class="mt-2 text-ink-muted">Could not load what changed.</p>
          <p v-else-if="entry.changes.sentences.length === 0" class="mt-2 text-ink-muted">Nothing changed from the version before.</p>
          <ul v-else class="mt-2 list-disc space-y-1 pl-5" data-changes>
            <li v-for="sentence in entry.changes.sentences" :key="sentence">{{ sentence }}</li>
          </ul>

          <div v-if="!entry.current" class="mt-3">
            <div v-if="confirming === entry.version" role="group" :aria-label="`Restore version ${entry.version}`" class="space-y-3">
              <p>The recipe will match version {{ entry.version }}. The restore is saved as a new version, so nothing is lost.</p>
              <div class="flex flex-wrap gap-2">
                <AppButton :label="`Restore version ${entry.version}`" :loading="working" :disabled="working" @click="restore" />
                <AppButton variant="secondary" label="Cancel" :disabled="working" @click="cancel" />
              </div>
            </div>
            <AppButton v-else variant="secondary" label="Restore this version" :disabled="working" @click="ask(entry.version)" />
          </div>
        </li>
      </ol>
    </div>
  </div>
</template>
