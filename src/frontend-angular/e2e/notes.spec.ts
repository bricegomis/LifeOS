import { expect, type Page, test } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const NOW = new Date('2026-12-23T09:00:00Z')
const EAU = '3f2a8b1c-0000-4000-8000-000000000001'
const TOIT = '3f2a8b1c-0000-4000-8000-000000000002'
interface Written { title: string | null, content: string | null, icon: string | null, tags: string[], version: number, id?: string, inbox?: boolean, parentId?: string }

/** The Notes endpoints in memory (ADR 0046): the versions are checked as the real API does. */
class NotesApi extends FakeApi {
  readonly notes = new Map<string, Record<string, unknown> & { id: string, title: string, content: string, version: number }>()

  add(id: string, title: string, content: string, more: Record<string, unknown> = {}): void {
    this.notes.set(id, {
      id, parentId: null, title, name: title || content.split('\n')[0] || 'Sans titre', content, icon: null, tags: [], isFavorite: false, isInbox: false, archivedAt: null,
      projectId: null, excerpt: null, wantsLinkTitle: false, version: 1, createdAt: '2026-12-14T10:00:00Z', updatedAt: '2026-12-23T07:03:00Z',
      ancestors: [], children: [], backlinks: [], files: [], ...more,
    })
    this.on(`GET /api/notes/pages/${id}`, () => ({ status: 200, body: this.read(id) }))
    this.on(`PUT /api/notes/pages/${id}`, body => {
      const text = body as Written
      const note = this.notes.get(id)!
      if (text.version !== note.version) return { status: 409, body: { title: 'Cet élément a été modifié ailleurs. Actualise puis réessaie.' } }
      Object.assign(note, { title: text.title, name: text.title, content: text.content, icon: text.icon, tags: text.tags, version: note.version + 1 })
      return { status: 200, body: this.read(id) }
    })
  }

  private read(id: string): unknown {
    const note = this.notes.get(id)!
    return { ...note, links: [...this.notes.values()].filter(other => note.content.includes(other.id)).map(({ id: link, name, icon }) => ({ id: link, name, icon, isArchived: false })) }
  }
}

async function open(page: Page, path: string): Promise<NotesApi> {
  const api = new NotesApi()
  api.on('GET /api/households/usages', () => ({ status: 200, body: { disabled: [], chosen: true } }))
  api.on('GET /api/notes/pages', (_body, query) => {
    const words = (query.get('query') ?? '').toLowerCase()
    return { status: 200, body: [...api.notes.values()].filter(note => `${note.title} ${note.content}`.toLowerCase().includes(words)) }
  })
  api.on('POST /api/notes/pages', body => {
    const note = body as Written
    const id = note.id ?? '3f2a8b1c-0000-4000-8000-000000000009'
    if (!api.notes.has(id)) api.add(id, note.title ?? '', note.content ?? '', { isInbox: note.inbox ?? false })
    return { status: 201, body: api.notes.get(id) }
  })
  api.add(EAU, 'Filtration d’eau', `Voir [[${TOIT}|Ancien nom]] et [[Chauffage]].\n\n- [x] Porte-filtre\n- [ ] Lampe UV\n\n| Pièce | Page |\n| --- | --- |\n| Vis | [[${TOIT}|Toit]] |\n\n`
    + '<script>window.hacked = true</script><img src=x onerror="window.hacked = true">\n\n[clic](javascript:window.hacked=true)\n\n<details>\n<summary>Mesures</summary>\n\nDébit : 12 L\n\n</details>',
  { icon: '💧', tags: ['chalet'], isFavorite: true })
  api.add(TOIT, 'Matériel toiture', 'Bande d’étanchéité', { parentId: EAU })
  await page.clock.setFixedTime(NOW)
  await api.install(page)
  await signIn(page, NOW, 60)
  await page.goto(`/#${path}`)
  return api
}

const text = (page: Page) => page.getByRole('textbox', { name: 'Contenu en Markdown' })

test.describe('on the phone', () => {
  test.use({ viewport: { width: 375, height: 740 }, hasTouch: true })

  test('an idea is noted from any page, then opened', async ({ page }) => {
    const api = await open(page, '/tasks')
    await page.getByRole('button', { name: 'Noter', exact: true }).click()
    await expect(page.getByRole('textbox', { name: 'Ta note' })).toBeFocused()
    await page.keyboard.type('Poêle bouilleur d’occasion')
    await page.getByRole('button', { name: 'Ajouter', exact: true }).click()
    await expect(page.getByText('Note ajoutée dans « À trier »')).toBeVisible()
    expect([...api.notes.values()].at(-1)).toMatchObject({ content: 'Poêle bouilleur d’occasion', isInbox: true })
    await page.getByRole('button', { name: 'Ouvrir' }).click()
    await expect(page.locator('app-note-view')).toHaveText('Poêle bouilleur d’occasion')
  })

  test('a note written without network leaves once, when it is back', async ({ page }) => {
    const api = await open(page, '/tasks')
    await expect(page.getByRole('button', { name: 'Noter', exact: true })).toBeVisible()
    await page.waitForTimeout(2500)
    api.offline = true
    await page.getByRole('button', { name: 'Noter', exact: true }).click()
    await page.keyboard.type('Idée du train')
    await page.getByRole('button', { name: 'Ajouter', exact: true }).click()
    await expect(page.locator('.offline-banner')).toContainText('1 note en attente')
    api.offline = false
    await page.evaluate(() => window.dispatchEvent(new Event('online')))
    await expect(page.locator('.offline-banner')).toHaveCount(0)
    expect([...api.notes.values()].filter(note => note.content === 'Idée du train')).toHaveLength(1)
  })

  test('the list leads to a page, and back', async ({ page }) => {
    await open(page, '/notes')
    await page.getByRole('link', { name: 'Matériel toiture' }).click()
    await expect(page.locator('app-note-view')).toHaveText('Bande d’étanchéité')
    await expect(page.getByRole('searchbox', { name: 'Rechercher dans les notes' })).toBeHidden()
    await page.getByRole('button', { name: 'Retour' }).click()
    await expect(page.getByRole('searchbox', { name: 'Rechercher dans les notes' })).toBeVisible()
  })
})

test('a page shows its links and boxes, and runs nothing written in it', async ({ page }) => {
  const api = await open(page, `/notes/page/${EAU}`)
  const view = page.locator('app-note-view')
  await expect(view.locator('a.wiki').first()).toHaveText('Matériel toiture')
  await expect(view.locator('td a.wiki')).toHaveText('Matériel toiture')
  await expect(view.locator('a.is-missing')).toHaveText('Chauffage (à créer)')
  await expect(view.locator('script, img, a[href^="javascript"]')).toHaveCount(0)
  expect(await page.evaluate(() => (window as unknown as { hacked?: boolean }).hacked)).toBeUndefined()
  await expect(view.getByText('Débit : 12 L')).toBeHidden()
  await view.getByText('Mesures').click()
  await expect(view.getByText('Débit : 12 L')).toBeVisible()

  await view.getByRole('checkbox', { name: 'Lampe UV' }).click()
  await expect.poll(() => api.notes.get(EAU)!.content).toContain('- [x] Lampe UV')
  await expect(view.getByRole('checkbox', { name: 'Lampe UV' })).toBeChecked()
  await expect(view.getByText('Débit : 12 L')).toBeVisible()

  await view.locator('a.is-missing').click()
  await expect(page.getByRole('textbox', { name: 'Titre', exact: true })).toHaveValue('Chauffage')
})

test('a page saves itself while it is written, and links another one', async ({ page }) => {
  const api = await open(page, `/notes/page/${TOIT}`)
  await page.getByRole('button', { name: 'Modifier' }).click()
  await text(page).click()
  await page.keyboard.press('Control+End')
  await page.keyboard.type(' et vis. Voir [[filtr')
  await page.getByRole('option', { name: /Filtration d’eau/ }).click()
  await expect(text(page)).toHaveText('Bande d’étanchéité et vis. Voir [[Filtration d’eau]]')
  await expect.poll(() => api.notes.get(TOIT)!.content).toBe(`Bande d’étanchéité et vis. Voir [[${EAU}|Filtration d’eau]]`)
  await expect(page.getByText('Enregistré', { exact: true })).toBeVisible()
  await expect(page.locator('app-note-view a.wiki')).toHaveText('💧 Filtration d’eau')

  await page.getByRole('button', { name: 'Gras' }).click()
  await page.keyboard.type('important')
  await page.getByRole('button', { name: 'Terminé' }).click()
  await expect(page.locator('app-note-view strong')).toHaveText('important')
  await expect.poll(() => api.notes.get(TOIT)!.content).toContain('**important**')
})

test('a change made elsewhere is never overwritten', async ({ page }) => {
  const api = await open(page, `/notes/page/${TOIT}`)
  await page.getByRole('button', { name: 'Modifier' }).click()
  Object.assign(api.notes.get(TOIT)!, { content: 'Écrit sur le téléphone', version: 2 })
  await text(page).click()
  await page.keyboard.press('Control+End')
  await page.keyboard.type(' et vis')
  await expect(page.getByText('Cette page a été modifiée ailleurs')).toBeVisible()
  expect(api.notes.get(TOIT)!.content).toBe('Écrit sur le téléphone')
  // Closed without choosing: the text comes back, with the question.
  await page.reload()
  await expect(page.getByText('Cette page a été modifiée ailleurs')).toBeVisible()
  await page.getByRole('button', { name: 'Garder les deux' }).click()
  await expect.poll(() => api.notes.get(TOIT)!.content).toBe('Bande d’étanchéité et vis\n\n---\n\n**Version modifiée ailleurs**\n\nÉcrit sur le téléphone')
  await expect(page.getByText('Cette page a été modifiée ailleurs')).toHaveCount(0)
})

test('a picture and a PDF are added, shown and deleted', async ({ page }) => {
  const api = await open(page, `/notes/page/${TOIT}`)
  const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64')
  const files = [
    { id: '3f2a8b1c-0000-4000-8000-0000000000f1', name: 'Pompe.png', contentType: 'image/png', size: 70, path: 'files/3f2a8b1c-0000-4000-8000-0000000000f1' },
    { id: '3f2a8b1c-0000-4000-8000-0000000000f2', name: 'Devis.pdf', contentType: 'application/pdf', size: 2_400_000, path: 'files/3f2a8b1c-0000-4000-8000-0000000000f2' },
  ]
  const kept = api.notes.get(TOIT)!['files'] as unknown[]
  api.on(`POST /api/notes/pages/${TOIT}/files`, () => { const file = files[kept.length]!; kept.push(file); return { status: 201, body: file } })
  api.on(`GET /api/notes/files/${files[0]!.id}`, () => ({ status: 200, file: { type: 'image/png', bytes: png } }))
  api.on(`DELETE /api/notes/files/${files[1]!.id}`, () => { kept.pop(); return { status: 204 } })

  await page.getByRole('button', { name: 'Modifier' }).click()
  await text(page).click()
  await page.keyboard.press('Control+End')
  await page.locator('app-note-editor input[type=file]').setInputFiles([
    { name: 'Pompe.png', mimeType: 'image/png', buffer: png }, { name: 'Devis.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7') },
    { name: 'virus.html', mimeType: 'text/html', buffer: Buffer.from('<script>') },
  ])
  await expect(page.getByText('Une note accepte les images et les PDF.')).toBeVisible()
  await expect.poll(() => api.notes.get(TOIT)!.content.trim()).toBe(`Bande d’étanchéité\n\n![Pompe](${files[0]!.path})\n\n[Devis.pdf](${files[1]!.path})`)
  await expect(text(page)).toHaveText('Bande d’étanchéité![Pompe][Devis.pdf]')
  await expect(page.getByRole('button', { name: 'Pompe', exact: true })).toHaveAttribute('src', /^blob:/)

  await page.getByRole('button', { name: 'Terminé' }).click()
  await expect(page.getByText('2,4 Mo')).toBeVisible()
  await page.locator('app-note-view img').click()
  await expect(page.locator('app-image-viewer img')).toHaveAttribute('src', /^blob:/)
  await page.getByRole('button', { name: 'Fermer', exact: true }).click()
  await page.getByRole('button', { name: 'Supprimer Devis.pdf' }).click()
  await page.getByRole('button', { name: 'Supprimer', exact: true }).click()
  await expect(page.getByText('2,4 Mo')).toHaveCount(0)
})
