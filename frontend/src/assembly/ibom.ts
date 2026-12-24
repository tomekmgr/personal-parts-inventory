import LZString from 'lz-string'
import { readDrawing, type Drawing, type IbomDrawing } from './drawing'

/** One component on the board, as InteractiveHtmlBom lists it. */
export interface Footprint {
  reference: string
  side: 'Top' | 'Bottom'
  /** Most of its pads go through the board, so it is soldered from the other side. */
  throughHole: boolean
  pads: number
  /** The smallest distance between two pads, in mm. */
  pitch: number
  /** The size of its outline, in mm². */
  area: number
}

/** The parts of the file's data that are used here. */
interface PcbData {
  footprints: {
    ref: string
    layer: 'F' | 'B'
    bbox: { size: [number, number] }
    pads: { pos: [number, number]; type?: string }[]
  }[]
  bom: { skipped?: number[] }
}

export interface Board {
  footprints: Footprint[]
  /** Null if the file lacks something that it takes to draw the board. A run works without it. */
  drawing: Drawing | null
}

/** The file isn't an InteractiveHtmlBom page, or one that can't be read. */
export class NotAnIbom extends Error {}

/**
 * Reads the board from an InteractiveHtmlBom page. The page's own scripts are never run.
 * The footprints leave out what the page doesn't list as a part, such as logos.
 */
export function readIbom(html: string): Board {
  const compressed = html.match(/^var pcbdata = JSON\.parse\(LZString\.decompressFromBase64\("([^"]+)"\)\)/m)
  // The data isn't compressed if the user switched that off.
  const plain = html.match(/^var pcbdata = (\{.*\});?\s*$/m)
  const text = compressed ? LZString.decompressFromBase64(compressed[1]!) : plain?.[1]
  if (!text) throw new NotAnIbom()

  let data: PcbData
  try {
    data = JSON.parse(text) as PcbData
    const skipped = new Set(data.bom.skipped)
    const footprints: Footprint[] = data.footprints
      .filter((footprint, index) => footprint.pads.length && !skipped.has(index))
      .map(({ ref, layer, bbox, pads }) => ({
        reference: ref,
        side: layer === 'F' ? 'Top' : 'Bottom',
        throughHole: pads.filter((pad) => pad.type === 'th').length > pads.length / 2,
        pads: pads.length,
        pitch: smallestDistance(pads.map((pad) => pad.pos)),
        area: bbox.size[0] * bbox.size[1],
      }))
    return { footprints, drawing: tryReadDrawing(data) }
  } catch {
    throw new NotAnIbom()
  }
}

function tryReadDrawing(data: PcbData) {
  try {
    return readDrawing(data as unknown as IbomDrawing)
  } catch {
    return null
  }
}

function smallestDistance(points: [number, number][]) {
  let smallest = Infinity
  points.forEach(([x, y], index) => {
    for (const [otherX, otherY] of points.slice(index + 1)) {
      const distance = Math.hypot(x - otherX, y - otherY)
      // Two pads in the same place are the two sides of one pin.
      if (distance > 0.01) smallest = Math.min(smallest, distance)
    }
  })
  return smallest
}
