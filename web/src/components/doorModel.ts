export type Handing = 'left' | 'right'
export type Swing = 'inswing' | 'outswing'

export interface Point {
  x: number
  y: number
}

export interface DoorModelInput {
  /** Which side the latch is on, seen from outside (the hinges are on the other side). */
  handing: Handing
  swing: Swing
  /** Open angle in degrees, clamped to 0 to 90. */
  angle: number
  /** Total slab width and height in drawing units; a double door splits the width in two leaves. */
  slabWidth: number
  slabHeight: number
  double: boolean
  /** Left edge of the closed slab and the y of the threshold, in drawing units. */
  originX: number
  groundY: number
}

export interface Leaf {
  /** Top hinge edge, top latch edge, bottom latch edge, bottom hinge edge. */
  points: Point[]
  hingeSide: Handing
  hingeX: number
  knuckles: Point[]
  handle: Point
  /** Scale of the handle at its depth, so a swung leaf draws it smaller or larger. */
  handleScale: number
  /**
   * Projects a rectangle on the leaf face (u across from the hinge edge, v up from the
   * threshold, both as fractions 0 to 1) to four screen points.
   */
  face: (u0: number, u1: number, v0: number, v1: number) => Point[]
}

export interface DoorModel {
  leaves: Leaf[]
}

/** Distance of the viewer from the door plane; larger is flatter. */
const VIEWER_DISTANCE = 700
const EYE_HEIGHT_FRACTION = 0.75
const KNUCKLE_FRACTIONS = [0.12, 0.5, 0.88]
const HANDLE_HEIGHT_FRACTION = 36 / 80
const HANDLE_INSET = 8

function round(value: number): number {
  return Math.round(value * 100) / 100
}

export function pointsAttribute(points: Point[]): string {
  return points.map((p) => `${p.x},${p.y}`).join(' ')
}

/**
 * Leaf geometry for the swinging-door drawing. The viewer stands outside on the door's axis;
 * an inswing leaf swings away from the viewer, an outswing leaf towards them, and a simple
 * perspective (scale by distance) turns the swung leaf into a polygon.
 */
export function doorModel(input: DoorModelInput): DoorModel {
  const angle = Math.min(90, Math.max(0, input.angle))
  const radians = (angle * Math.PI) / 180
  const centerX = input.originX + input.slabWidth / 2
  const eyeY = input.groundY - input.slabHeight * EYE_HEIGHT_FRACTION
  const depthSign = input.swing === 'inswing' ? 1 : -1
  const leafWidth = input.double ? input.slabWidth / 2 : input.slabWidth

  function build(leftEdge: number, hingeSide: Handing): Leaf {
    const hingeX = hingeSide === 'left' ? leftEdge : leftEdge + leafWidth
    const direction = hingeSide === 'left' ? 1 : -1

    function scaleAt(u: number): number {
      const z = depthSign * u * leafWidth * Math.sin(radians)
      return VIEWER_DISTANCE / (VIEWER_DISTANCE + z)
    }

    function project(u: number, v: number): Point {
      const along = u * leafWidth
      const x = hingeX + direction * along * Math.cos(radians)
      const y = input.groundY - v * input.slabHeight
      const scale = scaleAt(u)
      return {
        x: round(centerX + (x - centerX) * scale),
        y: round(eyeY + (y - eyeY) * scale),
      }
    }

    const handleU = 1 - HANDLE_INSET / leafWidth
    return {
      points: [project(0, 1), project(1, 1), project(1, 0), project(0, 0)],
      hingeSide,
      hingeX,
      knuckles: KNUCKLE_FRACTIONS.map((v) => project(0, v)),
      handle: project(handleU, HANDLE_HEIGHT_FRACTION),
      handleScale: round(scaleAt(handleU)),
      face: (u0, u1, v0, v1) => [
        project(u0, v1),
        project(u1, v1),
        project(u1, v0),
        project(u0, v0),
      ],
    }
  }

  if (input.double) {
    return {
      leaves: [build(input.originX, 'left'), build(input.originX + leafWidth, 'right')],
    }
  }
  return { leaves: [build(input.originX, input.handing === 'right' ? 'left' : 'right')] }
}

export type PartKind =
  'slab' | 'frame' | 'hinges' | 'handle' | 'fire' | 'glass' | 'weatherstrip' | 'generic'

const PREFIX_KINDS: [string, PartKind][] = [
  ['SLAB-', 'slab'],
  ['FRAME-', 'frame'],
  ['HINGE-', 'hinges'],
  ['BORE-', 'handle'],
  ['FIRE-', 'fire'],
  ['GLS-', 'glass'],
  ['WSTRIP-', 'weatherstrip'],
]

/** Which drawing a SKU gets; anything unknown is drawn as a generic box. */
export function partKind(sku: string): PartKind {
  return PREFIX_KINDS.find(([prefix]) => sku.startsWith(prefix))?.[1] ?? 'generic'
}
