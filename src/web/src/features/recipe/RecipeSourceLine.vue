<script setup lang="ts">
import type { RecipeProvenance } from './recipeModel'

defineProps<{ source: RecipeProvenance | null }>()
</script>

<template>
  <p v-if="source?.kind === 'assistant'" class="break-words text-ink-muted" data-recipe-source data-recipe-source-assistant>
    Saved by an assistant{{ source.tokenName ? ` (token: ${source.tokenName})` : ''
    }}<template v-if="source.link">
      from
      <a :href="source.link.url" target="_blank" rel="noopener noreferrer" class="inline-flex min-h-(--kf-hit) items-center [overflow-wrap:anywhere] underline">{{ source.link.host }}<span class="sr-only"> (opens in a new tab)</span></a></template
    >
  </p>
  <p v-else-if="source?.kind === 'page'" class="text-ink-muted" data-recipe-source>
    Imported from
    <a :href="source.url" target="_blank" rel="noopener noreferrer" class="inline-flex min-h-(--kf-hit) items-center [overflow-wrap:anywhere] underline">{{ source.host }}<span class="sr-only"> (opens in a new tab)</span></a>
  </p>
  <p v-else-if="source?.kind === 'file' && source.driveFileId" class="break-words text-ink-muted" data-recipe-source data-recipe-source-drive>
    Imported from Google Drive: {{ source.fileName }}
    <a :href="`https://drive.google.com/open?id=${encodeURIComponent(source.driveFileId)}`" target="_blank" rel="noopener noreferrer" class="inline-flex min-h-(--kf-hit) items-center underline">Open in Drive<span class="sr-only"> (opens in a new tab)</span></a>
  </p>
</template>
