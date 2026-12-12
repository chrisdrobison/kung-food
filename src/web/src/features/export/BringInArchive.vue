<script setup lang="ts">
import { computed, ref } from 'vue'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppFileInput from '@/ui/AppFileInput.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { useArchiveRestore } from './useArchiveRestore'

defineProps<{ blocked: boolean }>()

const { restore, failure, starting, running, begin } = useArchiveRestore()
const chosen = ref<File | null>(null)

const summary = computed(() => (restore.value?.state === 'Done' ? restore.value.summary : null))
const progress = computed(() => {
  const total = Number(restore.value?.recipesTotal ?? 0)
  return total > 0 ? `${Number(restore.value?.recipesDone ?? 0)} of ${total} recipes looked at` : 'Opening the archive'
})

const count = (n: number | string, one: string, many: string) => (Number(n) === 1 ? `1 ${one}` : `${Number(n)} ${many}`)

async function submit() {
  if (!chosen.value) return
  await begin(chosen.value)
  if (!failure.value) chosen.value = null
}
</script>

<template>
  <div class="mt-6 border-t border-line pt-4" data-bring-in-archive-section>
    <div class="flex items-center gap-1">
      <h3 class="text-base font-semibold">Bring in an archive</h3>
      <AppInfo label="About bringing in an archive" data-bring-in-archive-about>
        <p>The recipes, photos and cookbooks in a zip made by Download everything are added to this household.</p>
        <p>Nothing here is changed or replaced, and a recipe that is already here is left alone.</p>
        <p>Saved versions in the zip are not brought in.</p>
      </AppInfo>
    </div>
    <p class="text-ink-muted">Adds what is in a zip made by Download everything.</p>
    <form class="mt-3 flex flex-col gap-3" @submit.prevent="submit">
      <AppFileInput
        v-model="chosen"
        label="Archive zip"
        accept=".zip,application/zip"
        :disabled="blocked || running || starting"
        data-bring-in-archive
      />
      <AppButton
        class="self-start"
        variant="secondary"
        type="submit"
        label="Bring in"
        :disabled="blocked || running || starting || !chosen"
        :loading="starting"
        data-bring-in-archive-start
      />
      <p v-if="blocked" class="text-sm text-ink-muted">Bringing in an archive needs a connection.</p>
    </form>

    <AppAlert v-if="failure" class="mt-3" data-archive-problem>{{ failure.message }}</AppAlert>

    <div v-if="restore && running" class="mt-3" role="status" data-archive-progress>
      <p class="font-semibold">Bringing in {{ restore.fileName ?? 'your archive' }}</p>
      <p class="text-ink-muted">{{ progress }}. You can leave this page.</p>
    </div>

    <AppAlert v-else-if="restore?.state === 'Failed'" class="mt-3" data-archive-summary>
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
  </div>
</template>
