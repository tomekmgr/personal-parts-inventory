/** The picture of a board, as it is saved with a run. All lengths are in mm, seen from the top. */
export interface Drawing {
  box: { x: number; y: number; width: number; height: number }
  outline: Shape[]
  silkscreen: Record<Side, Shape[]>
  parts: DrawnPart[]
}

export type Side = 'Top' | 'Bottom'

/** An SVG path. It is filled if it has no line width. */
export interface Shape {
  path: string
  line?: number
  transform?: string
}

export interface DrawnPart {
  reference: string
  side: Side
  /** The rectangle around the part. */
  box: { transform: string; width: number; height: number }
  pads: { shape: Shape; sides: Side[]; hole?: Shape; first?: boolean }[]
}

type Point = [number, number]

/** A line, circle, polygon or text in an iBOM file. */
interface IbomShape {
  type?: string
  svgpath?: string
  polygons?: Point[][]
  start?: Point
  end?: Point
  cpa?: Point
  cpb?: Point
  radius?: number
  startangle?: number
  endangle?: number
  pos?: Point
  angle?: number
  width?: number
  thickness?: number
  filled?: number
  /** Set on the text that shows the part's value, such as "10k". */
  val?: number
}

interface IbomPad {
  pos: Point
  angle?: number
  offset?: Point
  size: Point
  shape: string
  radius?: number
  svgpath?: string
  polygons?: Point[][]
  layers: string[]
  type: string
  drillsize?: Point
  drillshape?: string
  pin1?: number
}

export interface IbomDrawing {
  edges_bbox: { minx: number; miny: number; maxx: number; maxy: number }
  edges: IbomShape[]
  drawings: { silkscreen: Record<'F' | 'B', IbomShape[]> }
  footprints: {
    ref: string
    layer: 'F' | 'B'
    bbox: { pos: Point; relpos: Point; size: Point; angle: number }
    pads: IbomPad[]
    drawings?: { layer: string; drawing: IbomShape }[]
  }[]
}

const round = (value: number) => Math.round(value * 1000) / 1000
const at = ([x, y]: Point) => `${round(x)} ${round(y)}`
/** Angles in iBOM files run the other way than in SVG. */
const placed = (pos: Point, angle = 0) => `translate(${at(pos)})${angle ? ` rotate(${round(-angle)})` : ''}`

const polygonPath = (polygons: Point[][]) => polygons.map((points) => `M${points.map(at).join('L')}Z`).join('')

function circlePath([x, y]: Point, radius: number) {
  const r = round(radius)
  return `M${at([x - radius, y])}a${r} ${r} 0 1 0 ${round(2 * radius)} 0a${r} ${r} 0 1 0 ${round(-2 * radius)} 0Z`
}

/** A rectangle around the origin, with rounded corners. */
function rectPath([width, height]: Point, radius = 0) {
  const r = Math.min(radius, width / 2, height / 2)
  const corner = (x: number, y: number) => (r ? `a${round(r)} ${round(r)} 0 0 1 ${at([x * r, y * r])}` : '')
  return [
    `M${at([r - width / 2, -height / 2])}h${round(width - 2 * r)}${corner(1, 1)}`,
    `v${round(height - 2 * r)}${corner(-1, 1)}h${round(2 * r - width)}${corner(-1, -1)}v${round(2 * r - height)}`,
    `${corner(1, -1)}Z`,
  ].join('')
}

function linePath({ type, start, end, cpa, cpb, radius, startangle = 0, endangle = 0 }: IbomShape) {
  if (!start) return null
  if (type === 'circle' && radius) return circlePath(start, radius)
  if (type === 'arc' && radius) {
    const point = (degrees: number): Point => {
      const angle = (degrees * Math.PI) / 180
      return [start[0] + radius * Math.cos(angle), start[1] + radius * Math.sin(angle)]
    }
    const large = (((endangle - startangle) % 360) + 360) % 360 > 180 ? 1 : 0
    return `M${at(point(startangle))}A${round(radius)} ${round(radius)} 0 ${large} 1 ${at(point(endangle))}`
  }
  if (!end) return null
  if (type === 'segment') return `M${at(start)}L${at(end)}`
  if (type === 'rect') return `M${at(start)}H${round(end[0])}V${round(end[1])}H${round(start[0])}Z`
  if (type === 'curve' && cpa && cpb) return `M${at(start)}C${at(cpa)} ${at(cpb)} ${at(end)}`
  return null
}

function readShape(shape: IbomShape): Shape[] {
  if (shape.svgpath) {
    // Letters are lines with a thickness. Other paths can be filled.
    const isText = !shape.type
    const line = isText ? shape.thickness : shape.type === 'polygon' && shape.filled !== 0 ? undefined : shape.width
    return [line === undefined ? { path: shape.svgpath } : { path: shape.svgpath, line }]
  }
  if (shape.polygons) {
    const path = polygonPath(shape.polygons)
    const transform = shape.pos && shape.type ? placed(shape.pos, shape.angle) : undefined
    return [{ path, transform, line: shape.filled === 0 ? shape.width : undefined }]
  }
  const path = linePath(shape)
  // Old files describe text as letters of a font that is elsewhere in the file. The app shows references itself.
  return path ? [{ path, line: shape.filled ? undefined : shape.width }] : []
}

function padPath({ shape, size, radius, svgpath, polygons }: IbomPad) {
  if (svgpath) return svgpath
  if (polygons) return polygonPath(polygons)
  if (shape === 'circle') return circlePath([0, 0], size[0] / 2)
  return rectPath(size, shape === 'oval' ? Math.min(...size) / 2 : radius)
}

const sideOf = (layer: string): Side => (layer === 'F' ? 'Top' : 'Bottom')

function readPart({ ref, layer, bbox, pads }: IbomDrawing['footprints'][number]): DrawnPart {
  const kind = ref.match(/^[A-Z]+/i)?.[0].toUpperCase() ?? ''
  // It doesn't matter which way round these are. Large capacitors are usually polarized.
  const [width, height] = bbox.size
  const symmetric = pads.length < 3 && (['R', 'L', 'FB', 'SW'].includes(kind) || (kind === 'C' && width * height <= 9))
  return {
    reference: ref,
    side: sideOf(layer),
    box: {
      transform: `${placed(bbox.pos, bbox.angle)} translate(${at(bbox.relpos)})`,
      width: round(width),
      height: round(height),
    },
    pads: pads.map((pad) => {
      const position = placed(pad.pos, pad.angle)
      const drill = pad.type === 'th' && pad.drillsize
      return {
        shape: { path: padPath(pad), transform: pad.offset ? `${position} translate(${at(pad.offset)})` : position },
        sides: pad.layers.filter((name) => name === 'F' || name === 'B').map(sideOf),
        hole: drill
          ? { path: rectPath(drill, pad.drillshape === 'rect' ? 0 : Math.min(...drill) / 2), transform: position }
          : undefined,
        first: pad.pin1 && !symmetric ? true : undefined,
      }
    }),
  }
}

/** Keeps of an iBOM file only what it takes to draw the board. */
export function readDrawing(data: IbomDrawing): Drawing {
  const { minx, miny, maxx, maxy } = data.edges_bbox
  const silkscreen = (layer: 'F' | 'B') => [
    ...data.drawings.silkscreen[layer].filter((shape) => !shape.val),
    ...data.footprints.flatMap((footprint) =>
      (footprint.drawings ?? []).filter((item) => item.layer === layer).map((item) => item.drawing),
    ),
  ]
  return {
    box: { x: round(minx), y: round(miny), width: round(maxx - minx), height: round(maxy - miny) },
    outline: data.edges.flatMap(readShape),
    silkscreen: { Top: silkscreen('F').flatMap(readShape), Bottom: silkscreen('B').flatMap(readShape) },
    parts: data.footprints.filter((footprint) => footprint.pads.length).map(readPart),
  }
}
