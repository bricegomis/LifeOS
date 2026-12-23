import MarkdownIt from 'markdown-it'
import type { NoteRefDto } from './notes.models.ts'
import { replaceLinks } from './wiki-links.ts'

/**
 * Markdown of a note to HTML (ADR 0046). HTML written in a note is shown as text, except `<details>` and `<summary>`
 * lines; the page's own files are named by their id (`data-file`) and loaded by the view; an outside picture becomes a link, so reading a note calls no other site. The result still goes through
 * DOMPurify before it reaches the page (`note-view.component.ts`).
 */
const LINK = /^\[\[([^[\]\n]{1,250})\]\]/
const FILE = /^files\/([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})$/i
const ID = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/

type Env = { pages: Map<string, NoteRefDto>, editable: boolean }

const md = new MarkdownIt({ html: false, linkify: true, breaks: true, typographer: false })

// `www.exemple.fr` and addresses with their scheme are links, `notes.md` is a file name.
md.linkify.set({ fuzzyLink: false, fuzzyEmail: false })

md.inline.ruler.before('link', 'wiki_link', (state, silent) => {
  if (state.src.charCodeAt(state.pos) !== 0x5B) return false
  const match = LINK.exec(state.src.slice(state.pos, state.posMax))
  if (!match) return false
  if (!silent) state.push('wiki_link', '', 0).content = match[1]!
  state.pos += match[0].length
  return true
})

md.renderer.rules['wiki_link'] = (tokens, index, _options, env) => {
  const text = tokens[index]!.content
  const escape = md.utils.escapeHtml
  const page = ID.test(text) ? (env as Env).pages.get(text) : undefined
  if (page) return `<a class="wiki" href="#/notes/page/${page.id}" data-note="${page.id}">${page.icon ? `${escape(page.icon)} ` : ''}${escape(page.name)}</a>`
  // A page deleted since: its title is no longer known here.
  if (ID.test(text)) return '<span class="wiki is-missing">page introuvable</span>'
  return `<a class="wiki is-missing" href="#/notes" data-create="${escape(text)}" title="Page à créer">${escape(text)} <span class="to-create">(à créer)</span></a>`
}

md.block.ruler.before('html_block', 'details', (state, line, _endLine, silent) => {
  if (state.sCount[line]! - state.blkIndent >= 4) return false
  const text = state.src.slice(state.bMarks[line]! + state.tShift[line]!, state.eMarks[line]).trim()
  const open = /^<details(?: open)?>(?:\s*<summary>(.*?)<\/summary>)?$/.exec(text)
  const summary = /^<summary>(.*?)<\/summary>$/.exec(text)
  if (!open && !summary && text !== '</details>') return false
  if (silent) return true
  const say = (content: string): void => {
    state.push('summary_open', 'summary', 1).block = true
    const token = state.push('inline', '', 0)
    token.content = content
    token.map = [line, line + 1]
    token.children = []
    state.push('summary_close', 'summary', -1).block = true
  }
  if (open) {
    const token = state.push('details_open', 'details', 1)
    if (text.startsWith('<details open')) token.attrSet('open', '')
    if (open[1] !== undefined) say(open[1])
  } else if (summary) say(summary[1]!)
  else state.push('details_close', 'details', -1)
  state.line = line + 1
  return true
}, { alt: ['paragraph', 'blockquote', 'list'] })

/** `- [ ] à faire`: a checkbox that knows its line, so a tick changes the text. */
md.core.ruler.after('inline', 'task_list', state => {
  state.tokens.forEach((token, index) => {
    const item = state.tokens[index - 2]
    if (token.type !== 'inline' || item?.type !== 'list_item_open') return
    const match = /^\[([ xX])\]\s/.exec(token.content)
    const first = token.children?.[0]
    if (!match || first?.type !== 'text') return
    first.content = first.content.replace(/^\[[ xX]\]\s*/, '')
    const box = new state.Token('task_box', '', 0)
    box.meta = { done: match[1] !== ' ', line: token.map![0], label: token.content.slice(match[0].length) }
    token.children!.unshift(box)
    item.attrJoin('class', box.meta.done ? 'task is-done' : 'task')
  })
  return true
})

md.renderer.rules['task_box'] = (tokens, index, _options, env) => {
  const { done, line, label } = tokens[index]!.meta as { done: boolean, line: number, label: string }
  return `<input type="checkbox" data-line="${line}" aria-label="${md.utils.escapeHtml(plain(label))}"${done ? ' checked' : ''}${(env as Env).editable ? '' : ' disabled'}>`
}

const openLink = md.renderer.rules.link_open
md.renderer.rules.link_open = (tokens, index, options, env, self) => {
  const file = FILE.exec(String(tokens[index]!.attrGet('href') ?? ''))
  if (file) return `<a class="file" href="#/notes" data-file="${file[1]}">`
  tokens[index]!.attrSet('target', '_blank')
  tokens[index]!.attrSet('rel', 'noopener noreferrer')
  return openLink ? openLink(tokens, index, options, env, self) : self.renderToken(tokens, index, options)
}

md.renderer.rules.image = (tokens, index) => {
  const token = tokens[index]!
  const src = String(token.attrGet('src') ?? '')
  const label = md.utils.escapeHtml(token.content || src)
  const file = FILE.exec(src)
  if (file) return `<img class="file" data-file="${file[1]}" alt="${md.utils.escapeHtml(token.content || 'Image')}">`
  return `<a class="outside-image" href="${md.utils.escapeHtml(src)}" target="_blank" rel="noopener noreferrer">${label}</a>`
}

md.renderer.rules.table_open = () => '<div class="table"><table>\n'
md.renderer.rules.table_close = () => '</table></div>\n'

function plain(text: string): string {
  return text.replace(/\[\[(?:[0-9a-f-]{36}\|)?([^\]]*)\]\]/gi, '$1').replace(/\[([^\]]*)\]\([^)]*\)/g, '$1').replace(/[*_`~]/g, '')
}

export function renderNote(content: string, links: readonly NoteRefDto[], editable = true): string {
  const env: Env = { pages: new Map(links.map(link => [link.id, link])), editable }
  // Without its title, a link has no « | » left to cut a table's cell.
  return md.render(replaceLinks(content, (link, token) => link.id ? `[[${link.id}]]` : token), env)
}

/** What DOMPurify lets through: the tags written above and nothing else. */
export const SAFE_HTML = {
  ALLOWED_TAGS: ['h1', 'h2', 'h3', 'h4', 'h5', 'h6', 'p', 'br', 'hr', 'strong', 'em', 's', 'a', 'span', 'ul', 'ol', 'li', 'input', 'blockquote', 'pre', 'code',
    'div', 'table', 'thead', 'tbody', 'tr', 'th', 'td', 'details', 'summary', 'img'],
  ALLOWED_ATTR: ['href', 'target', 'rel', 'class', 'title', 'type', 'checked', 'disabled', 'open', 'start', 'aria-label', 'style', 'data-line', 'data-note', 'data-create', 'data-file', 'alt'],
  // Only `href` holds an address; the other attributes are written by the renderer above.
  ADD_URI_SAFE_ATTR: ['target', 'rel', 'class', 'title', 'type', 'start', 'aria-label', 'style', 'data-line', 'data-note', 'data-create', 'data-file', 'alt'],
  ALLOWED_URI_REGEXP: /^(?:https?:|mailto:|tel:|#\/notes)/i,
  ALLOW_DATA_ATTR: false,
  ALLOW_ARIA_ATTR: false,
}
