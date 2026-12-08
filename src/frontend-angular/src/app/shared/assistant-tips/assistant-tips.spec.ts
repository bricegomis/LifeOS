import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import {
  ASSISTANT_TIPS, claudeUrl, quotedRequest, DEFAULT_TIPS_PREFS, opensByItself, parseTipsPrefs, readTipsPrefs, visibleTip, withPage, writeTipsPrefs,
} from './assistant-tips.ts'

describe('assistant tips (ADR 0032)', () => {
  it('gives each page a label and one to three example requests', () => {
    for (const [page, tip] of Object.entries(ASSISTANT_TIPS)) {
      assert.ok(page.startsWith('/'), page)
      assert.ok(tip.label.length > 0, page)
      assert.ok(tip.examples.length >= 1 && tip.examples.length <= 3, page)
    }
    for (const page of ['/today', '/now', '/settings']) assert.equal(ASSISTANT_TIPS[page], undefined)
  })

  it('shows the sparkle only when tips are on and the page is not hidden', () => {
    assert.equal(visibleTip('/recipes', DEFAULT_TIPS_PREFS)?.label, 'Recettes')
    assert.equal(visibleTip('/today', DEFAULT_TIPS_PREFS), null)
    assert.equal(visibleTip(null, DEFAULT_TIPS_PREFS), null)
    assert.equal(visibleTip('/recipes', { ...DEFAULT_TIPS_PREFS, enabled: false }), null)
    assert.equal(visibleTip('/recipes', { ...DEFAULT_TIPS_PREFS, hidden: ['/recipes'] }), null)
    assert.equal(visibleTip('/foods', { ...DEFAULT_TIPS_PREFS, hidden: ['/recipes'] })?.label, 'Aliments')
  })

  it('opens the bubble by itself on the first visit of a page only', () => {
    assert.equal(opensByItself('/reading', DEFAULT_TIPS_PREFS), true)
    assert.equal(opensByItself('/reading', { ...DEFAULT_TIPS_PREFS, seen: ['/reading'] }), false)
    assert.equal(opensByItself('/reading', { ...DEFAULT_TIPS_PREFS, hidden: ['/reading'] }), false)
    assert.equal(opensByItself('/today', DEFAULT_TIPS_PREFS), false)
  })

  it('reads stored choices and falls back to the defaults', () => {
    assert.deepEqual(parseTipsPrefs(null), DEFAULT_TIPS_PREFS)
    assert.deepEqual(parseTipsPrefs('not json'), DEFAULT_TIPS_PREFS)
    assert.deepEqual(parseTipsPrefs('{"enabled":false,"hidden":["/foods","/foods","/gone",3],"seen":["/tasks"]}'),
      { enabled: false, hidden: ['/foods'], seen: ['/tasks'] })
    assert.deepEqual(parseTipsPrefs('{}'), DEFAULT_TIPS_PREFS)
  })

  it('keeps the choices in the browser storage, and survives a storage that throws', () => {
    const data = new Map<string, string>()
    const storage = { getItem: (key: string) => data.get(key) ?? null, setItem: (key: string, value: string) => { data.set(key, value) } }
    writeTipsPrefs({ enabled: true, hidden: ['/games'], seen: [] }, storage)
    assert.deepEqual(readTipsPrefs(storage), { enabled: true, hidden: ['/games'], seen: [] })
    const broken = { getItem: () => { throw new Error('denied') }, setItem: () => { throw new Error('denied') } }
    assert.deepEqual(readTipsPrefs(broken), DEFAULT_TIPS_PREFS)
    assert.doesNotThrow(() => writeTipsPrefs(DEFAULT_TIPS_PREFS, broken))
  })

  it('adds a page to a list once', () => {
    assert.deepEqual(withPage(['/foods'], '/foods'), ['/foods'])
    assert.deepEqual(withPage(['/foods'], '/games'), ['/foods', '/games'])
  })

  it('opens Claude with the request already typed', () => {
    assert.equal(claudeUrl('J’ai fini Dune hier, 8/10'), 'https://claude.ai/new?q=J%E2%80%99ai%20fini%20Dune%20hier%2C%208%2F10')
  })

  it('quotes a request so no quote or punctuation mark starts a line alone', () => {
    assert.equal(quotedRequest('Comment s’est passée ma semaine de sport ?'), '«\u00a0Comment s’est passée ma semaine de sport\u00a0?\u00a0»')
    assert.equal(quotedRequest('Ajoute la recette de cette page : [colle l’adresse]'), '«\u00a0Ajoute la recette de cette page\u00a0: [colle l’adresse]\u00a0»')
    assert.equal(quotedRequest('Complète les aliments marqués « À compléter »'), '«\u00a0Complète les aliments marqués «\u00a0À compléter\u00a0»\u00a0»')
  })
})
