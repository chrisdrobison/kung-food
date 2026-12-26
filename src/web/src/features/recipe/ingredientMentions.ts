import {
  cheeseWords,
  cutNameWords,
  cutWords,
  dairyQualifiers,
  dairyWords,
  genericWords,
  gradeWords,
  keptPlurals,
  kindWords,
  otherFoodWords,
  otherPepperWords,
  portionWords,
  preparationWords,
  separatorWords,
  spicePepperWords,
  tablePepperWords,
  unitAndContainerWords,
  varietyWords,
  verbWords,
  vesselWords,
  wholeNames,
  wordsThatNeedCheese,
} from './mentionWords'
import type { Ingredient, IngredientGroup, Step, StepGroup, StepLink } from './recipeModel'

interface Token {
  word: string
  start: number
  end: number
}

interface MentionLine {
  id: string
  groupTitle: string
  /** Each phrase a step can call the line by, as joined words, with how well it names it. */
  phrases: Map<string, number>
}

const tokenPattern = /[\p{L}\p{M}\p{N}]+(?:['’][\p{L}\p{M}\p{N}]+)*/gu

function singularizeWord(word: string): string {
  if (word === 'leaves') return 'leaf'
  if (word === 'halves') return 'half'
  if (word === 'loaves') return 'loaf'
  if (keptPlurals.includes(word)) return word
  if (word.endsWith('ies')) return `${word.slice(0, -3)}y`
  if (word.endsWith('ie')) return `${word.slice(0, -2)}y`
  if (word.endsWith('oes')) return word.slice(0, -2)
  if (/(ch|sh|ss|x)es$/.test(word)) return singularizeWord(word.slice(0, -2))
  // "quiche" and "quiches" must agree, as must "peach" and "peaches".
  if (/(ch|sh)e$/.test(word)) return word.slice(0, -1)
  if (word.endsWith('s') && !/(ss|us|is)$/.test(word)) return word.slice(0, -1)
  return word
}

const normalizeWord = (word: string) => singularizeWord(word.toLowerCase().normalize('NFD').replace(/[\p{M}'’]/gu, ''))

const readTokens = (text: string): Token[] => [...text.matchAll(tokenPattern)].map((match) => ({ word: normalizeWord(match[0]), start: match.index, end: match.index + match[0].length }))

const buildWordSet = (words: readonly string[]) => new Set(words.map(normalizeWord))

const dropped = buildWordSet([...unitAndContainerWords, ...preparationWords])
const cuts = buildWordSet(cutWords)
const separators = buildWordSet(separatorWords)
const varieties = buildWordSet(varietyWords)
const grades = buildWordSet(gradeWords)
const generics = buildWordSet(genericWords)
const portions = buildWordSet(portionWords)
const cheeses = buildWordSet(cheeseWords)
const kinds = new Map(Object.entries(kindWords).map(([kind, foods]) => [kind, buildWordSet(foods)]))
const needingCheese = buildWordSet(wordsThatNeedCheese)
const spicePeppers = buildWordSet(spicePepperWords)
const tablePeppers = buildWordSet(tablePepperWords)
const otherPeppers = buildWordSet(otherPepperWords)
const cutNames = buildWordSet(cutNameWords)
const verbs = buildWordSet(verbWords)
const vessels = buildWordSet(vesselWords)
const otherFoods = buildWordSet(otherFoodWords)
const dairy = buildWordSet(dairyWords)
const qualifiers = buildWordSet(dairyQualifiers)

/** The words of a line's text, split where one food ends and the next begins. */
function splitIntoSegments(text: string): string[][] {
  const cleaned = text
    .replace(/\b(bone|skin)[- ](in|on|less)\b/gi, ' ')
    .replace(/\b(low|reduced|full|non|no)[- ](fat|sodium|sugar|salt)\b|\b(fat|sugar|free)[- ](free|range)\b/gi, ' ')
  return cleaned.split(/[,;:/&()[\]{}]/).flatMap((part) => {
    const segments: string[][] = [[]]
    for (const { word } of readTokens(part)) {
      const current = segments.at(-1)!
      // The number in "juice of 1 orange" does not end the name.
      if (/\p{N}/u.test(word)) {
        if (current.at(-1) !== 'of') segments.push([])
      } else if (separators.has(word)) segments.push([])
      else current.push(word)
    }
    return segments
  })
}

function cleanSegment(words: string[]): string[] {
  const cut = words.findIndex((word) => cuts.has(word))
  return (cut < 0 ? words : words.slice(0, cut)).filter((word) => !dropped.has(word))
}

/** The name a segment gives whose endings count too: of "cloves of garlic", "garlic". */
function findMainName(words: string[]): string[] {
  const of = words.indexOf('of')
  if (of < 0) return cleanSegment(words)
  const after = cleanSegment(words.slice(of + 1).filter((word) => word !== 'of'))
  return after.length > 0 ? after : cleanSegment(words.slice(0, of))
}

/** "cloves of garlic" is also "garlic clove", and as written, but neither counts in part: "clove" alone is not garlic. */
function listTurnedNames(words: string[]): string[][] {
  const of = words.indexOf('of')
  if (of < 0) return []
  const before = cleanSegment(words.slice(0, of))
  const after = cleanSegment(words.slice(of + 1).filter((word) => word !== 'of'))
  return before.length === 0 || after.length === 0 ? [] : [[...after, ...before], [...before, 'of', ...after]]
}

/** The names of a line's text, and apart from them the names like "half and half" that only count in full. */
function listNames(text: string) {
  const findNames = (segments: string[][]) => segments.map(findMainName).filter((name) => name.length > 0 && !(name.length === 1 && name[0] === 'half'))
  // The label of "Sauce: honey, soy sauce" is not a food, but that of "Butter: 2 tbsp" is.
  const unlabelled = splitIntoSegments(text.replace(/[^,;:()[\]{}]*:/g, ','))
  const segments = findNames(unlabelled).length > 0 ? unlabelled : splitIntoSegments(text)
  const names = findNames(segments)
  const words = readTokens(text).map((token) => token.word)
  const joined = words.includes('and') && !/[,;:/&()[\]{}\p{N}]/u.test(text) && words.every((word) => word === 'and' || (!separators.has(word) && !cuts.has(word) && !dropped.has(word)))
  return { names, compounds: [...segments.flatMap(listTurnedNames), ...(joined ? [words] : [])] }
}

/** Where the name starts once the variety words before the food are left off. */
function findCoreStart(name: string[]): number {
  let at = 0
  while (at < name.length - 1 && varieties.has(name[at]!)) at++
  return at
}

const isOnlyVariety = (words: string[]) => words.every((word) => varieties.has(word))

/** The endings of a name a step can use, each with its rank: 3 for the whole name or all but its grade, 2 for a shorter ending, then a name with its last word left off. */
function listPhrases(name: string[]): [string[], number][] {
  const core = findCoreStart(name)
  const last = name.at(-1)!
  const rest = name.slice(0, -1)
  const phrases: [string[], number][] = [[name, 3]]
  for (let at = 1; at < name.length; at++) {
    const ending = name.slice(at)
    if (wholeNames.includes(name.slice(at - 1, at + 1).join(' '))) continue
    if (name.slice(0, at).every((word) => grades.has(word) || (isSpicePepper(name) && tablePeppers.has(word)))) phrases.push([ending, 3])
    else if (at <= core || !ending.every((word) => generics.has(word) || varieties.has(word))) phrases.push([ending, last === 'pepper' && ending.length === 1 ? 1 : 2])
  }
  if (rest.length === 0 || isOnlyVariety(rest)) return phrases
  const addShortened = (rank: number) => {
    for (let at = 0; at <= findCoreStart(rest); at++) {
      const shortened = rest.slice(at)
      if (!shortened.every((word) => generics.has(word) || varieties.has(word) || cutNames.has(word))) phrases.push([shortened, rank])
    }
  }
  if (portions.has(last)) addShortened(1)
  else if (last === 'cheese' ? !needingCheese.has(rest.at(-1)!) : kinds.get(last)?.has(rest.at(-1)!)) addShortened(0)
  return phrases
}

const isSpicePepper = (name: string[]) => name.at(-1) === 'pepper' && name.slice(0, -1).every((word) => spicePeppers.has(word))

/** A name as steps say it: red bell pepper is also "red pepper", "bell peppers" and "peppers". */
function listSpellings(name: string[]): string[][] {
  if (!/^peppers?$/.test(name.at(-1)!) || name.length === 1 || isSpicePepper(name)) return [name]
  const short = name.filter((word) => word !== 'bell')
  return [name, ...(short.length > 1 ? [short] : [])].flatMap((words) => ['pepper', 'peppers'].map((last) => [...words.slice(0, -1), last]))
}

function buildMentionLine(ingredient: Ingredient, groupTitle: string): MentionLine {
  const phrases = new Map<string, number>()
  const addPhrase = (words: string[], rank: number) => {
    const key = words.join(' ')
    phrases.set(key, Math.max(rank, phrases.get(key) ?? 0))
  }
  for (const text of [ingredient.food ?? ingredient.text, ingredient.knownFood?.name ?? '']) {
    const { names, compounds } = listNames(text)
    for (const name of names.flatMap(listSpellings)) for (const [words, rank] of listPhrases(name)) addPhrase(words, rank)
    for (const compound of compounds) addPhrase(compound, 3)
  }
  if (phrases.has('red pepper flake')) addPhrase(['crushed', 'red', 'pepper'], 3)
  if ([...phrases.keys()].some((phrase) => phrase.split(' ').some((word) => cheeses.has(word)))) addPhrase(['cheese'], 2)
  return { id: ingredient.id, groupTitle, phrases }
}

const normalizeTitle = (title: string | null) =>
  (title ?? '')
    .trim()
    .toLowerCase()
    .replace(/:$/, '')
    .trim()
    .replace(/^(to make the|for the|for|the)\s+/, '')

/** Whether only a space or a hyphen lies between the two, so they can be one phrase. */
const areJoined = (text: string, left: Token, right: Token) => /^(\s+|[-‐‑])$/.test(text.slice(left.end, right.start))

/** Whether the words around the mention make it something else than the food on the list. */
function isSomethingElse(text: string, tokens: Token[], first: number, last: number) {
  const next = tokens[last + 1]
  if (next && areJoined(text, tokens[last]!, next) && otherFoods.has(next.word)) return true
  const before = tokens[first - 1]
  if (first === last && verbs.has(tokens[first]!.word) && next && /^(the|together)$/.test(next.word) && areJoined(text, tokens[first]!, next)) return true
  if (first === last && tokens[first]!.word === 'water' && (before?.word === 'salted' || (before?.word === 'of' && vessels.has(tokens[first - 2]?.word ?? '')))) return true
  return dairy.has(tokens[first]!.word) && !!before && areJoined(text, before, tokens[first]!) && qualifiers.has(before.word)
}

/** Whether the words before "pepper" say it is the vegetable when the list has the spice, or the spice when it has the vegetable. */
function isOtherPepper(text: string, tokens: Token[], at: number, isSpice: boolean) {
  const [before, second] = [tokens[at - 1], tokens[at - 2]]
  if (!before) return false
  if (isSpice) return areJoined(text, before, tokens[at]!) && otherPeppers.has(before.word)
  return tablePeppers.has(before.word) || before.word === 'salt' || (before.word === 'and' && second?.word === 'salt')
}

function findStepMentions(step: Step, lines: MentionLine[], stepTitle: string, longest: number): StepLink[] {
  const tokens = readTokens(step.text)
  const fitting = step.links.filter((link) => link.start >= 0 && link.length > 0 && link.start + link.length <= step.text.length)
  const isLinked = (token: Token) => fitting.some((link) => token.start < link.start + link.length && token.end > link.start)
  const found: StepLink[] = []
  for (let first = 0; first < tokens.length; first++) {
    if (isLinked(tokens[first]!)) continue
    let key = tokens[first]!.word
    const runs = [key]
    for (let at = first + 1; at < tokens.length && runs.length < longest && !isLinked(tokens[at]!) && areJoined(step.text, tokens[at - 1]!, tokens[at]!); at++) {
      key = `${key} ${tokens[at]!.word}`
      runs.push(key)
    }
    let length = runs.length
    while (length > 0 && !lines.some((line) => line.phrases.has(runs[length - 1]!))) length--
    if (length === 0) continue
    const last = first + length - 1
    if (isSomethingElse(step.text, tokens, first, last)) continue

    const phrase = runs[length - 1]!
    const isInGroup = (line: MentionLine) => stepTitle !== '' && line.groupTitle === stepTitle
    const rankLine = (line: MentionLine) => line.phrases.get(phrase) ?? -1
    const named = lines.filter((line) => isInGroup(line) && rankLine(line) >= 2)
    const candidates = named.length > 0 ? named : lines
    const best = Math.max(...candidates.map(rankLine))
    if (phrase === 'pepper' && isOtherPepper(step.text, tokens, first, best === 3)) continue
    const tied = candidates.filter((line) => rankLine(line) === best)
    const matches = tied.some(isInGroup) ? tied.filter(isInGroup) : tied
    found.push({ lineIds: matches.map((line) => line.id), start: tokens[first]!.start, length: tokens[last]!.end - tokens[first]!.start, found: true })
    first = last
  }
  return found
}

/** Adds to each step's links the ingredient lines its text names, leaving the links made by hand as they are. */
export function findIngredientMentions(groups: IngredientGroup[], stepGroups: StepGroup[]): StepGroup[] {
  const lines = groups.flatMap((group) => group.ingredients.map((ingredient) => buildMentionLine(ingredient, normalizeTitle(group.title))))
  const longest = Math.max(0, ...lines.flatMap((line) => [...line.phrases.keys()].map((phrase) => phrase.split(' ').length)))
  return stepGroups.map((group) => ({
    ...group,
    steps: group.steps.map((step) => ({
      ...step,
      links: [...step.links, ...findStepMentions(step, lines, normalizeTitle(group.title), longest)].sort((a, b) => a.start - b.start),
    })),
  }))
}
