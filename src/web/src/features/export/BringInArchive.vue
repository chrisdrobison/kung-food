<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppFileInput from '@/ui/AppFileInput.vue'
import type { ArchiveRestore } from './useArchiveRestore'

const props = defineProps<{ archive: ArchiveRestore; blocked: boolean }>()

const chosen = ref<File | null>(null)

const restore = computed(() => props.archive.restore)
const running = computed(() => props.archive.running)
const starting = computed(() => props.archive.starting)
const summary = computed(() => (restore.value?.state === 'Done' ? restore.value.summary : null))
const progress = computed(() => {
  const total = Number(restore.value?.recipesTotal ?? 0)
  return total > 0 ? `${Number(restore.value?.recipesDone ?? 0)} of ${total} recipes looked at` : 'Opening the archive'
})

// Another member may have started a restore since the page was opened.
onMounted(() => {
  if (!running.value && !starting.value) void props.archive.resume()
})

const count = (n: number | string, one: string, many: string) => (Number(n) === 1 ? `1 ${one}` : `${Number(n)} ${many}`)

async function submit() {
  if (!chosen.value) return
  await props.archive.begin(chosen.value)
  if (!props.archive.failure) chosen.value = null
}
</script>

<template>
  <li class="flex min-h-[3.375rem] flex-wrap items-center justify-between gap-2 py-2" data-bring-in-archive-section>
    <span class="min-w-0">
      <span class="block font-semibold">Bring in an archive</span>
      <span v-if="archive.sending" class="block break-all text-ink-muted">{{ archive.sending }} <span role="status">Sending…</span></span>
      <span v-else-if="chosen" class="block break-all text-ink-muted" data-archive-chosen>{{ chosen.name }}</span>
    </span>
    <form class="ml-auto flex items-center gap-2" @submit.prevent="submit">
      <AppFileInput
        v-model="chosen"
        label="Choose a zip"
        accept=".zip,application/zip"
        compact
        in-row
        :disabled="blocked || running || starting"
        data-bring-in-archive
      />
      <AppButton
        v-if="chosen || starting"
        variant="secondary"
        type="submit"
        label="Bring in"
        :disabled="blocked || running || starting"
        :loading="starting"
        data-bring-in-archive-start
      />
    </form>
  </li>
  <li v-if="restore" class="list-none py-2">
    <div v-if="running" class="mt-3" role="status" data-archive-progress>
      <p class="font-semibold">Bringing in {{ restore.fileName ?? 'your archive' }}</p>
      <p class="text-ink-muted">{{ progress }}. You can leave this page.</p>
    </div>

    <AppAlert v-else-if="restore.state === 'Failed'" class="mt-3" data-archive-summary>
      <p class="font-semibold">Nothing was brought in</p>
      <p>{{ restore.failure?.message ?? 'The archive could not be read.' }}</p>
    </AppAlert>

    <AppAlert v-else-if="summary" class="mt-3" tone="good" data-archive-summary>
      <p class="font-semibold">Brought in {{ restore?.fileName ?? 'your archive' }}</p>
      <ul class="mt-1 list-disc pl-5">
        <li data-archive-added>{{ count(summary.added, 'recipe added', 'recipes added') }}</li>
        <li data-archive-already-here>{{ Number(summary.alreadyHere) }} already here</li>
        <li v-if="Number(summary.photosAdded) > 0">{{ count(summary.photosAdded, 'photo added', 'photos added') }}</li>
        <li v-if="summary.cookbooksMade.length">Cookbooks made: {{ summary.cookbooksMade.join(', ') }}</li>
        <li v-if="summary.cookbooksFilled.length">Recipes added to cookbooks: {{ summary.cookbooksFilled.join(', ') }}</li>
      </ul>
      <div v-if="summary.unreadable.length" class="mt-2" data-archive-unreadable>
        <p class="font-semibold">{{ count(summary.unreadable.length, 'file could not be read', 'files could not be read') }}</p>
        <ul class="mt-1 list-disc pl-5">
          <li v-for="item in summary.unreadable" :key="item.file" class="break-all">{{ item.file }}: {{ item.reason }}</li>
        </ul>
      </div>
    </AppAlert>
  </li>
</template>
