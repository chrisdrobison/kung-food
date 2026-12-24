<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import type { DrivePickerSettings, ImportDetail } from '@/api'
import AppIcon from '@/ui/AppIcon.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useMediaQuery } from '@/ui/useMediaQuery'
import ImportBookmark from './ImportBookmark.vue'
import ImportBox from './ImportBox.vue'
import ImportChoicePanel from './ImportChoicePanel.vue'
import ImportQueue from './ImportQueue.vue'
import { describeStartFailure, loadDriveSettings } from './importSource'
import { parseSharedImport } from './sharedImport'

const readSingleQueryValue = (value: unknown) => (typeof value === 'string' ? value : undefined)
const router = useRouter()
const route = useRoute()
const toast = useAppToast()
const panel = ref<InstanceType<typeof ImportChoicePanel> | null>(null)
const heading = ref<HTMLElement | null>(null)
const box = ref<InstanceType<typeof ImportBox> | null>(null)
const queue = ref<InstanceType<typeof ImportQueue> | null>(null)
const drive = ref<DrivePickerSettings | null>(null)
const coarse = useMediaQuery('(pointer: coarse)')
const wide = useMediaQuery('(min-width: 48rem)')

const text = ref('')
const file = ref<File | null>(null)
const shared = ref<{ address: string; words: string } | null>(null)
const arrived = parseSharedImport({
  title: readSingleQueryValue(route.query.title),
  text: readSingleQueryValue(route.query.text),
  url: readSingleQueryValue(route.query.url),
})
if (arrived?.source === 'url') {
  text.value = arrived.url
  shared.value = { address: arrived.url, words: arrived.text }
} else if (arrived) text.value = arrived.text
if (['title', 'text', 'url'].some((key) => key in route.query)) void router.replace({ name: 'import-start', query: {} })

const choosing = computed(() => readSingleQueryValue(route.query.choose))
const bookmarkOpen = ref(route.hash === '#bookmark')
const focusHeadingOnClose = ref(false)
const mayFill = computed(() => !coarse.value && !choosing.value && !bookmarkOpen.value && !file.value && text.value.trim() === '')

watch(
  () => route.hash,
  (hash) => {
    if (hash === '#bookmark') bookmarkOpen.value = true
  },
)
watch(
  choosing,
  (id) => {
    if (!id) return
    // A panel that no row opened has nothing to give focus back to.
    focusHeadingOnClose.value = !document.activeElement?.closest('[data-import-item]')
    bookmarkOpen.value = false
  },
  { immediate: true },
)
watch(bookmarkOpen, (open) => {
  if (open && choosing.value) closeChoice()
  else if (!open && route.hash === '#bookmark') void router.replace({ name: 'import-start', query: route.query })
})

const closeChoice = () => router.replace({ name: 'import-start', query: {} })
const choose = (importId: string) => router.replace({ name: 'import-start', query: { choose: importId } })

function focusHeading() {
  heading.value?.focus()
}

/** Focuses the heading if focus is lost or still on a discarded import's row, and leaves anything the member has moved to. */
async function restoreLostFocus(discardedId?: string) {
  await nextTick()
  const active = document.activeElement
  const onDiscarded = !!discardedId && !!active?.closest(`[data-import-item][data-import-id="${discardedId}"]`)
  if (!active || active === document.body || onDiscarded) focusHeading()
}

const describeStarted = (count: number) => (count === 1 ? '1 recipe started.' : `${count} recipes started.`)

let left = false
onBeforeUnmount(() => (left = true))

/** Acts on what asking for recipes came to, whether or not the panel that asked is still there. */
async function followChoice(importId: string, request: Promise<ImportDetail[]>) {
  const asking = panel.value
  let made: ImportDetail[]
  try {
    made = await request
  } catch (error) {
    // A panel still there tells of it itself.
    if (left || panel.value !== asking) toast.fail(describeStartFailure(error), 'The recipes were not started')
    return
  }
  if (!left && choosing.value === importId) {
    if (made.length === 1) await router.replace({ name: 'import', params: { importId: made[0]!.id } })
    else await closeChoiceAfterGetting(made.length)
    return
  }
  toast.say(describeStarted(made.length))
  await queue.value?.refresh()
}

async function closeChoiceAfterGetting(count: number) {
  focusHeadingOnClose.value = true
  toast.say(describeStarted(count))
  await closeChoice()
  await queue.value?.refresh()
  await restoreLostFocus()
}

function followDiscard(importId: string) {
  if (importId === choosing.value) void closeChoice()
  else void panel.value?.reload()
}

const keepFileOnPage = (event: DragEvent) => {
  if (event.dataTransfer?.types.includes('Files')) event.preventDefault()
}

onMounted(async () => {
  if (route.query.source === 'url' || route.query.source === 'text') void box.value?.focusField()
  drive.value = await loadDriveSettings()
})
</script>

<template>
  <div class="min-h-full px-4 py-6 md:px-10 md:py-9" @dragover="keepFileOnPage" @drop="keepFileOnPage">
    <div class="max-w-[50rem]">
      <div class="mb-4 flex flex-wrap items-center justify-between gap-x-5 gap-y-2.5 lg:mb-5">
        <div class="flex flex-wrap items-center gap-1">
          <h1 ref="heading" data-page-heading tabindex="-1" class="text-[2.125rem] lg:text-[2.875rem]">Bring in a recipe</h1>
          <AppInfo label="About bringing in a recipe" data-import-about>
            <p>Nothing is saved until you have checked it.</p>
            <p data-import-formats>
              Choose a PDF, a Word .docx file or a photo, up to 10 MB, or recipes exported from the Paprika app (.paprikarecipes), up to 50 MB.
            </p>
            <p data-import-headings>Put a line that says Ingredients above the ingredients and one that says Instructions above the steps, so Kung Food can tell them apart.</p>
            <p v-if="drive">Google Drive reads only the files you pick.</p>
          </AppInfo>
        </div>
        <RouterLink v-if="wide" to="/recipes/new" class="inline-flex min-h-(--kf-hit) items-center gap-2 font-semibold text-primary hover:underline">
          <AppIcon name="lucide:pencil" class="size-(--kf-icon)" aria-hidden="true" />
          Write it yourself
        </RouterLink>
      </div>

      <ImportBox
        ref="box"
        v-model:text="text"
        v-model:file="file"
        :drive="drive"
        :shared="shared"
        :secondary="!!choosing"
        @drive-file-started="queue?.refresh()"
      />
      <ImportQueue
        ref="queue"
        :may-fill="mayFill"
        @choose="choose"
        @paste="box?.prepareForPasting()"
        @choose-another="box?.openFilePicker()"
        @discarded="followDiscard"
        @refreshed="restoreLostFocus"
      />

      <div class="mt-7 flex flex-col items-start gap-3 lg:mt-9">
        <RouterLink v-if="!wide" to="/recipes/new" class="inline-flex min-h-(--kf-hit) items-center gap-2 font-semibold text-primary">
          <AppIcon name="lucide:pencil" class="size-(--kf-icon)" aria-hidden="true" />
          Write it yourself
        </RouterLink>
        <ImportBookmark v-model:open="bookmarkOpen" />
      </div>
    </div>

    <ImportChoicePanel
      v-if="choosing"
      ref="panel"
      :key="choosing"
      :import-id="choosing"
      :focus-after-close="() => (focusHeadingOnClose ? heading : null)"
      @close="closeChoice"
      @asked="(request) => followChoice(choosing!, request)"
      @open="(importId) => router.replace({ name: 'import', params: { importId } })"
    />
  </div>
</template>
