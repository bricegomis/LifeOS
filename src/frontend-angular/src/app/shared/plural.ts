/** The French plural of the app's counters: « s » from two. `plural(1, 'épisode coché')` → « 1 épisode coché ». */
export function plural(count: number, words: string): string {
  return `${count} ${pluralWords(count, words)}`
}

/** The words alone, for a counter drawn apart from its label. */
export function pluralWords(count: number, words: string): string {
  return count > 1 ? words.split(' ').map(word => word.endsWith('s') || word.endsWith('à') ? word : `${word}s`).join(' ') : words
}
