<script setup lang="ts">
import { computed } from 'vue'
import type { ImportDraftDetail } from '@/api'
import { formatAiMethodSentence, findDraftGaps, getHost, isLinkable, listPageFacts } from './sourceFacts'

const props = defineProps<{ draft: ImportDraftDetail; sourceUrl: string; pastedText?: string | null; fileName?: string | null; driveFileId?: string | null }>()

const pasted = computed(() => props.pastedText !== undefined)
const file = computed(() => pasted.value && props.fileName !== undefined)
const scan = computed(() => props.draft.method === 'ImageRead')
const host = computed(() => getHost(props.sourceUrl))
const gaps = computed(() => findDraftGaps(props.draft, pasted.value))
const facts = computed(() => listPageFacts(props.draft))
const method = computed(() => formatAiMethodSentence(props.draft))
</script>

<template>
  <section v-if="pasted" aria-labelledby="import-source" class="space-y-3" data-source-panel>
    <h2 id="import-source" class="text-lg font-semibold">{{ scan ? 'The file' : file ? "The file's text" : 'The pasted text' }}</h2>
    <p v-if="file && fileName" class="break-all font-semibold" data-source-file>{{ fileName }}</p>
    <p v-if="file && driveFileId" data-source-drive>From Google Drive</p>
    <p v-if="method" data-source-method>{{ method }}</p>

    <div v-if="gaps.length > 0" data-source-gaps>
      <h3 class="font-semibold">{{ scan ? 'What the file did not give' : 'What the text did not give' }}</h3>
      <ul class="list-disc pl-5">
        <li v-for="gap in gaps" :key="gap">{{ gap }}</li>
      </ul>
    </div>

    <div v-if="draft.notes.length > 0" data-source-notes>
      <h3 class="font-semibold">Notes in the text</h3>
      <ul class="list-disc space-y-1 pl-5">
        <li v-for="note in draft.notes" :key="note">{{ note }}</li>
      </ul>
    </div>

    <div
      v-if="!scan"
      role="region"
      :aria-label="file ? 'The text taken from the file' : 'The text you pasted'"
      tabindex="0"
      class="max-h-96 overflow-auto whitespace-pre-wrap break-words rounded-md bg-sunken p-3 text-sm"
      data-pasted-text
    >{{ pastedText }}</div>
  </section>

  <section v-else aria-labelledby="import-source" class="space-y-3" data-source-panel>
    <h2 id="import-source" class="text-lg font-semibold">The page</h2>
    <p>
      <a v-if="isLinkable(sourceUrl)" :href="sourceUrl" target="_blank" rel="noopener noreferrer" class="inline-flex min-h-(--kf-hit) items-center [overflow-wrap:anywhere] font-semibold underline" data-source-link>
        {{ draft.title || host }}<span class="sr-only"> (opens in a new tab)</span>
      </a>
      <span v-else class="font-semibold">{{ draft.title || host }}</span>
    </p>
    <p v-if="method" data-source-method>{{ method }}</p>
    <p v-if="draft.author" data-source-author>Author: {{ draft.author }}</p>

    <div v-if="gaps.length > 0" data-source-gaps>
      <h3 class="font-semibold">What the page did not give</h3>
      <ul class="list-disc pl-5">
        <li v-for="gap in gaps" :key="gap">{{ gap }}</li>
      </ul>
    </div>

    <div v-if="draft.notes.length > 0" data-source-notes>
      <h3 class="font-semibold">Notes on the page</h3>
      <ul class="list-disc space-y-1 pl-5">
        <li v-for="note in draft.notes" :key="note">{{ note }}</li>
      </ul>
    </div>

    <div v-if="facts.length > 0" data-source-facts>
      <h3 class="font-semibold">Also on the page</h3>
      <dl class="grid grid-cols-[auto_1fr] gap-x-3">
        <template v-for="fact in facts" :key="fact.label">
          <dt class="text-ink-muted">{{ fact.label }}</dt>
          <dd>{{ fact.value }}</dd>
        </template>
      </dl>
    </div>
  </section>
</template>
