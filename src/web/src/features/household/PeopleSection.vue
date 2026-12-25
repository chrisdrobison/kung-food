<script setup lang="ts">
import { computed } from 'vue'
import type { EaterDetail } from '@/api'
import { chooseTone } from '@/features/recipe/verdicts'
import AppAlert from '@/ui/AppAlert.vue'
import AppAvatar from '@/ui/AppAvatar.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { useMediaQuery } from '@/ui/useMediaQuery'
import { describeFoods } from './foodsSummary'
import type { Roster } from './useEaters'

const props = defineProps<{ roster: Roster; expanded: string | null; announcement: string }>()

const emit = defineEmits<{ open: [id: string]; add: [] }>()

const wide = useMediaQuery('(min-width: 40rem)')

const people = computed(() =>
  (props.roster.eaters ?? []).map((eater) => {
    const lines = buildLines(eater)
    return {
      eater,
      lines,
      name: [eater.name, ...lines.map((line) => line.words.charAt(0).toLowerCase() + line.words.slice(1))].join(', '),
      tone: chooseTone(props.roster.eaters ?? [], eater.id),
    }
  }),
)

function buildLines(eater: EaterDetail) {
  const { allergies, avoids } = describeFoods(eater.foods)
  const lines = [
    ...(allergies ? [{ words: allergies, look: 'font-semibold text-tone-bad-ink' }] : []),
    ...(avoids ? [{ words: avoids, look: 'font-semibold text-tone-caution-ink' }] : []),
  ]
  return lines.length > 0 ? lines : [{ words: 'Eats everything', look: 'text-ink-muted' }]
}
</script>

<template>
  <section aria-labelledby="eaters-heading" data-eaters>
    <div class="mb-3 flex items-center gap-1">
      <h2 id="eaters-heading" class="font-heading text-[1.375rem] leading-tight font-bold">Who you cook for</h2>
      <AppInfo label="About who you cook for" data-eaters-about>
        <p>Tell Kung Food who you cook for, so it can warn you about their allergies and suggest meals they like.</p>
        <p>Recipes with foods someone does not eat show a warning, and Suggest meals leaves them out when that person is eating. Note who liked what you cooked, and Suggest meals picks it more often.</p>
      </AppInfo>
      <AppButton
        class="-mr-(--kf-px) ml-auto shrink-0 text-(--kf-link)"
        variant="quiet"
        icon="lucide:plus"
        :label="wide ? 'Add someone' : 'Add'"
        :aria-label="wide ? undefined : 'Add someone'"
        :aria-expanded="expanded === 'add'"
        data-eater-add-open
        data-account-opens="add"
        @click="emit('add')"
      />
    </div>
    <p class="sr-only" role="status" aria-live="polite" data-eaters-announcement>{{ announcement }}</p>

    <div v-if="roster.failure && !roster.eaters" class="space-y-3">
      <AppAlert tone="caution" data-eaters-load-failed>{{ roster.failure }}</AppAlert>
      <AppButton variant="secondary" label="Try again" data-eaters-retry @click="roster.load()" />
    </div>
    <p v-else-if="!roster.eaters" class="py-2 text-ink-muted">Loading…</p>
    <ul v-else class="max-sm:divide-y max-sm:divide-line sm:-mx-2.5 sm:grid sm:grid-cols-[repeat(auto-fill,minmax(max(10.25rem,calc((100%-1.5rem)/3)),1fr))] sm:gap-3">
      <li v-for="{ eater, lines, name, tone } in people" :key="eater.id" class="max-sm:py-1">
        <button
          type="button"
          class="kf-hit flex h-full w-full cursor-pointer items-center gap-3.5 rounded-xl p-2.5 text-left max-sm:-mx-2.5 max-sm:w-[calc(100%+1.25rem)] sm:items-start"
          :class="expanded === `person:${eater.id}` ? 'bg-accent-soft' : 'hover:bg-tint'"
          :aria-label="name"
          :aria-expanded="expanded === `person:${eater.id}`"
          :data-account-opens="`person:${eater.id}`"
          data-eater
          :data-eater-id="eater.id"
          :data-has-login="eater.hasLogin"
          @click="emit('open', eater.id)"
        >
          <AppAvatar large :name="eater.name" :tone="tone" />
          <span class="min-w-0 flex-1 [overflow-wrap:anywhere]">
            <span class="block text-[1.0625rem] font-bold" data-eater-name>{{ eater.name }}</span>
            <span class="block text-[0.9375rem]" data-eater-foods-summary>
              <span v-for="line in lines" :key="line.words" class="block" :class="line.look">{{ line.words }}</span>
            </span>
          </span>
          <AppIcon name="lucide:chevron-right" class="size-5 shrink-0 text-ink-muted sm:hidden" aria-hidden="true" />
        </button>
      </li>
    </ul>
  </section>
</template>
