/** Text operations of the Markdown editor (ADR 0046): pure functions on a text and a selection. */

export interface TextEdit { from: number, to: number, insert: string, selectFrom: number, selectTo: number }

/** Ticks or unticks the checkbox written on a line (counted from 0); the text is unchanged when that line has none. */
export function toggleTask(content: string, line: number): string {
  const lines = content.split('\n')
  const match = /^(\s*(?:>\s*)*(?:[-*+]|\d+[.)])\s+\[)([ xX])(\].*)$/.exec(lines[line] ?? '')
  if (!match) return content
  lines[line] = match[1]! + (match[2] === ' ' ? 'x' : ' ') + match[3]!
  return lines.join('\n')
}

export type Tool = 'heading' | 'bold' | 'list' | 'task' | 'quote' | 'code' | 'table' | 'details'

const TABLE = '| Colonne | Colonne |\n| --- | --- |\n|  |  |'

/** What a toolbar button does to the text around the selection. */
export function applyTool(tool: Tool, text: string, from: number, to: number): TextEdit {
  if (tool === 'bold') return wrap(text, from, to, '**')
  if (tool === 'code' && !text.slice(from, to).includes('\n') && from !== to) return wrap(text, from, to, '`')
  if (tool === 'code') return block(text, from, to, selected => ['```\n', selected, '\n```'])
  if (tool === 'table') return block(text, from, to, selected => [`${TABLE}${selected ? `\n\n${selected}` : ''}`, '', ''], 2, 9)
  if (tool === 'details') return block(text, from, to, selected => ['<details>\n<summary>Titre</summary>\n\n', selected || 'Contenu', '\n\n</details>'], 19, 24)
  return prefixLines(tool, text, from, to)
}

/** Puts a text on its own lines, with an empty one around it, at the end of the selection. */
export function insertBlock(text: string, at: number, inserted: string): TextEdit {
  const before = text.slice(0, at), after = text.slice(at)
  const head = !before || before.endsWith('\n\n') ? '' : before.endsWith('\n') ? '\n' : '\n\n'
  const tail = !after ? '\n' : after.startsWith('\n\n') ? '' : after.startsWith('\n') ? '\n' : '\n\n'
  const end = at + head.length + inserted.length + (after ? 0 : tail.length)
  return { from: at, to: at, insert: head + inserted + tail, selectFrom: end, selectTo: end }
}

/** What the text writes to show a file: the picture itself, or a link to the PDF. */
export function fileLine(file: { name: string, contentType: string, path: string }): string {
  const picture = file.contentType.startsWith('image/')
  const name = (picture ? file.name.replace(/\.[^.]+$/, '') : file.name).replace(/[[\]\\\n]/g, ' ').trim()
  return `${picture ? '!' : ''}[${name || (picture ? 'Image' : 'PDF')}](${file.path})`
}

/** The file as it leaves the device, or why it cannot. */
export function fileRefusal(file: { type: string, size: number }): string {
  if (!file.type.startsWith('image/') && file.type !== 'application/pdf') return 'Une note accepte les images et les PDF.'
  // A photo is reduced before it leaves; a PDF is sent as it is.
  return file.type === 'application/pdf' && file.size > 20 * 1024 * 1024 ? 'Un PDF pèse 20 Mo au plus.' : ''
}

/** « 340 Ko », « 2,4 Mo ». */
export function fileSize(bytes: number): string {
  return bytes < 1_000_000 ? `${Math.max(1, Math.round(bytes / 1000))} Ko` : `${(bytes / 1_000_000).toFixed(1).replace('.', ',')} Mo`
}

function wrap(text: string, from: number, to: number, mark: string): TextEdit {
  const n = mark.length
  if (text.slice(from - n, from) === mark && text.slice(to, to + n) === mark)
    return { from: from - n, to: to + n, insert: text.slice(from, to), selectFrom: from - n, selectTo: to - n }
  return { from, to, insert: mark + text.slice(from, to) + mark, selectFrom: from + n, selectTo: to + n }
}

function block(text: string, from: number, to: number, build: (selected: string) => [string, string, string], selectAt?: number, selectEnd?: number): TextEdit {
  const [open, middle, close] = build(text.slice(from, to))
  const edit = insertBlock(text.slice(0, from) + text.slice(to), from, open + middle + close)
  const start = from + edit.insert.indexOf(open + middle + close)
  return { from, to, insert: edit.insert, selectFrom: start + (selectAt ?? open.length), selectTo: start + (selectEnd ?? open.length + middle.length) }
}

const PREFIX = /^(\s*)(#{1,6}\s+|>\s?|(?:[-*+]|\d+[.)])\s+(?:\[[ xX]\]\s+)?)?/

function prefixLines(tool: 'heading' | 'list' | 'task' | 'quote', text: string, from: number, to: number): TextEdit {
  const start = text.lastIndexOf('\n', from - 1) + 1
  const stop = text.indexOf('\n', to)
  const end = stop < 0 ? text.length : stop
  const lines = text.slice(start, end).split('\n')
  const current = (line: string) => PREFIX.exec(line)?.[2] ?? ''
  const wanted = { heading: '## ', list: '- ', task: '- [ ] ', quote: '> ' }[tool]
  const is = { heading: /^#/, list: /^(?:[-*+]|\d+[.)])\s+(?!\[)/, task: /\[[ xX]\]/, quote: /^>/ }[tool]
  // Pressed again, a title goes one level down, then back to plain text; the other marks are removed.
  const next = (line: string): string => {
    const mark = current(line)
    if (!is.test(mark)) return wanted
    return tool === 'heading' && mark.trim() === '##' ? '### ' : ''
  }
  const written = lines.filter(line => line.trim())
  const same = written.length > 0 && written.every(line => is.test(current(line)))
  const changed = lines.map(line => {
    if (!line.trim() && lines.length > 1) return line
    return line.replace(PREFIX, (_all, indent: string) => indent + (same ? next(line) : wanted))
  }).join('\n')
  const cursor = start + changed.length
  return { from: start, to: end, insert: changed, selectFrom: from === to ? cursor : start, selectTo: cursor }
}

/** « chalet, #idée » → [« chalet », « idée »], without duplicates (case ignored). */
export function parseTags(text: string): string[] {
  const seen = new Set<string>()
  return text.split(',').map(tag => tag.trim().replace(/^#+/, '').trim()).filter(tag => {
    const key = tag.toLocaleLowerCase('fr')
    return tag && !seen.has(key) && seen.add(key)
  })
}

/** « aujourd’hui à 8:03 », « hier à 21:40 », « le 14 décembre 2026 ». */
export function noteDay(iso: string, today: string): string {
  const date = new Date(iso)
  const paris = (options: Intl.DateTimeFormatOptions) => new Intl.DateTimeFormat('fr-FR', { timeZone: 'Europe/Paris', ...options }).format(date)
  const day = new Intl.DateTimeFormat('sv-SE', { timeZone: 'Europe/Paris' }).format(date)
  const time = paris({ hour: 'numeric', minute: '2-digit' })
  if (day === today) return `aujourd’hui à ${time}`
  const yesterday = new Date(`${today}T12:00:00Z`)
  yesterday.setUTCDate(yesterday.getUTCDate() - 1)
  if (day === yesterday.toISOString().slice(0, 10)) return `hier à ${time}`
  return `le ${paris({ day: 'numeric', month: 'long', year: 'numeric' })}`
}
