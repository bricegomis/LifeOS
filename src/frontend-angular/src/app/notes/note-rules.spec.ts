import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import type { NoteSummaryDto } from './notes.models.ts'
import { hasTag, moveTargets, tagsOf, treeRows, unfoldedTo } from './note-tree.ts'
import { applyTool, fileLine, fileRefusal, fileSize, insertBlock, noteDay, parseTags, toggleTask, type TextEdit, type Tool } from './note-text.ts'
import { linkChanges, linkTo, replaceLinks } from './wiki-links.ts'

const id = '3f2a8b1c-0000-4000-8000-000000000001'
const run = (tool: Tool, text: string, from: number, to = from) => apply(text, applyTool(tool, text, from, to))
const apply = (text: string, edit: TextEdit) => {
  const next = text.slice(0, edit.from) + edit.insert + text.slice(edit.to)
  return [next, next.slice(edit.selectFrom, edit.selectTo)]
}

describe('links of a note (ADR 0046)', () => {
  it('reads them outside code, like the API', () => {
    const seen: string[] = []
    const text = '`[[A]]` puis [[B]] puis ``x ` [[C]]``\n```bash\nif [[ -f x ]]; then\n~~~\n```\n[[D]]\n~~~~\n[[E]]\n~~~\n[[F]]'
    assert.equal(replaceLinks(text, (link, token) => { seen.push(link.title); return token }), text)
    assert.deepEqual(seen, ['B', 'D'])
  })

  it('writes a title that cannot close the link', () => {
    assert.equal(linkTo(id, 'Jardin [sud] | est'), `[[${id}|Jardin (sud) / est]]`)
    assert.equal(linkTo(id, ''), `[[${id}|Sans titre]]`)
  })

  it('takes from the API only the links it changed', () => {
    assert.deepEqual(linkChanges('a [[Eau]] b [[Toit]]', `a [[${id}|Eau]] b [[Toit]]`), [{ from: 2, to: 9, insert: `[[${id}|Eau]]` }])
    assert.deepEqual(linkChanges('a', 'a'), [])
    assert.deepEqual(linkChanges('a', 'b'), [{ from: 0, to: 1, insert: 'b' }])
  })
})

describe('text of a note', () => {
  it('ticks the checkbox of a line', () => {
    assert.equal(toggleTask('- [ ] a\n  1. [x] b', 0), '- [x] a\n  1. [x] b')
    assert.equal(toggleTask('- [ ] a\n  1. [x] b', 1), '- [ ] a\n  1. [ ] b')
    assert.equal(toggleTask('texte', 0), 'texte')
    assert.equal(toggleTask('texte', 9), 'texte')
  })

  it('puts marks on lines and takes them back', () => {
    assert.deepEqual(run('task', 'pain', 4), ['- [ ] pain', ''])
    assert.deepEqual(run('task', '- [ ] pain', 10), ['pain', ''])
    assert.deepEqual(run('list', '- [ ] a\n\nb', 0, 10)[0], '- a\n\n- b')
    assert.deepEqual(run('heading', 'Titre', 0)[0], '## Titre')
    assert.deepEqual(run('heading', '## Titre', 0)[0], '### Titre')
    assert.deepEqual(run('heading', '### Titre', 0)[0], 'Titre')
    assert.deepEqual(run('quote', 'a\nb', 0, 3)[0], '> a\n> b')
    assert.deepEqual(run('list', '', 0), ['- ', ''])
  })

  it('wraps a selection and adds blocks on their own lines', () => {
    assert.deepEqual(run('bold', 'un mot', 3, 6), ['un **mot**', 'mot'])
    assert.deepEqual(run('bold', 'un **mot**', 5, 8), ['un mot', 'mot'])
    assert.deepEqual(run('code', 'un mot', 3, 6), ['un `mot`', 'mot'])
    assert.deepEqual(run('code', 'a\nb', 0, 3), ['```\na\nb\n```\n', 'a\nb'])
    assert.deepEqual(run('table', 'avant', 5), ['avant\n\n| Colonne | Colonne |\n| --- | --- |\n|  |  |\n', 'Colonne'])
    assert.deepEqual(run('details', '', 0), ['<details>\n<summary>Titre</summary>\n\nContenu\n\n</details>\n', 'Titre'])
    assert.deepEqual(apply('a\nb', insertBlock('a\nb', 1, 'X')), ['a\n\nX\n\nb', ''])
  })

  it('reads tags and says when', () => {
    assert.deepEqual(parseTags(' chalet, #idée,, Chalet , à acheter'), ['chalet', 'idée', 'à acheter'])
    assert.equal(noteDay('2026-12-23T07:03:00Z', '2026-12-23'), 'aujourd’hui à 8:03')
    assert.equal(noteDay('2026-12-22T22:59:00Z', '2026-12-23'), 'hier à 23:59')
    assert.equal(noteDay('2026-12-14T10:00:00Z', '2026-12-23'), 'le 14 décembre 2026')
  })
})

describe('tree of the notes', () => {
  const note = (name: string, parentId: string | null = null, more: Partial<NoteSummaryDto> = {}): NoteSummaryDto => ({
    id: name, parentId, title: name, name, icon: null, tags: [], isFavorite: false, isInbox: false, archivedAt: null, projectId: null, excerpt: null,
    createdAt: '', updatedAt: '', ...more,
  })
  const notes = [note('Toit', 'Chalet'), note('Chalet'), note('Atelier'), note('Vis', 'Toit'), note('Perdue', 'ailleurs'), note('Idée', null, { isInbox: true })]
  const shape = (rows: ReturnType<typeof treeRows>) => rows.map(row => '·'.repeat(row.depth) + row.note.name)

  it('orders pages under their parent and folds them', () => {
    assert.deepEqual(shape(treeRows(notes)), ['Atelier', 'Chalet', '·Toit', '··Vis', 'Idée', 'Perdue'])
    assert.deepEqual(shape(treeRows(notes, new Set(['Chalet']))), ['Atelier', 'Chalet', 'Idée', 'Perdue'])
    assert.deepEqual([...unfoldedTo(notes, new Set(['Chalet', 'Toit', 'Vis']), 'Vis')], ['Vis'])
  })

  it('offers no place under the page itself nor under a note to sort', () => {
    assert.deepEqual(shape(moveTargets(notes, 'Toit')), ['Atelier', 'Chalet', 'Perdue'])
    assert.deepEqual(shape(moveTargets(notes, 'Idée')), ['Atelier', 'Chalet', '·Toit', '··Vis', 'Perdue'])
  })

  it('groups tags whatever their case', () => {
    const tagged = [note('a', null, { tags: ['Idée', 'chalet'] }), note('b', null, { tags: ['idée'] })]
    assert.deepEqual(tagsOf(tagged), ['chalet', 'Idée'])
    assert.ok(hasTag(tagged[1]!, 'Idée') && hasTag(tagged[1]!, '') && !hasTag(tagged[1]!, 'chalet'))
  })

  it('writes the line of a file and refuses what a note cannot hold', () => {
    assert.equal(fileLine({ name: 'Schéma [v2].jpg', contentType: 'image/jpeg', path: 'files/1' }), '![Schéma  v2](files/1)')
    assert.equal(fileLine({ name: 'Devis.pdf', contentType: 'application/pdf', path: 'files/2' }), '[Devis.pdf](files/2)')
    assert.equal(fileRefusal({ type: 'image/heic', size: 40_000_000 }), '')
    assert.equal(fileRefusal({ type: 'application/pdf', size: 30_000_000 }), 'Un PDF pèse 20 Mo au plus.')
    assert.equal(fileRefusal({ type: 'text/html', size: 10 }), 'Une note accepte les images et les PDF.')
    assert.deepEqual([fileSize(300), fileSize(340_000), fileSize(2_400_000)], ['1 Ko', '340 Ko', '2,4 Mo'])
  })
})
