import type { AssemblyStep, AssemblyStepInput, Project, ProjectLine, Session } from '../api'
import type { Footprint } from './ibom'

/** Where a component is mounted, and how early. A lower rank comes first. */
interface Place {
  reference: string
  session: Session
  rank: number[]
  /** The step of the previous run that has it, or -1. */
  before: number
}

export interface Plan {
  /** In mount order. */
  steps: AssemblyStepInput[]
  /** References that the project needs but the board doesn't have. They are in the last step of their part. */
  notOnBoard: string[]
  /** References on the board that no line of the project has. They get no step. */
  notInProject: string[]
}

/**
 * Suggests the order for soldering by hand: fine-pitch chips while there is space around them, then small chips,
 * resistors, capacitors and LEDs, then what would be in the way, and through-hole parts at the very end.
 */
function suggestPlace(footprint: Footprint): Place {
  const { reference, side, throughHole, pads, pitch, area } = footprint
  const kind = reference.match(/^[A-Z]+/i)?.[0].toUpperCase() ?? ''
  const group = () => {
    if (throughHole) return 8
    if (pads > 6 && pitch < 0.7) return 0
    if (['J', 'P', 'X', 'CN', 'CON'].includes(kind)) return 7
    if (['SW', 'S', 'K', 'BT', 'BZ', 'LS'].includes(kind)) return 6
    if (pads > 2) return 1
    if (area > 9) return 5
    if (['D', 'LED'].includes(kind)) return 4
    return kind === 'R' ? 2 : 3
  }
  return { reference, session: throughHole ? 'Bottom' : side, rank: [group(), -pads], before: -1 }
}

/** Splits "C1, C2" and "C1-C3" into single references. */
export function listReferences(references: string | null) {
  return (references ?? '')
    .split(/[\s,;]+/)
    .filter(Boolean)
    .flatMap((item) => {
      const range = item.match(/^([A-Z]+)(\d+)-(?:\1)?(\d+)$/i)
      const [first, last] = [Number(range?.[2]), Number(range?.[3])]
      return range && last > first && last - first < 1000
        ? Array.from({ length: last - first + 1 }, (_, index) => `${range[1]}${first + index}`)
        : [item]
    })
}

const natural = new Intl.Collator('en', { numeric: true }).compare

function compareRanks(a: number[], b: number[]) {
  const index = a.findIndex((value, i) => value !== b[i])
  return index < 0 ? 0 : a[index]! - (b[index] ?? 0)
}

/**
 * Makes the steps of a run: all pieces of one part in one session are one step,
 * unless the previous run had them in separate steps.
 * Every piece that the project needs is in a step, so that the stock is right at the end.
 *
 * @param board The components from the iBOM file, or null to use the places of the previous run.
 * @param previous The steps of the project's last run. What they have in common keeps its session and order.
 */
export function planSteps(project: Project, board: Footprint[] | null, previous: AssemblyStep[] = []): Plan {
  const places = new Map<string, Place>()
  for (const footprint of board ?? []) {
    const { rank, ...place } = suggestPlace(footprint)
    places.set(footprint.reference, { ...place, rank: [Infinity, ...rank] })
  }
  previous.forEach((step, index) => {
    for (const reference of listReferences(step.references)) {
      if (!board || places.has(reference)) {
        places.set(reference, { reference, session: step.session, rank: [index, 0, 0], before: index })
      }
    }
  })

  /** The step of the previous run that a new piece joins, so that a part isn't split without a reason. */
  const stepBefore = (line: ProjectLine, session: Session) => {
    const references = listReferences(line.references)
    return previous.findIndex(
      (step) =>
        step.session === session &&
        (line.part
          ? step.part?.id === line.part.id
          : !step.part && listReferences(step.references).some((reference) => references.includes(reference))),
    )
  }

  type Step = AssemblyStepInput & { found: string[]; rank: number[] }
  const steps = new Map<string, Step>()
  const notOnBoard: string[] = []
  const inProject = new Set<string>()
  const add = (line: ProjectLine, place: Omit<Place, 'reference'>, quantity: number, references: string[]) => {
    const before = place.before < 0 ? stepBefore(line, place.session) : place.before
    const rank = place.before < 0 && before >= 0 ? [before, 0, 0] : place.rank
    const key = `${place.session} ${line.part?.id ?? line.id} ${before}`
    const step = steps.get(key)
    if (step) {
      step.quantity += quantity
      step.found.push(...references)
      if (compareRanks(rank, step.rank) < 0) step.rank = rank
    } else {
      const { value, part } = line
      steps.set(key, {
        session: place.session,
        partId: part?.id ?? null,
        references: null,
        value,
        quantity,
        found: [...references],
        rank,
      })
    }
  }

  for (const line of project.lines) {
    const references = [...new Set(listReferences(line.references))]
    const missing: string[] = []
    let placed = 0
    for (const reference of references) {
      inProject.add(reference)
      const place = places.get(reference)
      if (place) {
        add(line, place, 1, [reference])
        placed++
      } else missing.push(reference)
    }
    // Pieces without a place on the board, such as a cable, go last. So do pieces that the file doesn't know.
    if (line.quantity > placed) {
      const before = previous.findIndex((step) => !step.references && step.part && step.part.id === line.part?.id)
      const session = previous[before]?.session ?? 'Bottom'
      add(line, { session, rank: [before < 0 ? Infinity : before, 9, 0], before }, line.quantity - placed, missing)
      notOnBoard.push(...missing)
    }
  }

  const sorted = [...steps.values()]
  for (const step of sorted) step.found.sort(natural)
  sorted.sort(
    (a, b) =>
      compareRanks(a.rank, b.rank) || b.quantity - a.quantity || natural(a.found[0] ?? '', b.found[0] ?? ''),
  )
  return {
    steps: sorted.map(({ found, rank: _, ...step }) => ({ ...step, references: found.join(', ') || null })),
    notOnBoard,
    notInProject: (board ?? []).map((f) => f.reference).filter((reference) => !inProject.has(reference)).sort(natural),
  }
}
