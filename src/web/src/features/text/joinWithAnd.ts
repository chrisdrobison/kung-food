/** Joins words as a sentence lists them: "a", "a and b", "a, b and c". */
export const joinWithAnd = (words: readonly string[]) => (words.length < 2 ? words.join('') : `${words.slice(0, -1).join(', ')} and ${words.at(-1)}`)
