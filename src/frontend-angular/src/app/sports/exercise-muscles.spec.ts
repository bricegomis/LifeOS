import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { BACK_PATHS, FRONT_PATHS } from './exercise-muscle-paths.ts'
import {
  byMuscles, cardTags, pickExercises, proposalEffect, proposalTarget, cycleMuscle, emptyFilters, heatLevel, idleZones, matchesFilters, MUSCLES, muscleOfPath, selectionChips, textLines,
  toggleMuscle, toggleZone, weekHeat, youtubeEmbed, ZONES,
} from './exercise-muscles.ts'
import { emptyExerciseDraft } from './routine-format.ts'
import type { ExerciseDto } from './sports.models.ts'

const base = { ...emptyExerciseDraft(), instructions: null, indications: null, precautions: null, homeAlternative: null, videoUrl: null }
const exercise = (id: string, name: string, more: Partial<ExerciseDto>): ExerciseDto => ({
  ...base, id, name, hasImage: false, isArchived: false, measureLocked: false, photos: [], catalogId: null, shared: false, ...more,
})
const rotation = exercise('r', 'Rotation externe', { primaryMuscles: ['deltoid-rear'], secondaryMuscles: ['traps-mid'], kind: 'strength', equipment: ['band'] })
const plank = exercise('p', 'Planche', { primaryMuscles: ['abs-upper', 'abs-lower'], secondaryMuscles: ['shoulder-front'], kind: 'core', contraction: 'isometric' })
const press = exercise('l', 'Presse à cuisses', { primaryMuscles: ['quads'], atHome: false, atGym: true, equipment: ['machine'], level: 'beginner' })

describe('exercise muscles (ADR 0028)', () => {
  it('picks exercises for a routine by words, the household\'s first, without archived or excluded ones', () => {
    const band = exercise('b', 'Rotation externe à l’élastique', { shared: true })
    const old = exercise('o', 'Rotation ancienne', { isArchived: true })
    const all = [band, rotation, plank, press, old]
    assert.deepEqual(pickExercises(all, 'rotation EXTERNE', new Set(['r']), new Set()).map(e => e.id), ['r', 'b'])
    assert.deepEqual(pickExercises(all, 'elastique', new Set(), new Set()).map(e => e.id), ['b'])
    const t2b = exercise('t', 'Toes to bar', { aliases: ['T2B', 'TTB'], kind: 'crossfit' })
    assert.deepEqual(pickExercises([...all, t2b], 't2b', new Set(), new Set()).map(e => e.id), ['t'])
    assert.deepEqual([t2b, rotation].filter(e => matchesFilters(e, { ...emptyFilters(), query: 'ttb' })).map(e => e.id), ['t'])
    assert.deepEqual(pickExercises(all, '', new Set(['l']), new Set(['p'])).map(e => e.id), ['l', 'r', 'b'])
    assert.equal(pickExercises(all, '', new Set(), new Set(), 2).length, 2)
  })

  it('has 36 muscles in 16 zones, each drawn on the silhouette', () => {
    assert.equal(ZONES.length, 16)
    assert.deepEqual(ZONES.flatMap(zone => zone.muscles).sort(), Object.keys(MUSCLES).sort())
    const drawn = new Set([...FRONT_PATHS, ...BACK_PATHS].map(([id]) => muscleOfPath(id)).filter(Boolean))
    assert.equal(drawn.size, 36)
    assert.equal(muscleOfPath('biceps-left'), 'biceps')
    assert.equal(muscleOfPath('head'), null)
  })

  it('selects a whole zone or one muscle, and shows a zone chip only when it is whole', () => {
    const shoulders = ZONES.find(zone => zone.code === 'shoulders')!
    let selected = toggleZone(new Set(), shoulders)
    assert.deepEqual(selectionChips(selected), [{ label: 'Épaules', muscles: ['shoulder-front', 'shoulder-side', 'deltoid-rear'] }])
    selected = toggleMuscle(selected, 'shoulder-front')
    assert.deepEqual(selectionChips(selected).map(chip => chip.label), ['Deltoïde latéral', 'Deltoïde postérieur'])
    assert.equal(toggleZone(toggleZone(new Set(), shoulders), shoulders).size, 0)
  })

  it('cycles a muscle on the edit silhouette: primary, secondary, none', () => {
    let card = cycleMuscle([], [], 'quads')
    assert.deepEqual(card, { primary: ['quads'], secondary: [] })
    card = cycleMuscle(card.primary, card.secondary, 'quads')
    assert.deepEqual(card, { primary: [], secondary: ['quads'] })
    assert.deepEqual(cycleMuscle(card.primary, card.secondary, 'quads'), { primary: [], secondary: [] })
  })

  it('counts a set fully for a primary muscle and half for a secondary one', () => {
    const heat = weekHeat([rotation, plank], [{ exerciseId: 'r', sets: 6 }, { exerciseId: 'gone', sets: 9 }])
    assert.equal(heat['deltoid-rear'], 6)
    assert.equal(heat['traps-mid'], 3)
    assert.deepEqual([0, 1, 3, 6, 10].map(heatLevel), [0, 1, 2, 3, 4])
    assert.ok(idleZones(heat).includes('Abdominaux'))
    assert.ok(!idleZones(heat).includes('Épaules'))
  })

  it('lists exercises where a chosen muscle is primary, then those where it is secondary', () => {
    const { primary, secondary } = byMuscles([press, plank, rotation], new Set(['shoulder-front', 'deltoid-rear']))
    assert.deepEqual(primary.map(e => e.id), ['r'])
    assert.deepEqual(secondary.map(e => e.id), ['p'])
  })

  it('filters by name without accents, place, type, contraction, equipment and level', () => {
    const all = [rotation, plank, press]
    const pick = (f: Partial<ReturnType<typeof emptyFilters>>) => all.filter(e => matchesFilters(e, { ...emptyFilters(), ...f })).map(e => e.id)
    assert.deepEqual(pick({ query: 'PRESSE A' }), ['l'])
    assert.deepEqual(pick({ where: 'gym' }), ['l'])
    assert.deepEqual(pick({ where: 'home' }), ['r', 'p'])
    assert.deepEqual(pick({ kinds: new Set(['core']) }), ['p'])
    assert.deepEqual(pick({ contraction: 'isometric' }), ['p'])
    assert.deepEqual(pick({ equipment: 'band' }), ['r'])
    assert.deepEqual(pick({ level: 'beginner' }), ['l'])
    assert.deepEqual(cardTags(plank), ['Gainage', 'Isométrique'])
  })

  it('plays YouTube links in the card and leaves other links outside', () => {
    assert.equal(youtubeEmbed('https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=3'), 'https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ')
    assert.equal(youtubeEmbed('https://youtu.be/dQw4w9WgXcQ'), 'https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ')
    assert.equal(youtubeEmbed('https://youtube.com/shorts/dQw4w9WgXcQ'), 'https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ')
    assert.equal(youtubeEmbed('https://vimeo.com/123'), null)
    assert.equal(youtubeEmbed('http://youtu.be/dQw4w9WgXcQ'), null)
    assert.deepEqual(textLines(' Un \n\n Deux '), ['Un', 'Deux'])
  })

  it('describes a proposal and its targets', () => {
    assert.equal(proposalTarget({ sets: 3, target: 45, measure: 'hold', perSide: true, loadKg: 2.5 }), '3 × 45 s par côté à 2,5 kg')
    assert.equal(proposalTarget({ sets: 2, target: 12, measure: 'reps', perSide: false, loadKg: null }), '2 × 12 rép.')
    assert.equal(proposalEffect({ routineId: null, routineName: 'Récup course', days: [2, 4, 6], moment: 'soir', lines: [{}, {}] as never }),
      'Nouvelle routine « Récup course » · mar, jeu, sam · soir · 2 exercices')
    assert.equal(proposalEffect({ routineId: 'r', routineName: 'Dos', days: [], moment: null, lines: [{}] as never }), 'Ajout de 1 exercice à « Dos », dès aujourd’hui')
  })
})
