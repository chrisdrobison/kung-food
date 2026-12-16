<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppMenu from '@/ui/AppMenu.vue'
import { useRecipeHistory } from './useRecipeHistory'

const props = defineProps<{ recipeId: string }>()

const { status, failure, title, entries, notice, confirming, working, ask, cancel, restore, retry } = useRecipeHistory(props.recipeId)
const notFound = computed(() => failure.value?.kind === 'notFound')

const when = (savedAt: string) => new Date(savedAt).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' })
</script>

<template>
  <div class="p-4 md:p-6">
    <RouterLink :to="`/recipes/${recipeId}`" class="inline-flex min-h-(--kf-target) items-center gap-1 text-sm text-ink-muted underline" data-back-to-recipe>
      <AppIcon name="lucide:chevron-left" class="size-4" aria-hidden="true" />{{ title || 'Recipe' }}
    </RouterLink>
    <h1 class="text-2xl font-semibold break-words">
      {{ status === 'failed' ? (notFound ? 'Recipe not found' : 'Could not load the history') : title ? `History of ${title}` : 'History' }}
    </h1>

    <p v-if="status === 'loading'" class="mt-4 text-ink-muted">Loading history…</p>

    <div v-else-if="status === 'failed' && !notFound" class="mt-4 space-y-3 sm:max-w-xl">
      <AppAlert>{{ failure?.message }}</AppAlert>
      <AppButton variant="secondary" label="Try again" @click="retry" />
    </div>

    <div v-else-if="status !== 'failed'" class="mt-4 space-y-4">
      <AppAlert v-if="notice" class="sm:max-w-2xl" :tone="notice.tone">{{ notice.message }}</AppAlert>

      <ol v-if="entries.length > 0" class="divide-y divide-line border-y border-line">
        <li v-for="entry in entries" :key="entry.version" data-version class="py-3">
          <div class="flex items-start justify-between gap-3">
            <div class="min-w-0">
              <h2 class="text-lg font-semibold">
                Version {{ entry.version }} <span v-if="entry.current" class="ml-1 text-sm font-normal text-ink-muted">Current</span>
              </h2>
              <p class="text-sm text-ink-muted">
                Saved by <span data-saved-by>{{ entry.savedBy }}</span> on <time :datetime="entry.savedAt">{{ when(entry.savedAt) }}</time>
              </p>
            </div>
            <AppMenu
              v-if="!entry.current"
              :label="`More for version ${entry.version}`"
              :items="[{ label: 'Restore this version', icon: 'lucide:rotate-ccw', disabled: working, data: { 'data-restore-version': '' }, onSelect: () => ask(entry.version) }]"
            />
          </div>

          <p v-if="entry.changes?.status === 'loading'" class="mt-2 text-ink-muted">Loading changes…</p>
          <p v-else-if="entry.changes?.status === 'failed'" class="mt-2 text-ink-muted">Could not load what changed.</p>
          <p v-else-if="entry.changes?.sentences.length === 0" class="mt-2 text-ink-muted">Nothing changed from the version before.</p>
          <ul v-else-if="entry.changes" class="mt-2 list-disc space-y-1 pl-5" data-changes>
            <li v-for="sentence in entry.changes.sentences" :key="sentence">{{ sentence }}</li>
          </ul>

          <div v-if="confirming === entry.version" role="group" :aria-label="`Restore version ${entry.version}`" class="mt-3 space-y-3">
            <p>Version {{ entry.version }} is saved again as a new version, so nothing is lost.</p>
            <div class="flex flex-wrap gap-2">
              <AppButton :label="`Restore version ${entry.version}`" :loading="working" :disabled="working" @click="restore" />
              <AppButton variant="secondary" label="Cancel" :disabled="working" @click="cancel" />
            </div>
          </div>
        </li>
      </ol>
    </div>
  </div>
</template>
