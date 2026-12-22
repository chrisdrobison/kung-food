import { inject, nextTick, provide, ref, type InjectionKey } from 'vue'
import type { SortMove } from '@/ui/sortable'
import type { Delta, GroupPlacement, ItemPlacement, Removal } from './moves'
import type { IngredientGroupDraft, LineDraft, PasteSummary, RecipeEditor, StepDraft, StepGroupDraft } from './recipeEditor'

interface Keyed {
  key: string
}

interface Spec<G extends Keyed, T extends Keyed> {
  groups: () => G[]
  items: (group: G) => T[]
  nameOf: (group: G) => string
  groupWord: string
  itemWord: string
  describe: (item: T) => string
  moveItem: (item: T, to: G, index: number) => ItemPlacement<G> | null
  stepItem: (item: T, delta: Delta) => ItemPlacement<G> | null
  moveGroup: (group: G, index: number) => GroupPlacement | null
  stepGroup: (group: G, delta: Delta) => GroupPlacement | null
  removeGroup: (group: G) => Removal<G> | null
}

export interface KindMoves<G, T> {
  stepItem: (item: T, delta: Delta) => void
  dropItem: (move: SortMove) => void
  stepGroup: (group: G, delta: Delta) => void
  dropGroup: (move: SortMove) => void
  removeGroup: (group: G) => void
}

export interface EditorMoves {
  ingredients: KindMoves<IngredientGroupDraft, LineDraft>
  steps: KindMoves<StepGroupDraft, StepDraft>
  /** Says something through the editor's one polite live region. */
  announce: (text: string) => void
  /** Returns false when the text is left to the browser. */
  pasteIngredients: (group: IngredientGroupDraft, line: LineDraft, text: string) => boolean
  undoPaste: () => void
}

const movesKey: InjectionKey<EditorMoves> = Symbol('editor moves')

export const useEditorMoves = () => inject(movesKey)!

export const getMoveDelta = (event: KeyboardEvent): Delta | null => {
  if (!event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return null
  // Alt with the down arrow opens a select's list.
  if (event.target instanceof HTMLSelectElement) return null
  return event.key === 'ArrowUp' ? -1 : event.key === 'ArrowDown' ? 1 : null
}

const formatPlural = (count: number, word: string) => `${count} ${word}${count === 1 ? '' : 's'}`

export const describePaste = ({ lines, groups }: PasteSummary) =>
  `Added ${formatPlural(lines, 'line')}${groups > 0 ? ` in ${formatPlural(groups, 'group')}` : ''}`

const capitaliseFirstLetter = (text: string) => text.charAt(0).toUpperCase() + text.slice(1)

const shortenText = (text: string) => {
  const trimmed = text.trim().replace(/\s+/g, ' ')
  if (trimmed.length <= 30) return trimmed
  const cut = trimmed.slice(0, 30)
  return cut.slice(0, Math.max(cut.lastIndexOf(' '), 12))
}

export function provideEditorMoves(editor: RecipeEditor, root: () => HTMLElement | null) {
  const message = ref('')

  async function announce(text: string) {
    message.value = ''
    await nextTick()
    message.value = text
  }

  function rememberFocus(id: string) {
    const active = document.activeElement
    const onHandle = active instanceof HTMLElement && active.hasAttribute('data-sort-handle')
    const name = active instanceof HTMLElement ? (active.getAttribute('name') ?? '') : ''
    const suffix = name.slice(name.lastIndexOf(']') + 1)
    return async () => {
      await nextTick()
      const row = root()?.querySelector(`[data-sort-id="${id}"]`)
      const field = suffix ? `[name$="${suffix}"]` : '[name]'
      row?.querySelector<HTMLElement>(onHandle ? '[data-sort-handle]' : field)?.focus()
    }
  }

  async function focusName(id: string) {
    await nextTick()
    root()?.querySelector<HTMLElement>(`[data-sort-id="${id}"] [name$=".name"]`)?.focus()
  }

  function createKindMoves<G extends Keyed, T extends Keyed>(spec: Spec<G, T>): KindMoves<G, T> {
    const getGroupLabel = (group: G) => spec.nameOf(group).trim() || `${spec.groupWord} ${spec.groups().indexOf(group) + 1}`
    const findItem = (id: string) => {
      for (const group of spec.groups()) {
        const found = spec.items(group).find((item) => item.key === id)
        if (found) return found
      }
    }
    const announceAtEdge = (name: string, delta: Delta) => announce(`${capitaliseFirstLetter(name)} is already ${delta < 0 ? 'first' : 'last'}.`)

    const announceItemMoved = (item: T, placed: ItemPlacement<G>) =>
      announce(
        `${capitaliseFirstLetter(spec.describe(item))} moved to position ${placed.index + 1} of ${placed.count} in ${getGroupLabel(placed.group)}`,
      )
    const announceGroupMoved = (name: string, placed: GroupPlacement) =>
      announce(`${capitaliseFirstLetter(name)} moved to position ${placed.index + 1} of ${placed.count}`)

    return {
      stepItem(item, delta) {
        const refocus = rememberFocus(item.key)
        const name = spec.describe(item)
        const placed = spec.stepItem(item, delta)
        if (!placed) return void announceAtEdge(name, delta)
        void announceItemMoved(item, placed)
        void refocus()
      },
      dropItem(move) {
        const item = findItem(move.id)
        const to = spec.groups().find((group) => group.key === move.to)
        const placed = item && to ? spec.moveItem(item, to, move.index) : null
        if (item && placed) void announceItemMoved(item, placed)
      },
      stepGroup(group, delta) {
        const refocus = rememberFocus(group.key)
        const name = getGroupLabel(group)
        const placed = spec.stepGroup(group, delta)
        if (!placed) return void announceAtEdge(name, delta)
        void announceGroupMoved(name, placed)
        void refocus()
      },
      dropGroup(move) {
        const group = spec.groups().find((g) => g.key === move.id)
        if (!group) return
        const name = getGroupLabel(group)
        const placed = spec.moveGroup(group, move.index)
        if (placed) void announceGroupMoved(name, placed)
      },
      removeGroup(group) {
        const name = getGroupLabel(group)
        const removal = spec.removeGroup(group)
        if (!removal) return
        const moved = removal.moved === 0 ? '' : ` ${removal.moved} ${spec.itemWord}${removal.moved === 1 ? '' : 's'} moved to ${getGroupLabel(removal.into)}.`
        void announce(`${capitaliseFirstLetter(name)} removed.${moved}`)
        void focusName(removal.into.key)
      },
    }
  }

  const moves: EditorMoves = {
    announce: (text) => void announce(text),
    pasteIngredients(group, line, text) {
      return editor.paste(group, line, text) !== null
    },
    undoPaste() {
      if (!editor.undoPaste()) return
      void announce('Paste undone.')
      void nextTick(() => root()?.querySelector<HTMLElement>('[name^="ingredientGroups"][name$=".text"]')?.focus())
    },
    ingredients: createKindMoves<IngredientGroupDraft, LineDraft>({
      groups: () => editor.draft.ingredientGroups,
      items: (group) => group.lines,
      nameOf: (group) => group.name,
      groupWord: 'ingredient group',
      itemWord: 'line',
      describe: (line) => line.chips.food.trim() || line.text.trim() || 'ingredient',
      moveItem: editor.moveLine,
      stepItem: editor.stepLine,
      moveGroup: editor.moveIngredientGroup,
      stepGroup: editor.stepIngredientGroup,
      removeGroup: editor.removeIngredientGroup,
    }),
    steps: createKindMoves<StepGroupDraft, StepDraft>({
      groups: () => editor.draft.stepGroups,
      items: (group) => group.steps,
      nameOf: (group) => group.name,
      groupWord: 'step group',
      itemWord: 'step',
      describe: (step) => shortenText(step.text) || 'step',
      moveItem: editor.moveStep,
      stepItem: editor.stepStep,
      moveGroup: editor.moveStepGroup,
      stepGroup: editor.stepStepGroup,
      removeGroup: editor.removeStepGroup,
    }),
  }
  provide(movesKey, moves)
  return { message, moves }
}
