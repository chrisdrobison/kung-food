<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import RecipeEditor from '@/features/recipe/editor/RecipeEditor.vue'
import { getAiReview } from '@/features/recipe/editor/aiReview'
import { draftFromImport } from '@/features/recipe/editor/draftFromImport'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { toFailure } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import DiscardImport from './DiscardImport.vue'
import DuplicateNotice from './DuplicateNotice.vue'
import ImportChoice from './ImportChoice.vue'
import ImportPhoto from './ImportPhoto.vue'
import { getImportPhotoFacts, getKeepPhotoChoice } from './importPhoto'
import { buildDuplicateNotice } from './duplicateNotice'
import { startImportOf } from './importSource'
import ImportSourcePanel from './ImportSourcePanel.vue'
import { getHost, isLinkable } from './sourceFacts'
import RetryWithAi from './RetryWithAi.vue'
import { useImport } from './useImport'

const props = defineProps<{ importId: string }>()

const router = useRouter()
const root = ref<HTMLElement | null>(null)
const { detail, failure, phase, searching, retry } = useImport(props.importId)
const householdId = ref<string | null>(null)
const keepPhoto = ref(true)
onMounted(async () => {
  householdId.value = await useHouseholdStore().resolve().catch(() => null)
})
const photo = computed(() => getImportPhotoFacts(detail.value, householdId.value, searching.value))
const parentLink = computed(() =>
  detail.value?.parentId ? { name: 'import', params: { importId: detail.value.parentId } } : null,
)
const retrying = ref(false)
const retryProblem = ref<string>()
useErrorToast(retryProblem, 'The import was not started')

const file = computed(() => detail.value?.kind === 'File')
const pasted = computed(() => detail.value?.kind === 'Text' || file.value)
const bookmarkable = computed(
  () =>
    !pasted.value &&
    !detail.value?.parentId &&
    ['BadStatus', 'Unreachable', 'TimedOut'].includes(detail.value?.failure?.code ?? ''),
)
const scan = computed(() => detail.value?.draft?.method === 'ImageRead')
const textToRead = computed(() => !['ImageRead', 'PaprikaFile'].includes(detail.value?.draft?.method ?? ''))
const aiReadings = ref(0)
const fileName = computed(() => detail.value?.fileName ?? '')
const progress = computed(() =>
  file.value
    ? detail.value?.state === 'Fetched'
      ? 'Reading the recipe from the file.'
      : 'Reading the file. A scan or photo is read by AI, which takes longer.'
    : pasted.value
    ? 'Reading the recipe from the text.'
    : detail.value?.state === 'Fetched'
      ? 'The page was fetched. Reading the recipe from it.'
      : 'Waiting for the page to be fetched.',
)

const announcement = computed(() => {
  switch (phase.value) {
    case 'progress':
      return `Importing. ${progress.value}`
    case 'timedOut':
      return 'The import is taking longer than expected.'
    case 'failed':
      return 'The import did not work.'
    case 'choose':
      return `The ${file.value ? 'file' : 'text'} holds ${detail.value?.found?.length ?? 'several'} recipes. Choose which to import.`
    case 'discarded':
      return 'This import was discarded.'
    case 'drafted':
      return `${aiReadings.value > 0 ? 'AI read the recipe again.' : 'The recipe was read.'} ${duplicates.value ? `${duplicates.value.title}. ` : ''}${scan.value ? 'Check it against your file, then save it.' : `Review it beside the ${file.value ? "file's text" : pasted.value ? 'text' : 'page'} and save it.`}`
    case 'saved':
      return 'A recipe was already saved from this import.'
    case 'recipeDeleted':
      return 'The recipe saved from this import was deleted.'
    case 'notFound':
      return 'There is no import at this address.'
    case 'unreachable':
      return 'Importing needs a connection.'
    case 'error':
      return 'The import could not be opened.'
    default:
      return ''
  }
})

const duplicates = computed(() => buildDuplicateNotice(detail.value?.duplicates))

const sourceUrl = computed(() => detail.value?.snapshot?.finalUrl ?? detail.value?.url ?? '')
const readFrom = computed(() => {
  if (scan.value) return { text: 'Read from your file by AI.', icon: 'lucide:sparkles' } as const
  if (file.value) return { text: 'Read from your file.', icon: 'lucide:file-up' } as const
  if (pasted.value) return { text: 'Read from your text.', icon: 'lucide:clipboard-paste' } as const
  return isLinkable(sourceUrl.value) ? ({ text: `Read from ${getHost(sourceUrl.value)}.`, icon: 'lucide:link' } as const) : undefined
})

const imported = computed(() =>
  detail.value?.draft
    ? { importId: props.importId, draft: draftFromImport(detail.value.draft, pasted.value, file.value), ai: getAiReview(detail.value.draft), keepPhoto: () => getKeepPhotoChoice(detail.value, keepPhoto.value), from: readFrom.value }
    : null,
)

watch(phase, async () => {
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-page-heading]')?.focus()
})

async function readWithAi() {
  await retry()
  aiReadings.value++
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-page-heading]')?.focus()
}

async function retryImport() {
  if (!detail.value?.url) return
  retrying.value = true
  retryProblem.value = undefined
  try {
    const started = await startImportOf(detail.value.url)
    await router.push({ name: 'import', params: { importId: started.id } })
  } catch (problem) {
    const reason = toFailure(problem)
    retryProblem.value =
      reason.kind === 'unreachable' ? 'Importing needs a connection. Try again when you are back online.' : reason.message
  } finally {
    retrying.value = false
  }
}
</script>

<template>
  <div ref="root">
    <div class="sr-only" role="status" aria-live="polite" aria-atomic="true">{{ announcement }}</div>

    <RecipeEditor v-if="phase === 'drafted' && imported" :key="aiReadings" :imported="imported">
      <template v-if="duplicates || detail!.draft!.unsplit || parentLink || photo || textToRead" #notice>
        <div v-if="parentLink">
          <AppButton variant="quiet" :label="`Back to the other recipes in this ${file ? 'file' : 'text'}`" :to="parentLink" data-back-to-choice />
        </div>
        <ImportPhoto v-if="photo" v-model:keep="keepPhoto" :photo="photo" :of-file="file" />
        <div v-if="textToRead">
          <RetryWithAi :import-id="importId" @read="readWithAi" />
        </div>
        <DuplicateNotice v-if="duplicates" :notice="duplicates" />
        <AppAlert v-if="detail!.draft!.unsplit" tone="caution" title="This text could not be split" data-unsplit-notice>
          No Ingredients or Instructions heading was found, so all the text is in the first step.
        </AppAlert>
      </template>
      <template #aside>
        <ImportSourcePanel
          :draft="detail!.draft!"
          :source-url="sourceUrl"
          :pasted-text="pasted ? (detail!.text ?? '') : undefined"
          :file-name="file ? fileName : undefined"
          :drive-file-id="file ? detail!.driveFileId : undefined"
        />
      </template>
    </RecipeEditor>

    <div v-else class="p-4 md:p-6">
      <template v-if="phase === 'loading'">
        <h1 data-page-heading tabindex="-1" class="text-title font-semibold">Opening the import…</h1>
      </template>

      <ImportChoice
        v-else-if="phase === 'choose' && detail"
        :detail="detail"
        @chosen="retry"
        @discarded="router.push({ name: 'import-start' })"
      />

      <template v-else-if="phase === 'progress' || phase === 'timedOut'">
        <h1 data-page-heading tabindex="-1" class="mb-4 text-title font-semibold">Importing a recipe</h1>
        <div class="space-y-3 sm:max-w-xl">
          <p v-if="phase === 'progress'" data-progress>{{ progress }}</p>
          <AppAlert v-else tone="caution" title="This is taking longer than expected">
            The import may still finish.
          </AppAlert>
          <p v-if="file && fileName" class="break-all text-ink-muted">{{ fileName }}</p>
          <p v-else-if="detail?.url" class="break-all text-ink-muted">{{ detail.url }}</p>
          <AppButton v-if="phase === 'timedOut'" variant="secondary" label="Check again" @click="retry" />
        </div>
      </template>

      <template v-else-if="phase === 'failed'">
        <h1 data-page-heading tabindex="-1" class="mb-4 text-title font-semibold">This import did not work</h1>
        <div class="space-y-3 sm:max-w-xl">
          <AppAlert title="Why it did not work">{{ detail?.failure?.message ?? 'The page could not be imported.' }}</AppAlert>
          <p v-if="file && fileName" class="break-all text-ink-muted">{{ fileName }}</p>
          <p v-else-if="detail?.url" class="break-all text-ink-muted">{{ detail.url }}</p>
          <p v-if="bookmarkable" data-import-bookmark-hint>
            Open the page yourself and use
            <RouterLink to="/recipes/import#bookmark" class="inline-flex min-h-(--kf-hit) items-center underline">the bookmark</RouterLink>.
          </p>
          <div v-if="parentLink" class="flex flex-wrap gap-3">
            <AppButton :label="`Back to the other recipes in this ${file ? 'file' : 'text'}`" :to="parentLink" data-back-to-choice />
          </div>
          <div v-else-if="file" class="flex flex-wrap gap-3">
            <AppButton label="Choose another file" :to="{ path: '/recipes/import', query: { source: 'file' } }" />
            <DiscardImport
              v-if="detail"
              :import-id="detail.id"
              state="Failed"
              kind="File"
              :name="fileName"
              @discarded="router.push({ name: 'import-start' })"
            />
          </div>
          <div v-else-if="pasted" class="flex flex-wrap gap-3">
            <AppButton label="Paste again" :to="{ path: '/recipes/import', query: { source: 'text' } }" />
          </div>
          <div v-else class="flex flex-wrap gap-3">
            <AppButton label="Try again" :loading="retrying" @click="retryImport" />
            <AppButton variant="quiet" label="Import another address" to="/recipes/import" />
          </div>
        </div>
      </template>

      <template v-else-if="phase === 'saved'">
        <h1 data-page-heading tabindex="-1" class="mb-4 text-title font-semibold">Already saved</h1>
        <div class="space-y-3 sm:max-w-xl">
          <p v-if="file">From the file {{ fileName }}.</p>
          <p v-else-if="pasted">From pasted text.</p>
          <p v-else-if="isLinkable(sourceUrl)">
            From
            <a :href="sourceUrl" target="_blank" rel="noopener noreferrer" class="inline-flex min-h-(--kf-hit) items-center [overflow-wrap:anywhere] underline"
              >{{ getHost(sourceUrl) }}<span class="sr-only"> (opens in a new tab)</span></a
            >.
          </p>
          <AppButton v-if="detail?.recipeId" label="Open the recipe" :to="`/recipes/${detail.recipeId}`" />
        </div>
      </template>

      <template v-else-if="phase === 'recipeDeleted'">
        <h1 data-page-heading data-recipe-deleted tabindex="-1" class="mb-4 text-title font-semibold">Recipe deleted</h1>
        <div class="space-y-3 sm:max-w-xl">
          <p v-if="file && fileName" class="break-all text-ink-muted">{{ fileName }}</p>
          <p v-else-if="detail?.url" class="break-all text-ink-muted">{{ detail.url }}</p>
          <AppButton v-if="file" label="Choose the file again" :to="{ path: '/recipes/import', query: { source: 'file' } }" />
          <AppButton v-else-if="pasted" label="Paste again" :to="{ path: '/recipes/import', query: { source: 'text' } }" />
          <AppButton v-else label="Import again" :loading="retrying" @click="retryImport" />
        </div>
      </template>

      <template v-else-if="phase === 'discarded'">
        <h1 data-page-heading data-discarded tabindex="-1" class="mb-4 text-title font-semibold">Import discarded</h1>
        <div class="space-y-3 sm:max-w-xl">
          <AppButton variant="secondary" label="Import a recipe" to="/recipes/import" />
        </div>
      </template>

      <template v-else-if="phase === 'notFound'">
        <h1 data-page-heading tabindex="-1" class="mb-4 text-title font-semibold">Import not found</h1>
        <AppButton variant="secondary" label="Import a recipe" to="/recipes/import" />
      </template>

      <template v-else>
        <h1 data-page-heading tabindex="-1" class="mb-4 text-title font-semibold">
          {{ phase === 'unreachable' ? 'Importing needs a connection' : 'Could not open the import' }}
        </h1>
        <div class="space-y-3 sm:max-w-xl">
          <AppAlert v-if="phase !== 'unreachable'" tone="bad">{{ failure?.message }}</AppAlert>
          <AppButton variant="secondary" label="Try again" @click="retry" />
        </div>
      </template>
    </div>
  </div>
</template>
