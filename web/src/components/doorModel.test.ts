import { describe, expect, it } from 'vitest'
import { doorModel, pointsAttribute, type DoorModelInput } from './doorModel'

const base: DoorModelInput = {
  handing: 'right',
  swing: 'inswing',
  angle: 0,
  slabWidth: 108,
  slabHeight: 240,
  double: false,
  originX: 100,
  groundY: 380,
}

describe('doorModel', () => {
  it('draws a closed right-hand door as a plain rectangle hinged on the left', () => {
    const [leaf] = doorModel(base).leaves
    expect(leaf.points).toEqual([
      { x: 100, y: 140 },
      { x: 208, y: 140 },
      { x: 208, y: 380 },
      { x: 100, y: 380 },
    ])
    expect(leaf.hingeSide).toBe('left')
    expect(leaf.hingeX).toBe(100)
    expect(leaf.knuckles).toHaveLength(3)
    expect(leaf.knuckles.every((k) => k.x === 100)).toBe(true)
    expect(leaf.handle.x).toBe(200)
    expect(leaf.handleScale).toBe(1)
  })

  it('hinges a left-hand door on the right and puts the handle on the left', () => {
    const [leaf] = doorModel({ ...base, handing: 'left' }).leaves
    expect(leaf.hingeSide).toBe('right')
    expect(leaf.hingeX).toBe(208)
    expect(leaf.knuckles.every((k) => k.x === 208)).toBe(true)
    expect(leaf.handle.x).toBe(108)
  })

  it('swings an inswing leaf away from the viewer so its free edge shrinks', () => {
    const [closed] = doorModel(base).leaves
    const [open] = doorModel({ ...base, angle: 90 }).leaves
    const hingeHeight = open.points[3].y - open.points[0].y
    const freeHeight = open.points[2].y - open.points[1].y
    expect(open.points[0].x).toBe(100)
    expect(freeHeight).toBeLessThan(hingeHeight)
    expect(open.points[1].x).toBeGreaterThan(100)
    expect(open.points[1].x).toBeLessThan(closed.points[1].x)
    expect(open.handleScale).toBeLessThan(1)
  })

  it('swings an outswing leaf towards the viewer so its free edge grows', () => {
    const [open] = doorModel({ ...base, swing: 'outswing', angle: 90 }).leaves
    const freeHeight = open.points[2].y - open.points[1].y
    const hingeHeight = open.points[3].y - open.points[0].y
    expect(freeHeight).toBeGreaterThan(hingeHeight)
    expect(open.handleScale).toBeGreaterThan(1)
  })

  it('opens a left-hand leaf towards the left edge', () => {
    const [open] = doorModel({ ...base, handing: 'left', angle: 90 }).leaves
    expect(open.hingeX).toBe(208)
    expect(open.points[1].x).toBeLessThan(208)
    expect(open.points[1].x).toBeGreaterThan(100)
  })

  it('clamps the angle to 0 to 90', () => {
    expect(doorModel({ ...base, angle: 200 }).leaves[0].points).toEqual(
      doorModel({ ...base, angle: 90 }).leaves[0].points,
    )
    expect(doorModel({ ...base, angle: -5 }).leaves[0].points).toEqual(
      doorModel(base).leaves[0].points,
    )
  })

  it('splits a double door into two leaves hinged on the outer edges', () => {
    const { leaves } = doorModel({ ...base, double: true })
    expect(leaves).toHaveLength(2)
    expect(leaves[0].hingeSide).toBe('left')
    expect(leaves[0].points[1].x).toBe(154)
    expect(leaves[1].hingeSide).toBe('right')
    expect(leaves[1].hingeX).toBe(208)
    expect(leaves[1].points[1].x).toBe(154)
    const open = doorModel({ ...base, double: true, angle: 90 }).leaves
    expect(open[0].points[1].x).toBeGreaterThan(100)
    expect(open[1].points[1].x).toBeLessThan(208)
  })

  it('projects a face rectangle onto the leaf', () => {
    const [leaf] = doorModel(base).leaves
    expect(leaf.face(0.25, 0.75, 0.5, 1)).toEqual([
      { x: 127, y: 140 },
      { x: 181, y: 140 },
      { x: 181, y: 260 },
      { x: 127, y: 260 },
    ])
  })

  it('formats polygon points for an svg attribute', () => {
    expect(
      pointsAttribute([
        { x: 1, y: 2 },
        { x: 3.5, y: 4 },
      ]),
    ).toBe('1,2 3.5,4')
  })
})
