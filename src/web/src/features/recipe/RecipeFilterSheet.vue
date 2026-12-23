<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import AppToggleChip from '@/ui/AppToggleChip.vue'
import RenameTag from './RenameTag.vue'
import { buildTagKey, type TagCount } from './tags'

defineProps<{
  cookbooks: ReadonlyArray<{ id: string; name: string }>
  cookbooksOffline: boolean
  tags: readonly TagCount[]
  selectedTags: readonly string[]
  cookbookId: string | null
  renameNotice: string
}>()

const emit = defineEmits<{ toggleTag: [label: string]; chooseCookbook: [id: string]; renamed: [from: string, to: TagCount] }>()

const open = defineModel<boolean>('open', { default: false })
</script>

<template>
  <AppSidePanel v-model:open="open" title="Filter" beside data-filter-sheet>
    <div class="space-y-5 pb-2">
      <section class="space-y-2" aria-labelledby="filter-cookbooks" data-cookbook-filter>
        <p id="filter-cookbooks" class="text-sm font-medium">Cookbooks</p>
        <p v-if="cookbooksOffline" class="text-sm text-ink-muted" data-cookbook-offline>Cookbooks need a connection.</p>
        <div v-else-if="cookbooks.length > 0" class="flex flex-wrap gap-2 pointer-coarse:gap-3">
          <AppToggleChip
            v-for="cookbook in cookbooks"
            :key="cookbook.id"
            icon="lucide:book"
            :label="cookbook.name"
            :pressed="cookbookId === cookbook.id"
            data-cookbook-toggle
            @toggle="emit('chooseCookbook', cookbook.id)"
          />
        </div>
        <AppButton variant="quiet" label="Edit cookbooks" to="/cookbooks" />
      </section>
      <section v-if="tags.length > 0" class="space-y-2" aria-labelledby="filter-tags" data-tag-filter>
        <p id="filter-tags" class="text-sm font-medium">Tags</p>
        <div class="flex flex-wrap gap-2 pointer-coarse:gap-3">
          <AppToggleChip
            v-for="tag in tags"
            :key="tag.label"
            icon="lucide:hash"
            :label="tag.label"
            :count="tag.count"
            :pressed="selectedTags.some((chosen) => buildTagKey(chosen) === buildTagKey(tag.label))"
            data-tag-toggle
            @toggle="emit('toggleTag', tag.label)"
          />
        </div>
        <RenameTag :tags="tags" @renamed="(from, now) => emit('renamed', from, now)" />
        <p role="status" class="text-sm text-ink-muted" data-tag-rename-notice>{{ renameNotice }}</p>
      </section>
    </div>
  </AppSidePanel>
</template>
