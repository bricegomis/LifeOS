import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import type { NoteDto, NoteText } from './notes.models.ts'
import { bothTexts, merged, NoteSession, textOf, type NoteDraft, type SaveFailure } from './note-session.ts'

const text = (content: string, title = 'Eau'): NoteText => ({ title, content, icon: '', tags: [] })
const note = (content: string, version = 1, title = 'Eau'): NoteDto => ({
  id: 'n', parentId: null, title, name: title, icon: null, tags: [], isFavorite: false, isInbox: false, archivedAt: null, projectId: null,
  createdAt: '', updatedAt: '', content, wantsLinkTitle: false, version, ancestors: [], children: [], backlinks: [], files: [], links: [],
})

/** An API holding one note, refusing an old version as the real one does. */
function setup(start = note('a'), draft: NoteDraft | null = null) {
  const api = { note: start, saves: 0, down: false, draft }
  const timers: (() => void)[] = []
  const session = new NoteSession(start, {
    save: async (sent, version) => {
      api.saves++
      await Promise.resolve()
      if (api.down) throw { kind: 'offline' }
      if (version !== api.note.version) throw { kind: 'conflict' }
      api.note = { ...api.note, ...sent, icon: sent.icon || null, version: version + 1 }
      return api.note
    },
    read: async () => api.note,
    failure: error => error as SaveFailure,
    keepDraft: value => { api.draft = value },
    changed: () => undefined,
    wait: run => { timers.push(run); return () => { timers.splice(timers.indexOf(run), 1) } },
  }, draft)
  return { api, session, timers }
}

describe('writing a page (ADR 0046)', () => {
  it('saves by itself once, a moment after the last key', async () => {
    const { api, session, timers } = setup()
    session.edit({ content: 'ab' })
    session.edit({ content: 'abc' })
    assert.equal(session.status, 'writing')
    assert.equal(timers.length, 1)
    assert.equal(api.draft?.text.content, 'abc')
    await session.flush()
    assert.deepEqual([api.saves, api.note.content, session.status, api.draft], [1, 'abc', 'saved', null])
    session.edit({ content: 'abc' })
    assert.equal(session.status, 'saved')
  })

  it('keeps what is typed during a save and sends it next', async () => {
    const { api, session } = setup()
    session.edit({ content: 'ab' })
    const saving = session.flush()
    session.edit({ content: 'abc' })
    await saving
    assert.deepEqual([session.text.content, session.status, api.note.content], ['abc', 'writing', 'ab'])
    await session.flush()
    assert.equal(api.note.content, 'abc')
  })

  it('puts together what changed on different fields', async () => {
    const { api, session } = setup(note('https://a.fr', 1, ''))
    api.note = { ...api.note, title: 'Titre du lien', version: 2 }
    session.edit({ content: 'https://a.fr à lire' })
    await session.flush()
    assert.deepEqual([api.note.title, api.note.content, api.note.version, session.status], ['Titre du lien', 'https://a.fr à lire', 3, 'saved'])
  })

  for (const [choice, expected] of [['mine', 'moi'], ['theirs', 'autre'], ['both', 'moi\n\n---\n\n**Version modifiée ailleurs**\n\nautre']] as const) {
    it(`never overwrites the other text: ${choice}`, async () => {
      const { api, session } = setup()
      api.note = note('autre', 2)
      session.edit({ content: 'moi' })
      await session.flush()
      assert.deepEqual([session.status, api.note.content, session.text.content], ['conflict', 'autre', 'moi'])
      await session.resolve(choice)
      assert.deepEqual([session.status, api.note.content, session.text.content, api.draft], ['saved', expected, expected, null])
    })
  }

  it('waits for the network with the text kept on the device', async () => {
    const { api, session, timers } = setup()
    api.down = true
    session.edit({ content: 'ab' })
    await session.flush()
    assert.deepEqual([session.status, api.draft?.text.content, timers.length], ['offline', 'ab', 1])
    api.down = false
    await session.flush()
    assert.deepEqual([session.status, api.note.content, api.draft], ['saved', 'ab', null])
  })

  it('takes back a text left on the device, or asks when the page changed since', async () => {
    const same = setup(note('a', 4), { version: 4, base: text('a'), text: text('ab') })
    assert.equal(same.session.text.content, 'ab')
    await same.session.flush()
    assert.equal(same.api.note.content, 'ab')

    const changed = setup(note('autre', 5), { version: 4, base: text('a'), text: text('ab') })
    assert.equal(changed.session.status, 'conflict')
    changed.session.edit({ content: 'abc' })
    // Closed again without choosing: the question comes back, the other text is still safe.
    assert.equal(changed.api.draft?.version, 4)
    await changed.session.resolve('mine')
    assert.equal(changed.api.note.content, 'abc')
  })

  it('reads the page again only when nothing is being written', async () => {
    const { api, session } = setup()
    api.note = note('neuf', 2)
    await session.refresh()
    assert.equal(session.text.content, 'neuf')
    session.edit({ content: 'neuf!' })
    api.note = { ...api.note, isFavorite: true, content: 'encore', version: 3 }
    await session.refresh()
    assert.deepEqual([session.text.content, session.note.isFavorite, session.note.version], ['neuf!', true, 2])
  })

  it('sends the last words when the page is left', async () => {
    const { api, session } = setup()
    session.edit({ content: 'ab' })
    session.close()
    await session.flush()
    assert.equal(api.note.content, 'ab')
  })

  it('compares field by field', () => {
    assert.deepEqual(merged(text('a'), text('b'), text('a', 'Lac')), text('b', 'Lac'))
    assert.equal(merged(text('a'), text('b'), text('c')), null)
    assert.equal(bothTexts(text('a'), text('a')).content, 'a')
    assert.deepEqual(textOf(note('a')), text('a'))
  })
})
