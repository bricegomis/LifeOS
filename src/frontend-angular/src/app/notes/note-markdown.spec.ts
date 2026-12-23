import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { renderNote } from './note-markdown.ts'

const id = '3f2a8b1c-0000-4000-8000-000000000001'
const page = { id, name: 'Filtration <b>', icon: '💧', isArchived: false }

describe('Markdown of a note (ADR 0046)', () => {
  it('shows HTML as text and drops dangerous addresses', () => {
    const html = renderNote('<script>alert(1)</script>\n<img src=x onerror=alert(1)>\n[clic](javascript:alert(1))', [])
    assert.ok(!/<script|<img|href="javascript/i.test(html), html)
    assert.match(html, /&lt;script&gt;/)
  })

  it('links to a page with its current title, and offers the missing ones', () => {
    const html = renderNote(`Voir [[${id}|Ancien titre]] et [[Chauffage "d'appoint"]]`, [page])
    assert.match(html, new RegExp(`<a class="wiki" href="#/notes/page/${id}" data-note="${id}">💧 Filtration &lt;b&gt;</a>`))
    assert.match(html, /data-create="Chauffage &quot;d'appoint&quot;"/)
    assert.match(renderNote(`[[${id}|Perdue]]`, []), /page introuvable/)
  })

  it('keeps links in tables and leaves code alone', () => {
    const html = renderNote(`| Pièce | Page |\n| --- | --- |\n| UV | [[${id}|Eau]] |\n\n\`[[Titre]]\``, [page])
    assert.match(html, /<td>UV<\/td>\s*<td><a class="wiki"/)
    assert.match(html, /<code>\[\[Titre\]\]<\/code>/)
  })

  it('gives each checkbox its line', () => {
    const html = renderNote('# Liste\n\n- [x] fait **oui**\n- [ ] à faire\n  - [ ] dessous\n- rien', [])
    assert.deepEqual([...html.matchAll(/data-line="(\d+)"/g)].map(m => m[1]), ['2', '3', '4'])
    assert.match(html, /aria-label="fait oui" checked/)
    assert.equal([...html.matchAll(/ checked/g)].length, 1)
    assert.match(renderNote('- [ ] a', [], false), /disabled/)
  })

  it('folds sections, with Markdown inside', () => {
    const html = renderNote('Avant\n<details>\n<summary>Mesures **utiles**</summary>\n\n- un\n\n</details>\nAprès', [])
    assert.match(html, /<details>\s*<summary>Mesures <strong>utiles<\/strong><\/summary>\s*<ul>[\s\S]*<\/ul>\s*<\/details>\s*<p>Après/)
    assert.match(renderNote('<details><summary>Titre</summary>\ntexte\n</details>', []), /<details>\s*<summary>Titre<\/summary>/)
    assert.doesNotMatch(renderNote('<details onclick="x">', []), /<details/)
  })

  it('names the files of the page by their id, for the view to load', () => {
    const id = '3f2a8b1c-0000-4000-8000-00000000000a'
    assert.match(renderNote(`![Schéma "pompe"](files/${id})`, []), new RegExp(`<img class="file" data-file="${id}" alt="Schéma &quot;pompe&quot;">`))
    assert.match(renderNote(`[Devis.pdf](files/${id})`, []), new RegExp(`<a class="file" href="#/notes" data-file="${id}">Devis\\.pdf</a>`))
    // Anything else than an id is not one of the page's files.
    assert.doesNotMatch(renderNote('![x](files/../../secret)', []), /data-file/)
  })

  it('turns an outside picture into a link and opens links apart', () => {
    assert.match(renderNote('![plan](https://exemple.fr/a.png)', []), /<a class="outside-image" href="https:\/\/exemple\.fr\/a\.png" target="_blank" rel="noopener noreferrer">plan<\/a>/)
    assert.match(renderNote('https://exemple.fr et notes.md', []), /<a href="https:\/\/exemple\.fr" target="_blank" rel="noopener noreferrer">https:\/\/exemple\.fr<\/a> et notes\.md/)
  })
})
