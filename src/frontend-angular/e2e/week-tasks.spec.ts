import { devices, expect, type Locator, type Page, test } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const MONDAY = '2026-12-21'
const now = new Date(`${MONDAY}T09:00:00+01:00`)
const HOUR = 64

const task = (over: Record<string, unknown>) => ({
  kind: 'todo', id: 't1', title: 'Laverie', date: MONDAY, at: '15:00:00', durationMinutes: 75, remindMinutesBefore: 0, state: 'open', canTick: true, passId: null,
  private: false, main: true, ...over,
})
const session = {
  id: 's1', date: MONDAY, start: '15:30:00', end: '16:15:00', durationMinutes: 45, sport: 'running', sportLabel: 'Course à pied', templateId: null, templateName: null, routineId: null,
  routineName: null, distanceKm: null, note: null, remindMinutesBefore: null, state: 'planned', doneBy: null, doneSession: null, notDoneReason: null, proposalId: null, refuseReason: null,
  mealOverlaps: [], workday: null,
}

/** The Semainier with a timed todo over a session, a todo and a routine without a time, and what is written to Tasks. */
async function openWeek(page: Page, tasks = [task({}), task({ id: 't2', title: 'Appeler le garage', at: null, durationMinutes: null }),
  task({ kind: 'routine', id: 'r1', title: 'Arroser les plantes', at: null, durationMinutes: null })]): Promise<{ call: string, body: unknown }[]> {
  const api = new FakeApi()
  const writes: { call: string, body: unknown }[] = []
  api.on('GET /api/households/usages', () => ({ status: 200, body: { disabled: [], chosen: true } }))
  api.on(`GET /api/planning/sport-weeks/${MONDAY}`, () => ({ status: 404 }))
  api.on('GET /api/households/members', () => ({ status: 200, body: { memberProfiles: [] } }))
  api.on('GET /api/planning/sessions', () => ({ status: 200, body: [session] }))
  api.on('GET /api/planning/tasks', () => ({ status: 200, body: tasks }))
  api.on('GET /api/tasks/todos/t1', () => ({ status: 200, body: { notes: 'Jetons dans le tiroir', priority: 'high', tags: ['maison'], projectId: null } }))
  api.on('GET /api/sport/catalog', () => ({ status: 200, body: { sports: [{ code: 'running', label: 'Course à pied', hasDistance: true }], today: MONDAY } }))
  page.on('request', request => {
    if (['POST', 'PUT', 'DELETE'].includes(request.method()) && request.url().includes('/api/tasks/')) {
      writes.push({ call: `${request.method()} ${new URL(request.url()).pathname}`, body: request.postDataJSON() })
    }
  })
  await page.clock.setFixedTime(now)
  await api.install(page)
  await signIn(page, now, 60)
  await page.goto('/#/planning')
  await expect(page.locator('.block.task').first()).toBeVisible()
  return writes
}

async function boxOf(target: Locator): Promise<{ x: number, y: number, width: number, height: number }> {
  await target.scrollIntoViewIfNeeded()
  return (await target.boundingBox())!
}
async function drag(page: Page, from: { x: number, y: number }, to: { x: number, y: number }): Promise<void> {
  await page.mouse.move(from.x, from.y)
  await page.mouse.down()
  await page.mouse.move((from.x + to.x) / 2, (from.y + to.y) / 2, { steps: 4 })
  await page.mouse.move(to.x, to.y, { steps: 4 })
  await page.mouse.up()
}

test.describe('computer', () => {
  test.use({ viewport: { width: 1280, height: 1200 } })

  test('a task is ticked in place, and says what it overlaps', async ({ page }) => {
    const writes = await openWeek(page)
    await expect(page.getByRole('group', { name: '15:00 – 16:15, Laverie, chevauche la séance « Course à pied » (15:30–16:15)' })).toBeVisible()
    await page.getByRole('button', { name: 'Cocher « Laverie »' }).click()
    await expect.poll(() => writes.map(w => w.call)).toEqual(['POST /api/tasks/todos/t1/complete'])
    await page.getByRole('button', { name: 'Cocher « Arroser les plantes »' }).click()
    await expect.poll(() => writes.map(w => w.call)).toContain('POST /api/tasks/routines/r1/done')
    await expect(page.locator('mat-dialog-container')).toHaveCount(0)
  })

  test('a task is dragged to another day and time', async ({ page }) => {
    const writes = await openWeek(page)
    const column = await boxOf(page.locator('.day-col').first())
    const block = await boxOf(page.locator('.block.task').first())
    const from = { x: block.x + block.width / 2, y: block.y + block.height / 2 }
    await drag(page, from, { x: from.x + column.width, y: from.y + HOUR })
    await expect.poll(() => writes).toEqual([{ call: 'POST /api/tasks/todos/t1/move', body: { dueOn: '2026-12-22', dueAt: '16:00:00' } }])
  })

  test('a task without a time is pulled from the strip onto an hour, a routine is not', async ({ page }) => {
    const writes = await openWeek(page)
    const strip = page.locator('app-day-strip').first()
    const routine = await boxOf(strip.getByText('Arroser les plantes'))
    // Read without scrolling, the column being taller than the screen: 10:00, the calendar starting at 6:00.
    const wednesday = (await page.locator('.day-col').nth(2).boundingBox())!
    const target = { x: wednesday.x + 30, y: wednesday.y + 4 * HOUR + 2 }
    await drag(page, { x: routine.x + 10, y: routine.y + 5 }, target)
    const todo = await boxOf(strip.getByText('Appeler le garage'))
    await drag(page, { x: todo.x + 10, y: todo.y + 5 }, target)
    await expect.poll(() => writes).toEqual([{ call: 'POST /api/tasks/todos/t2/move', body: { dueOn: '2026-12-23', dueAt: '10:00:00' } }])
    await expect(page.locator('mat-dialog-container')).toHaveCount(0)
  })

  test('the window changes a task and keeps its other fields', async ({ page }) => {
    const writes = await openWeek(page)
    await page.locator('.block.task').first().getByText('Laverie').click()
    const dialog = page.locator('mat-dialog-container')
    await expect(dialog.getByText('Cette tâche chevauche la séance « Course à pied »')).toBeVisible()
    await dialog.getByLabel('Début').fill('17:00')
    await expect(dialog.getByText('Cette tâche chevauche')).toHaveCount(0)
    await dialog.getByRole('switch', { name: 'Privé' }).click()
    await expect(dialog.getByText('Dans Outlook : « Occupé »')).toBeVisible()
    await dialog.getByRole('button', { name: 'Enregistrer' }).click()
    await expect.poll(() => writes).toEqual([{ call: 'PUT /api/tasks/todos/t1', body: {
      title: 'Laverie', notes: 'Jetons dans le tiroir', priority: 'high', tags: ['maison'], projectId: null, dueOn: MONDAY, dueAt: '17:00:00', durationMinutes: 75, remindMinutesBefore: 0, private: true,
    } }])
  })

  test('a click on an empty time adds a task there', async ({ page }) => {
    const writes = await openWeek(page)
    const slots = await boxOf(page.locator('.slots').nth(3))
    await page.mouse.click(slots.x + 20, slots.y + 5 * HOUR + 2)
    await page.getByRole('menuitem', { name: 'Tâche' }).click()
    const dialog = page.locator('mat-dialog-container')
    await expect(dialog.getByLabel('Début')).toHaveValue('11:00')
    await dialog.getByLabel('Titre').fill('Coiffeur')
    await dialog.getByRole('button', { name: 'Ajouter' }).click()
    await expect.poll(() => writes).toEqual([{ call: 'POST /api/tasks/todos', body: {
      title: 'Coiffeur', notes: null, priority: 'normal', tags: [], projectId: null, dueOn: '2026-12-24', dueAt: '11:00:00', durationMinutes: null, remindMinutesBefore: 0, private: false,
    } }])
  })

  test('a late evening task opens the hours it needs', async ({ page }) => {
    await openWeek(page, [task({ at: '22:30:00', durationMinutes: 45 })])
    await expect(page.locator('.hours')).toContainText('24 h')
    await expect(page.locator('.hours')).toContainText('6 h')
  })
})

test.describe('phone', () => {
  const { defaultBrowserType: _, ...iphone } = devices['iPhone 13']
  test.use(iphone)

  test('the day shows its strip above the hours, and a long press pulls a task onto one', async ({ page }) => {
    const writes = await openWeek(page)
    await expect(page.getByText('Dans la journée')).toBeVisible()
    const row = page.locator('app-day-strip .row').first()
    const from = await boxOf(row.getByText('Appeler le garage'))
    const strip = (await page.locator('app-day-strip').boundingBox())!
    // Playwright has no finger drag: the pointer events of one, held in place first.
    const fire = (type: string, x: number, y: number) => page.evaluate(([t, px, py]) => {
      const target = t === 'pointerdown' ? document.elementFromPoint(px as number, py as number)! : window
      target.dispatchEvent(new PointerEvent(t as string, { bubbles: true, clientX: px as number, clientY: py as number, pointerType: 'touch', button: 0 }))
    }, [type, x, y] as const)
    await fire('pointerdown', from.x + 10, from.y + 5)
    await expect(row).toHaveClass(/is-dragging/)
    await fire('pointermove', from.x + 60, strip.y + strip.height + 80)
    await expect(page.locator('.ghost, .slot-ghost').first()).toBeVisible()
    await fire('pointerup', from.x + 60, strip.y + strip.height + 80)
    await expect.poll(() => writes.map(w => w.call)).toEqual(['POST /api/tasks/todos/t2/move'])
    expect((writes[0]!.body as { dueOn: string, dueAt: string }).dueOn).toBe(MONDAY)
    expect((writes[0]!.body as { dueAt: string }).dueAt).toMatch(/^\d{2}:(00|15|30|45):00$/)
  })
})
