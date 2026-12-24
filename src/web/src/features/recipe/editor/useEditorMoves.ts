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
}

const movesKey: InjectionKey<EditorMoves> = Symbol('editor moves')

export const useEditorMoves = () => inject(movesKey)!

export const getMoveDelta = (event: KeyboardEvent): Delta | null => {
  if (!event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return null
  // Alt with the down arrow opens a select's list.
  if (event.target instanceof HTMLSelectElement) return null
  return event.key === 'ArrowUp' ? -1 : event.key === 'ArrowDown' ? 1 : null
}

export const formatPlural = (count: number, word: string) => `${count} ${word}${count === 1 ? '' : 's'}`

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
    const element = active instanceof HTMLElement ? active : null
    const move = element?.dataset.move
    const name = element?.getAttribute('name') ?? ''
    const suffix = name.slice(name.lastIndexOf(']') + 1)
    return async () => {
      await nextTick()
      const row = root()?.querySelector(`[data-sort-id="${id}"]`)
      const find = (selector: string) => row?.querySelector<HTMLButtonElement>(selector)
      if (move) {
        const same = find(`[data-move="${move}"]`)
        const target = same && !same.disabled ? same : find(`[data-move="${move === 'up' ? 'down' : 'up'}"]`)
        return target?.focus()
      }
      const selector = element?.hasAttribute('data-sort-handle') ? '[data-sort-handle]' : element?.hasAttribute('data-row') ? '[data-row]' : suffix ? `[name$="${suffix}"]` : '[name]'
      find(selector)?.focus()
    }
  }

  async function focusFirstRow(id: string) {
    await nextTick()
    const group = root()?.querySelector(`[data-sort-id="${id}"]`)
    const row = group?.querySelector<HTMLElement>('[data-row]')
    ;(row ?? group?.closest('[data-editor-list]')?.querySelector<HTMLElement>('[data-add]'))?.focus()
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
        const moved = removal.moved === 0 ? '' : ` ${formatPlural(removal.moved, spec.itemWord)} moved to ${getGroupLabel(removal.into!)}.`
        void announce(`${capitaliseFirstLetter(name)} removed.${moved}`)
        void focusFirstRow((removal.into ?? spec.groups()[0]!).key)
      },
    }
  }

  const moves: EditorMoves = {
    announce: (text) => void announce(text),
    pasteIngredients(group, line, text) {
      const added = editor.paste(group, line, text)
      if (added) void announce(describePaste(added))
      return added !== null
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
  return { message, moves, announce: moves.announce }
}
