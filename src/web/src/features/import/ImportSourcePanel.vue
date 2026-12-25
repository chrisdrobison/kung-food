<script setup lang="ts">
import { computed } from 'vue'
import type { ImportDraftDetail } from '@/api'
import AppIcon from '@/ui/AppIcon.vue'
import ImportSourcePictures from './ImportSourcePictures.vue'
import { markTextSegments, markWrittenLines } from './markedSource'
import { formatAiMethodSentence, formatUnsaidHeading, getHost, getSourceKind, isLinkable, listLeftovers, listUnsaid, } from './sourceFacts'

/** What a draft was read from, with the lines still to check highlighted. Its holder gives it the heading. */
const props = withDefaults(
  defineProps<{ draft: ImportDraftDetail; importId: string; pictures?: number; sourceUrl: string; pastedText?: string | null; fileName?: string | null; driveFileId?: string | null; toCheck?: string[] }>(),
  { pictures: 0, pastedText: undefined, fileName: undefined, driveFileId: undefined, toCheck: () => [] },
)

const kind = computed(() => getSourceKind(props.draft, props.pastedText !== undefined, props.fileName !== undefined, props.pictures))
const page = computed(() => kind.value === 'page')
const host = computed(() => getHost(props.sourceUrl))
const unsaid = computed(() => listUnsaid(props.draft))
const leftovers = computed(() => listLeftovers(props.draft))
const method = computed(() => formatAiMethodSentence(props.draft))
const segments = computed(() => markTextSegments(props.pastedText ?? '', props.toCheck))
const written = computed(() => {
  const marked = markWrittenLines(
    props.draft.ingredientGroups.flatMap((group) => group.lines.map((line) => line.text)),
    props.toCheck,
  )
  let at = 0
  return props.draft.ingredientGroups.map((group) => ({
    name: group.name,
    lines: group.lines.map((line) => ({ text: line.text, marked: marked[at++] })),
  }))
})
</script>

<template>
  <div class="space-y-[1.375rem] [overflow-wrap:anywhere]">
    <ImportSourcePictures v-if="pictures > 0" :import-id="importId" :count="pictures" />
    <div v-if="page">
      <p class="text-lg font-semibold">{{ host }}</p>
      <p v-if="isLinkable(sourceUrl)" class="my-3">
        <a :href="sourceUrl" target="_blank" rel="noopener noreferrer" class="inline-flex min-h-(--kf-hit) items-center gap-2 py-1 text-[0.9375rem] font-semibold text-primary underline" data-source-link>
          Open the page<AppIcon name="lucide:arrow-up-right" class="size-4" aria-hidden="true" /><span class="sr-only"> (opens in a new tab)</span>
        </a>
      </p>
      <p v-if="draft.author" data-source-author>By {{ draft.author }}</p>
    </div>
    <div v-else-if="fileName || driveFileId">
      <p v-if="fileName" class="font-semibold" data-source-file>{{ fileName }}</p>
      <p v-if="driveFileId" data-source-drive>From Google Drive</p>
    </div>
    <p v-if="method" data-source-method>{{ method }}</p>

    <div v-if="unsaid.length > 0" data-source-gaps>
      <h3 class="font-sans text-sm font-semibold">{{ formatUnsaidHeading(draft.method, kind) }}</h3>
      <ul>
        <li v-for="item in unsaid" :key="item">{{ item }}</li>
      </ul>
    </div>

    <div v-if="page && written.some((group) => group.lines.length > 0)" data-source-written>
      <h3 class="mb-1.5 font-sans text-sm font-semibold">Ingredients, as written</h3>
      <div v-for="(group, index) in written" :key="index" class="not-first:mt-3">
        <h4 v-if="group.name" class="font-sans font-semibold">{{ group.name }}</h4>
        <ul class="leading-7">
          <li v-for="(line, at) in group.lines" :key="at">
            <template v-if="line.marked"><mark class="-ml-1 rounded bg-tone-caution box-decoration-clone px-1 py-0.5 text-tone-caution-ink">{{ line.text }}</mark><span class="sr-only"> (to check)</span></template>
            <template v-else>{{ line.text }}</template>
          </li>
        </ul>
      </div>
    </div>

    <div
      v-if="kind === 'text' || kind === 'fileText'"
      role="region"
      :aria-label="kind === 'fileText' ? 'The text taken from the file' : 'The text you pasted'"
      tabindex="0"
      class="rounded-md bg-sunken p-3 text-sm break-words whitespace-pre-wrap"
      data-pasted-text
    ><template v-for="(segment, index) in segments" :key="index"><mark v-if="segment.marked" class="rounded-sm bg-tone-caution text-tone-caution-ink">{{ segment.text }}</mark><template v-else>{{ segment.text }}</template></template></div>

    <div v-if="leftovers.length > 0" data-source-facts>
      <h3 class="font-sans text-sm font-semibold">{{ page ? 'Also on the page' : 'Also in the file' }}</h3>
      <dl class="grid grid-cols-[auto_1fr] gap-x-3">
        <template v-for="fact in leftovers" :key="fact.label">
          <dt class="text-ink-muted">{{ fact.label }}</dt>
          <dd>{{ fact.value }}</dd>
        </template>
      </dl>
    </div>
  </div>
</template>
