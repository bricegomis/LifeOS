/**
 * The links between notes (ADR 0046), as the API reads them (`WikiLinks.cs`): `[[id|Titre]]` points to a page, `[[Titre]]`
 * waits for one. Links inside code are plain text.
 */
export interface WikiLink { id: string | null, title: string }

const TOKEN = /\[\[(?:([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})\|)?([^[\]|\n]{1,250})\]\]/gi
const FENCE = /^ {0,3}(`{3,}|~{3,})(.*)$/
const INLINE_CODE = /(?<!`)(`+)(?!`).*?(?<!`)\1(?!`)/g

/** Replaces every link outside code; `change` returns the text to put in place. */
export function replaceLinks(content: string, change: (link: WikiLink, token: string) => string): string {
  if (!content.includes('[[')) return content
  let fence: string | null = null
  return content.split('\n').map(line => {
    const mark = FENCE.exec(line)
    if (fence) {
      if (mark?.[1]!.startsWith(fence) && !mark[2]!.trim()) fence = null
      return line
    }
    if (mark) { fence = mark[1]!; return line }
    if (!line.includes('[[')) return line
    const code = [...line.matchAll(INLINE_CODE)].map(match => [match.index, match.index + match[0].length] as const)
    return line.replace(TOKEN, (token: string, id: string | undefined, title: string, at: number) =>
      !title.trim() || code.some(([from, to]) => at >= from && at < to) ? token : change({ id: id?.toLowerCase() ?? null, title }, token))
  }).join('\n')
}

/** `[[id|Titre]]` for a chosen page, with a title that cannot close the link. */
export function linkTo(id: string, name: string): string {
  return `[[${id}|${name.replaceAll('[', '(').replaceAll(']', ')').replaceAll('|', '/').trim() || 'Sans titre'}]]`
}

export interface TextChange { from: number, to: number, insert: string }

/**
 * What the API changed in the text it just saved: it only rewrites links (`[[Titre]]` found its page). Changing just those
 * keeps the cursor in place; any other difference replaces the whole text.
 */
export function linkChanges(local: string, saved: string): TextChange[] {
  if (local === saved) return []
  const [mine, theirs] = [[...local.matchAll(TOKEN)], [...saved.matchAll(TOKEN)]]
  const around = (text: string) => text.replace(TOKEN, '[[]]')
  if (mine.length !== theirs.length || around(local) !== around(saved)) return [{ from: 0, to: local.length, insert: saved }]
  return mine.flatMap((match, i) => match[0] === theirs[i]![0] ? [] : [{ from: match.index, to: match.index + match[0].length, insert: theirs[i]![0] }])
}
