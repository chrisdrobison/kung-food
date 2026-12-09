<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import RecipeEditor from '@/features/recipe/editor/RecipeEditor.vue'
import { aiReviewOf } from '@/features/recipe/editor/aiReview'
import { draftFromImport } from '@/features/recipe/editor/draftFromImport'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import DiscardImport from './DiscardImport.vue'
import DuplicateNotice from './DuplicateNotice.vue'
import ImportChoice from './ImportChoice.vue'
import ImportPhoto from './ImportPhoto.vue'
import { importPhotoOf, keepPhotoOf } from './importPhoto'
import { duplicateNoticeOf } from './duplicateNotice'
import { startImportOf } from './importSource'
import ImportSourcePanel from './ImportSourcePanel.vue'
import { hostOf, linkable } from './sourceFacts'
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
const photo = computed(() => importPhotoOf(detail.value, householdId.value, searching.value))
const parentLink = computed(() =>
  detail.value?.parentId ? { name: 'import', params: { importId: detail.value.parentId } } : null,
)
const retrying = ref(false)
const retryProblem = ref<string>()

const file = computed(() => detail.value?.kind === 'File')
const pasted = computed(() => detail.value?.kind === 'Text' || file.value)
const scan = computed(() => detail.value?.draft?.method === 'ImageRead')
const fileName = computed(() => detail.value?.fileName ?? '')
const progress = computed(() =>
  file.value
    ? detail.value?.state === 'Fetched'
      ? 'Reading the recipe from the file.'
      : 'Reading the file. A scan or a photo is read by an AI model, which takes longer.'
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
      return `The recipe was read. ${duplicates.value ? `${duplicates.value.title}. ` : ''}${scan.value ? 'Check it against your file, then save it.' : `Review it beside the ${file.value ? "file's text" : pasted.value ? 'text' : 'page'} and save it.`}`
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

const duplicates = computed(() => duplicateNoticeOf(detail.value?.duplicates))

const imported = computed(() =>
  detail.value?.draft
    ? { importId: props.importId, draft: draftFromImport(detail.value.draft, pasted.value, file.value), ai: aiReviewOf(detail.value.draft), keepPhoto: () => keepPhotoOf(detail.value, keepPhoto.value) }
    : null,
)
const deletedWhen = computed(() =>
  detail.value?.recipeDeletedAt
    ? new Date(detail.value.recipeDeletedAt).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' })
    : '',
)
const sourceUrl = computed(() => detail.value?.snapshot?.finalUrl ?? detail.value?.url ?? '')

watch(phase, async () => {
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-page-heading]')?.focus()
})

async function tryAgain() {
  if (!detail.value?.url) return
  retrying.value = true
  retryProblem.value = undefined
  try {
    const started = await startImportOf(detail.value.url)
    await router.push({ name: 'import', params: { importId: started.id } })
  } catch (problem) {
    const reason = failureOf(problem)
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

    <RecipeEditor v-if="phase === 'drafted' && imported" :imported="imported" heading="Review the imported recipe">
      <template v-if="duplicates || detail!.draft!.unsplit || parentLink || photo" #notice>
        <div v-if="parentLink">
          <AppButton variant="quiet" :label="`Back to the other recipes in this ${file ? 'file' : 'text'}`" :to="parentLink" data-back-to-choice />
        </div>
        <ImportPhoto v-if="photo" v-model:keep="keepPhoto" :photo="photo" :host="hostOf(sourceUrl)" />
        <DuplicateNotice v-if="duplicates" :notice="duplicates" />
        <AppAlert v-if="detail!.draft!.unsplit" tone="caution" title="This text could not be split" data-unsplit-notice>
          No Ingredients or Method heading was found, so all of the text is in the first step, as one block. Cut it into
          ingredients and steps by hand, using the {{ file ? 'text taken from the file' : 'pasted text' }} shown with the editor.
        </AppAlert>
      </template>
      <template #aside>
        <ImportSourcePanel
          :draft="detail!.draft!"
          :source-url="sourceUrl"
          :pasted-text="pasted ? (detail!.text ?? '') : undefined"
          :file-name="file ? fileName : undefined"
        />
      </template>
    </RecipeEditor>

    <div v-else class="p-4 md:p-6">
      <template v-if="phase === 'loading'">
        <h1 data-page-heading tabindex="-1" class="text-2xl font-semibold">Opening the import…</h1>
      </template>

      <ImportChoice
        v-else-if="phase === 'choose' && detail"
        :detail="detail"
        @chosen="retry"
        @discarded="router.push({ name: 'import-start' })"
      />

      <template v-else-if="phase === 'progress' || phase === 'timedOut'">
        <h1 data-page-heading tabindex="-1" class="text-2xl font-semibold">Importing a recipe</h1>
        <div class="mt-2 mb-4 h-1 w-12 rounded-full bg-highlight" />
        <div class="space-y-3 sm:max-w-xl">
          <p v-if="phase === 'progress'" data-progress>{{ progress }}</p>
          <AppAlert v-else tone="caution" title="This is taking longer than expected">
            The import may still finish. Check again in a moment.
          </AppAlert>
          <p v-if="file && fileName" class="break-all text-ink-muted">{{ fileName }}</p>
          <p v-else-if="detail?.url" class="break-all text-ink-muted">{{ detail.url }}</p>
          <AppButton v-if="phase === 'timedOut'" variant="secondary" label="Check again" @click="retry" />
        </div>
      </template>

      <template v-else-if="phase === 'failed'">
        <h1 data-page-heading tabindex="-1" class="text-2xl font-semibold">This import did not work</h1>
        <div class="mt-2 mb-4 h-1 w-12 rounded-full bg-highlight" />
        <div class="space-y-3 sm:max-w-xl">
          <AppAlert title="Why it did not work">{{ detail?.failure?.message ?? 'The page could not be imported.' }}</AppAlert>
          <AppAlert v-if="retryProblem" title="The import was not started">{{ retryProblem }}</AppAlert>
          <p v-if="file && fileName" class="break-all text-ink-muted">{{ fileName }}</p>
          <p v-else-if="detail?.url" class="break-all text-ink-muted">{{ detail.url }}</p>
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
            <AppButton label="Try again" :loading="retrying" @click="tryAgain" />
            <AppButton variant="quiet" label="Import another address" to="/recipes/import" />
          </div>
        </div>
      </template>

      <template v-else-if="phase === 'saved'">
        <h1 data-page-heading tabindex="-1" class="text-2xl font-semibold">Already saved</h1>
        <div class="mt-2 mb-4 h-1 w-12 rounded-full bg-highlight" />
        <div class="space-y-3 sm:max-w-xl">
          <p>A recipe was saved from this import.</p>
          <p v-if="file">From the file {{ fileName }}.</p>
          <p v-else-if="pasted">From pasted text.</p>
          <p v-else-if="linkable(sourceUrl)">
            From
            <a :href="sourceUrl" target="_blank" rel="noopener noreferrer" class="underline"
              >{{ hostOf(sourceUrl) }}<span class="sr-only"> (opens in a new tab)</span></a
            >.
          </p>
          <AppButton v-if="detail?.recipeId" label="Open the recipe" :to="`/recipes/${detail.recipeId}`" />
        </div>
      </template>

      <template v-else-if="phase === 'recipeDeleted'">
        <h1 data-page-heading tabindex="-1" class="text-2xl font-semibold">Recipe deleted</h1>
        <div class="mt-2 mb-4 h-1 w-12 rounded-full bg-highlight" />
        <div class="space-y-3 sm:max-w-xl">
          <p data-recipe-deleted>
            The recipe saved from this import was deleted<template v-if="detail?.recipeDeletedAt">
              on <time :datetime="detail.recipeDeletedAt">{{ deletedWhen }}</time></template
            >.
          </p>
          <p v-if="file && fileName" class="break-all text-ink-muted">{{ fileName }}</p>
          <p v-else-if="detail?.url" class="break-all text-ink-muted">{{ detail.url }}</p>
          <AppAlert v-if="retryProblem" title="The import was not started">{{ retryProblem }}</AppAlert>
          <AppButton v-if="file" label="Choose the file again" :to="{ path: '/recipes/import', query: { source: 'file' } }" />
          <AppButton v-else-if="pasted" label="Paste again" :to="{ path: '/recipes/import', query: { source: 'text' } }" />
          <AppButton v-else label="Import again" :loading="retrying" @click="tryAgain" />
        </div>
      </template>

      <template v-else-if="phase === 'discarded'">
        <h1 data-page-heading tabindex="-1" class="text-2xl font-semibold">Import discarded</h1>
        <div class="mt-2 mb-4 h-1 w-12 rounded-full bg-highlight" />
        <div class="space-y-3 sm:max-w-xl">
          <p data-discarded>This import was discarded and its saved copy was removed.</p>
          <AppButton variant="secondary" label="Import a recipe" to="/recipes/import" />
        </div>
      </template>

      <template v-else-if="phase === 'notFound'">
        <h1 data-page-heading tabindex="-1" class="text-2xl font-semibold">Import not found</h1>
        <div class="mt-2 mb-4 h-1 w-12 rounded-full bg-highlight" />
        <p class="text-ink-muted">There is no import at this address.</p>
        <AppButton class="mt-3" variant="secondary" label="Import a recipe" to="/recipes/import" />
      </template>

      <template v-else>
        <h1 data-page-heading tabindex="-1" class="text-2xl font-semibold">
          {{ phase === 'unreachable' ? 'Importing needs a connection' : 'Could not open the import' }}
        </h1>
        <div class="mt-2 mb-4 h-1 w-12 rounded-full bg-highlight" />
        <div class="space-y-3 sm:max-w-xl">
          <AppAlert :tone="phase === 'unreachable' ? 'caution' : 'bad'">
            {{ phase === 'unreachable' ? 'Try again when you are back online.' : failure?.message }}
          </AppAlert>
          <AppButton variant="secondary" label="Try again" @click="retry" />
        </div>
      </template>
    </div>
  </div>
</template>
