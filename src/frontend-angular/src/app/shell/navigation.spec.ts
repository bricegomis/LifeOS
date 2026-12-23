import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { ASSISTANT_TIPS } from '../shared/assistant-tips/assistant-tips.ts'
import {
  assistantTipPage, currentEntry, fallbackBackPath, isDetailPage, NAVIGATION_BLOCKS, openBlocksAfterNavigation, pageTitle, phoneTabs, phoneChips, phoneTabOf,
  navigationBlocks, panelFullPage, panelOf, readMenuOpen, writeMenuOpen,
} from './navigation.ts'

describe('navigation', () => {
  it('groups every page in one block per domain', () => {
    assert.deepEqual(NAVIGATION_BLOCKS.map(block => block.title), ['Aujourd’hui', 'Semainier', 'Alimentation', 'Sport', 'Tâches', 'Notes', 'Santé', 'Budget', 'Loisirs'])
    assert.deepEqual(NAVIGATION_BLOCKS[0]!.items.map(item => item.path), ['/today'])
    assert.deepEqual(NAVIGATION_BLOCKS[1]!.items.map(item => item.path), ['/planning'])
    assert.deepEqual(NAVIGATION_BLOCKS[2]!.items.map(item => item.path), ['/recipes', '/foods', '/needs', '/products', '/stores', '/tickets'])
    assert.deepEqual(NAVIGATION_BLOCKS[3]!.items.map(item => item.label),
      ['Sport du jour', 'Où j’en suis', 'Séances', 'Progression', 'VO2max', 'Routines', 'Exercices', 'Défis', 'Objectifs', 'Séances types', 'Garmin'])
    assert.equal(NAVIGATION_BLOCKS[3]!.items[0]!.exact, true)
    assert.deepEqual(NAVIGATION_BLOCKS[4]!.items.map(item => item.path), ['/tasks', '/tasks/all', '/tasks/routines', '/tasks/projects'])
  })

  it('finds the block and page of a URL for the open block and the phone title', () => {
    assert.equal(currentEntry('/sports/routines')?.item?.label, 'Routines')
    assert.equal(currentEntry('/sports')?.item?.label, 'Sport du jour')
    assert.equal(currentEntry('/recipes/12?tab=steps')?.block.id, 'food')
    assert.equal(currentEntry('/sports/routine/42')?.item, null)
    assert.equal(currentEntry('/sports/routine/42')?.block.id, 'sport')
    assert.equal(currentEntry('/elsewhere'), null)
    assert.equal(pageTitle('/sports/exercises'), 'Exercices')
    assert.equal(pageTitle('/sports/routine/42'), 'Sport')
    assert.equal(pageTitle('/settings'), 'Paramètres')
    assert.equal(pageTitle('/settings/calendar'), 'Calendrier')
    assert.equal(pageTitle('/tasks/all'), 'Toutes les tâches')
    assert.equal(currentEntry('/tasks/todo/7')?.block.id, 'tasks')
    assert.equal(pageTitle('/tasks/todo/7'), 'Tâches')
    assert.equal(currentEntry('/tasks/routine/3')?.block.id, 'tasks')
    assert.equal(currentEntry('/notes')?.item?.path, '/notes')
    assert.deepEqual([currentEntry('/notes/page/1')?.block.id, pageTitle('/notes/page/1'), phoneTabOf('/notes/page/1')], ['notes', 'Notes', 'more'])
    assert.equal(pageTitle('/health/supplements'), 'Compléments')
    assert.equal(currentEntry('/health/supplement/4')?.block.id, 'health')
    assert.equal(currentEntry('/budget/line/4')?.block.id, 'budget')
    assert.equal(pageTitle('/budget/rules'), 'Règles')
    assert.equal(currentEntry('/sports/session/9')?.block.id, 'sport')
    assert.equal(pageTitle('/today'), 'Aujourd’hui')
    assert.equal(pageTitle('/reading?tab=series'), 'Livres et BD')
    assert.equal(currentEntry('/reading/book/3')?.block.id, 'leisure')
    assert.equal(currentEntry('/reading/series/2')?.block.id, 'leisure')
    assert.equal(pageTitle('/reading/series/2'), 'Loisirs')
    assert.equal(pageTitle('/screen'), 'Films et séries')
    assert.equal(currentEntry('/screen/title/3')?.block.id, 'leisure')
    assert.equal(pageTitle('/games'), 'Jeux de société')
    assert.equal(pageTitle('/video-games'), 'Jeux vidéo')
    assert.equal(currentEntry('/video-games/game/3')?.block.id, 'leisure')
    assert.equal(currentEntry('/games/game/3')?.block.id, 'leisure')
  })

  it('names the module homes by their module, not « Aujourd’hui »', () => {
    assert.equal(pageTitle('/sports'), 'Sport')
    assert.equal(pageTitle('/tasks?tag=maison'), 'Tâches')
    assert.equal(pageTitle('/health'), 'Santé')
    assert.equal(pageTitle('/budget'), 'Budget')
  })

  it('offers a way back on detail pages only', () => {
    assert.equal(isDetailPage('/tasks/todo/7'), true)
    assert.equal(isDetailPage('/sports/routine/42/run'), true)
    assert.equal(isDetailPage('/tasks/all'), false)
    assert.equal(isDetailPage('/today'), false)
    assert.equal(isDetailPage('/settings'), false)
    assert.equal(isDetailPage('/settings/notifications'), true)
    assert.equal(fallbackBackPath('/settings/notifications'), '/settings')
    assert.equal(isDetailPage('/notifications'), false)
    assert.equal(isDetailPage('/notifications/42'), true)
    assert.equal(pageTitle('/notifications/42'), 'Notification')
    assert.equal(fallbackBackPath('/notifications/42'), '/notifications')
    assert.equal(fallbackBackPath('/tasks/todo/7'), '/tasks')
    assert.equal(fallbackBackPath('/reading/book/3'), '/reading')
    assert.equal(fallbackBackPath('/reading/series/2'), '/reading')
    assert.equal(fallbackBackPath('/screen/title/3'), '/screen')
    assert.equal(fallbackBackPath('/games/game/3'), '/games')
    assert.equal(fallbackBackPath('/elsewhere'), '/today')
  })

  it('keeps only the domain of the current page open after a navigation', () => {
    assert.deepEqual([...openBlocksAfterNavigation('/sports/routines')], ['sport'])
    assert.deepEqual([...openBlocksAfterNavigation('/recipes/3')], ['food'])
    assert.deepEqual([...openBlocksAfterNavigation('/planning')], ['planning'])
    assert.deepEqual([...openBlocksAfterNavigation('/settings')], [])
  })

  it('puts the phone tab bar on Maintenant, Semainier, Tâches, Sport and Plus', () => {
    assert.deepEqual(phoneTabs().map(tab => tab.label), ['Maintenant', 'Semainier', 'Tâches', 'Sport', 'Plus'])
    assert.equal(phoneTabOf('/today'), 'now')
    assert.equal(phoneTabOf('/now'), 'now')
    assert.equal(pageTitle('/now'), 'Maintenant')
    assert.equal(phoneTabOf('/tasks/todo/3'), 'tasks')
    assert.equal(phoneTabOf('/sports/routine/4/run'), 'sport')
    assert.equal(phoneTabOf('/planning'), 'planning')
    assert.equal(phoneTabOf('/foods/12'), 'more')
    assert.equal(phoneTabOf('/health/supplements'), 'more')
    assert.equal(phoneTabOf('/budget/line/2'), 'more')
    assert.equal(phoneTabOf('/reading'), 'more')
    assert.equal(phoneTabOf('/screen/title/3'), 'more')
    assert.equal(phoneTabOf('/settings'), 'more')
    assert.equal(phoneTabOf('/settings/account'), 'more')
    // Every domain has its tab.
    for (const block of NAVIGATION_BLOCKS) assert.ok(phoneTabs().some(tab => tab.blocks.includes(block.id)), block.id)
  })

  it('gives the phone tabs to the first three domains left on, the others to « Plus » (ADR 0044)', () => {
    const tabs = phoneTabs(new Set(['planning', 'sport']))
    assert.deepEqual(tabs.map(tab => tab.label), ['Maintenant', 'Tâches', 'Alimentation', 'Santé', 'Plus'])
    assert.equal(phoneTabOf('/foods/12', tabs), 'food')
    assert.equal(phoneTabOf('/budget', tabs), 'more')
    assert.deepEqual(phoneTabs(new Set(['planning', 'tasks', 'sport', 'food', 'health'])).map(tab => tab.label), ['Maintenant', 'Budget', 'Plus'])
  })

  it('drops the switched-off domains and pages from the menu', () => {
    const blocks = navigationBlocks(new Set(['sport', 'reading']))
    assert.ok(!blocks.some(block => block.id === 'sport'))
    const paths = blocks.flatMap(block => block.items.map(item => item.path))
    assert.ok(!paths.includes('/reading'))
    assert.ok(paths.includes('/screen'))
    assert.deepEqual(navigationBlocks(new Set()), NAVIGATION_BLOCKS)
  })

  it('shows five page chips, the current page always among them, the rest behind « Plus… »', () => {
    const labels = (url: string) => { const c = phoneChips(url)!; return [c.visible.map(i => i.short ?? i.label), c.more.map(i => i.label)] }
    assert.deepEqual(labels('/sports'), [['Aujourd’hui', 'Où j’en suis', 'Séances', 'Routines', 'Défis'], ['Progression', 'VO2max', 'Exercices', 'Objectifs', 'Séances types', 'Garmin']])
    assert.deepEqual(labels('/sports/garmin')[0], ['Aujourd’hui', 'Où j’en suis', 'Séances', 'Routines', 'Garmin'])
    assert.deepEqual(labels('/health/sleep')[0], ['Aujourd’hui', 'Compléments', 'Symptômes', 'Analyses', 'Sommeil'])
    assert.deepEqual(labels('/tasks'), [['Aujourd’hui', 'Toutes', 'Routines', 'Projets'], []])
    assert.deepEqual(labels('/recipes'), [['Recettes', 'Aliments', 'Besoins', 'Produits', 'Magasins', 'Tickets'], []])
    assert.equal(phoneChips('/today'), null)
    assert.equal(phoneChips('/tasks/todo/7'), null)
    assert.equal(phoneChips('/settings'), null)
  })

  it('reads the side panel out of the URL without losing the page', () => {
    assert.equal(panelOf('/tasks(panel:todo/7)'), 'todo/7')
    assert.equal(panelOf('/tasks'), null)
    assert.equal(pageTitle('/tasks(panel:todo/7)'), 'Tâches')
    assert.equal(currentEntry('/health/supplements(panel:supplement/2)')?.item?.label, 'Compléments')
    assert.equal(panelFullPage('todo/7'), '/tasks/todo/7')
    assert.equal(panelFullPage('supplement/2'), '/health/supplement/2')
  })

  it('remembers the menu state and survives an unavailable storage', () => {
    const values = new Map<string, string>()
    const storage = { getItem: (key: string) => values.get(key) ?? null, setItem: (key: string, value: string) => { values.set(key, value) } }
    assert.equal(readMenuOpen(storage), true)
    writeMenuOpen(false, storage)
    assert.equal(readMenuOpen(storage), false)
    const broken = { getItem: () => { throw new Error('blocked') }, setItem: () => { throw new Error('blocked') } }
    assert.equal(readMenuOpen(broken), true)
    assert.doesNotThrow(() => writeMenuOpen(false, broken))
  })

  it('shows an assistant tip on a menu page itself, never on its detail pages (ADR 0032)', () => {
    const menuPaths = NAVIGATION_BLOCKS.flatMap(block => block.items.map(item => item.path))
    for (const page of Object.keys(ASSISTANT_TIPS)) assert.ok(menuPaths.includes(page), `${page} is not a menu page`)
    assert.equal(assistantTipPage('/recipes?tab=suggested'), '/recipes')
    assert.equal(assistantTipPage('/recipes/12'), null)
    assert.equal(assistantTipPage('/sports'), '/sports')
    assert.equal(assistantTipPage('/sports/routine/42'), null)
    assert.equal(assistantTipPage('/tasks(panel:todo/7)'), '/tasks')
    assert.equal(assistantTipPage('/settings'), null)
    assert.equal(assistantTipPage('/now'), null)
  })
})
