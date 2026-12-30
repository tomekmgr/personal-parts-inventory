import type { AssemblyRun, AssemblyStepInput, Phase, PhaseInput, Project, ProjectFlow, ProjectLine } from '../api'
import type { Footprint } from './ibom'

/** A phase of a new run. */
export interface PlannedPhase extends PhaseInput {
  /** The id of the phase in the previous flow that it was copied from, or any other unique text. */
  key: string
}

/** The phases and steps, in mount order, that a new run copies. They come from a run, or from the project. */
export interface Flow {
  phases: Pick<Phase, 'id' | 'name' | 'kind'>[]
  steps: { phaseId: string; references: string | null; value: string | null; part: { id: string } | null }[]
}

/** What the user saved to the project, in the shape of a run. */
export const flowOf = ({ phases, steps }: ProjectFlow): Flow => ({
  phases: phases.map((phase, index) => ({ id: `saved ${index}`, ...phase })),
  steps: steps.map(({ phase, partId, references, value }) => ({
    phaseId: `saved ${phase}`, references, value, part: partId ? { id: partId } : null,
  })),
})

/** Phases of a run, to use again in a new one. */
export const phasesOf = (run: AssemblyRun): PlannedPhase[] => run.phases.map(({ id: key, name, kind }) => ({ key, name, kind }))

/**
 * Makes default phases ready for a new run. Each gets the key of the phase in the previous run that it stands for,
 * by name or else by kind, so that the steps of that run keep their place.
 */
export function startPhases(defaults: PhaseInput[], previous: Flow | null = null): PlannedPhase[] {
  const left = [...(previous?.phases ?? [])]
  const take = (matches: (phase: PhaseInput) => boolean) => {
    const index = left.findIndex(matches)
    return index < 0 ? undefined : left.splice(index, 1)[0]!.id
  }
  const byName = defaults.map(({ name, kind }) =>
    take((phase) => phase.kind === kind && phase.name.toLowerCase() === name.toLowerCase()),
  )
  return defaults.map(({ name, kind }, index) => ({
    key: byName[index] ?? take((phase) => phase.kind === kind) ?? `default ${index}`,
    name,
    kind,
  }))
}

/** Says why no run can have these phases, or nothing if it can. */
export function phaseProblem(phases: PhaseInput[]) {
  const names = phases.map((phase) => phase.name.trim().toLowerCase())
  if (new Set(names).size < names.length) return 'Two phases have the same name. Give each its own.'
  return phases.some((phase) => phase.kind !== 'Test') ? '' : "Add a phase that isn't a test, so that the parts have a place."
}

/** Where a component is mounted, and how early. A lower rank comes first. */
interface Place {
  reference: string
  /** The key of its phase. */
  phase: string
  rank: number[]
  /** The step of the previous run that has it, or -1. */
  before: number
}

export interface Plan {
  /** In mount order. */
  steps: AssemblyStepInput[]
  /** What the project needs but the board doesn't have, such as a cable or a box. The user chooses its phase. */
  notOnBoard: { lineId: string; name: string; quantity: number; phase: string }[]
  /** References on the board that no line of the project has. They get no step. */
  notInProject: string[]
}

/**
 * Suggests the order for soldering by hand: fine-pitch chips while there is space around them, then small chips,
 * resistors, capacitors and LEDs, then what would be in the way, and through-hole parts at the very end.
 */
function suggestPlace(footprint: Footprint, phaseOf: (side: 'Top' | 'Bottom') => string): Place {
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
  return { reference, phase: phaseOf(throughHole ? 'Bottom' : side), rank: [group(), -pads], before: -1 }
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
 * Makes the steps of a run: all pieces of one part in one phase are one step,
 * unless the previous run had them in separate steps.
 * Every piece that the project needs is in a step, so that the stock is right at the end.
 *
 * @param phases What happens on each board, in this order. At least one isn't a test.
 * @param board The components from the iBOM file, or null to use the places of the previous run.
 * @param previous The steps of an earlier run, or those saved to the project. What they have in common keeps its phase and order.
 * @param chosen The phases that the user chose for lines that aren't on the board, by line.
 */
export function planSteps(
  project: Project,
  phases: PlannedPhase[],
  board: Footprint[] | null,
  previous: Flow['steps'] = [],
  chosen: Record<string, string> = {},
): Plan {
  const building = phases.filter((phase) => phase.kind !== 'Test')
  if (!building.length) return { steps: [], notOnBoard: [], notInProject: [] }
  const isBuilding = (key: string | undefined) => building.some((phase) => phase.key === key)
  const phaseOf = (side: 'Top' | 'Bottom') => (building.find((phase) => phase.kind === side) ?? building[0]!).key

  const places = new Map<string, Place>()
  for (const footprint of board ?? []) {
    const { rank, ...place } = suggestPlace(footprint, phaseOf)
    places.set(footprint.reference, { ...place, rank: [Infinity, ...rank] })
  }
  previous.forEach((step, index) => {
    for (const reference of listReferences(step.references)) {
      const suggested = places.get(reference)
      if (!board || suggested) {
        // The phase of the previous run can be gone.
        const phase = isBuilding(step.phaseId) ? step.phaseId : (suggested?.phase ?? building[0]!.key)
        places.set(reference, { reference, phase, rank: [index, 0, 0], before: index })
      }
    }
  })

  /** The step of the previous run that a new piece joins, so that a part isn't split without a reason. */
  const stepBefore = (line: ProjectLine, phase: string) => {
    const references = listReferences(line.references)
    return previous.findIndex(
      (step) =>
        step.phaseId === phase &&
        (line.part
          ? step.part?.id === line.part.id
          : !step.part && listReferences(step.references).some((reference) => references.includes(reference))),
    )
  }

  type Step = AssemblyStepInput & { found: string[]; rank: number[] }
  const steps = new Map<string, Step>()
  const notOnBoard: Plan['notOnBoard'] = []
  const inProject = new Set<string>()
  const add = (line: ProjectLine, place: Omit<Place, 'reference'>, quantity: number, references: string[]) => {
    const before = place.before < 0 ? stepBefore(line, place.phase) : place.before
    const rank = place.before < 0 && before >= 0 ? [before, 0, 0] : place.rank
    const key = `${place.phase} ${line.part?.id ?? line.id} ${line.unitsEach} ${before}`
    const step = steps.get(key)
    if (step) {
      step.quantity += quantity
      step.found.push(...references)
      if (compareRanks(rank, step.rank) < 0) step.rank = rank
    } else {
      const { value, part } = line
      steps.set(key, {
        phase: phases.findIndex((phase) => phase.key === place.phase),
        partId: part?.id ?? null,
        references: null,
        value,
        quantity,
        unitsEach: line.unitsEach,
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
      const before = previous.findIndex((step) =>
        step.references
          ? listReferences(step.references).some((reference) => missing.includes(reference))
          : line.part
            ? step.part?.id === line.part.id
            : !step.part && step.value === line.value,
      )
      const usual = previous[before]?.phaseId
      const phase = [chosen[line.id], usual].find(isBuilding) ?? building.at(-1)!.key
      const known = phase === usual ? before : -1
      const quantity = line.quantity - placed
      add(line, { phase, rank: [known < 0 ? Infinity : known, 9, 0], before: known }, quantity, missing)
      const name = line.part?.name ?? line.value ?? line.partNumber ?? line.references ?? ''
      notOnBoard.push({ lineId: line.id, name: missing.length ? `${missing.join(', ')} ${name}` : name, quantity, phase })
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
