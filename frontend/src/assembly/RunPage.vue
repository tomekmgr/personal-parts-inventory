<script setup lang="ts">
import {
  ArrowUpIcon,
  CheckCheckIcon,
  CheckIcon,
  CircleQuestionMarkIcon,
  CircleXIcon,
  FolderInputIcon,
  PencilIcon,
  RepeatIcon,
  ReplaceIcon,
  RotateCwIcon,
  SaveIcon,
  SkipForwardIcon,
  Undo2Icon,
} from '@lucide/vue'
import { computed, nextTick, onBeforeUnmount, onMounted, ref, shallowRef, watch } from 'vue'
import { useRouter } from 'vue-router'
import {
  adjustStock,
  arrangeSteps,
  changePhases,
  checkBoard,
  getDrawing,
  getRun,
  messagesOf,
  placeParts,
  saveDrawing,
  saveToProject,
  unplaceParts,
  usePart,
  type AssemblyRun,
  type AssemblyStep,
  type Phase,
  type PhaseChange,
  type Placement,
  type Substitute,
} from '../api'
import { boardCostText, costText } from '../cost'
import { numberOf } from '../parts/partLabel'
import { amountText, isEnough } from '../parts/units'
import BoardView from './BoardView.vue'
import { useDragOrder } from './dragOrder'
import PhasesDialog from './PhasesDialog.vue'
import type { Drawing } from './drawing'
import { NotAnIbom, readIbom } from './ibom'
import { listReferences } from './steps'

const props = defineProps<{ id: string }>()
const router = useRouter()

const run = ref<AssemblyRun | null>(null)
const errors = ref<string[]>([])
const phaseId = ref('')
const board = ref(1)
const stepId = ref('')
/** Null if the run has none, undefined while it loads. */
const drawing = shallowRef<Drawing | null>()
/** Whether to finish a board before the next one, or to place a part on every board before the next part. */
const walk = ref<'board' | 'part'>(localStorage.getItem('assembly-walk') === 'part' ? 'part' : 'board')
watch(walk, (value) => localStorage.setItem('assembly-walk', value))
/** What takes back each change made on this page, newest last. */
const undos = ref<(() => Promise<void>)[]>([])
const placeButton = ref<HTMLButtonElement>()

const phases = computed(() => run.value?.phases ?? [])
const phase = computed(() => phases.value.find((item) => item.id === phaseId.value) ?? phases.value[0])
const stepsIn = (which: Phase | undefined) => run.value?.steps.filter((step) => step.phaseId === which?.id) ?? []
const steps = computed(() => stepsIn(phase.value))
const step = computed(() => steps.value.find((item) => item.id === stepId.value) ?? steps.value[0])
const details = computed(() =>
  [step.value?.part?.manufacturerPartNumber, step.value?.value, step.value?.part?.package, step.value?.part?.location].filter(Boolean).join(', '),
)
const selectedReferences = computed(() => listReferences(step.value?.references ?? null))
const placedReferences = computed(
  () => run.value?.steps.filter((item) => isDone(item)).flatMap((item) => listReferences(item.references)) ?? [],
)
/** The boards that still get parts. */
const active = computed(() => run.value?.boards.filter((b) => !b.isSetAside).map((b) => b.number) ?? [])
const isDone = (item: AssemblyStep, number = board.value) => item.placedOn.includes(number)
const openSteps = (number: number, which = phase.value) => stepsIn(which).filter((item) => !isDone(item, number))
const resultOf = (which: Phase | undefined, number: number) => which?.checks.find((check) => check.board === number)?.passed
/** Whether the user marks each board: as tested, or as done if there is nothing to place. */
const isChecked = (which: Phase | undefined) => which?.kind === 'Test' || (which?.kind === 'Other' && !stepsIn(which).length)
const isPhaseDone = (which: Phase | undefined, number: number) =>
  isChecked(which) ? resultOf(which, number) === true : !openSteps(number, which).length
const boardsDone = (which: Phase | undefined) => active.value.filter((number) => isPhaseDone(which, number)).length
/** On how many boards every phase is done. */
const finishedBoards = computed(() => run.value?.boards.filter((item) => item.isFinished).length ?? 0)
const finished = computed(() => boardsDone(phase.value) === active.value.length)

/** The board is shown where it helps: on its sides, and where a step has parts that are on it. */
const showsBoard = computed(
  () =>
    phase.value?.kind !== 'Other' ||
    (!!drawing.value &&
      steps.value.some((item) =>
        listReferences(item.references).some((name) => drawing.value!.parts.some((part) => part.reference === name)),
      )),
)

/** Such as "2 × 6 pins", or "2" for a part that isn't itemized. */
const piecesOf = ({ quantity, unitsEach, part }: AssemblyStep) =>
  part?.unit ? `${quantity} × ${amountText(unitsEach, part)}` : `${quantity}`

/** What the user can take for the current step instead. */
const substitutes = computed(() =>
  step.value && !isDone(step.value) ? (step.value.part?.substitutes.filter((part) => part.quantityInStock > 0) ?? []) : [],
)

/** Parts that this phase needs more of than there are. */
const shortages = computed(() => {
  const needs = new Map<string, { name: string; part: NonNullable<AssemblyStep['part']>; cuts: { each: number; count: number }[]; substitutes: Substitute[] }>()
  for (const { part, name, quantity, unitsEach, placedOn } of steps.value) {
    if (!part) continue
    const need = needs.get(part.id) ?? { name, part, cuts: [], substitutes: part.substitutes.filter((s) => s.quantityInStock > 0) }
    need.cuts.push({ each: unitsEach, count: quantity * active.value.filter((number) => !placedOn.includes(number)).length })
    needs.set(part.id, need)
  }
  return [...needs].filter(([, need]) => !isEnough(need.part, need.cuts))
})
const toCount = computed(() => {
  const parts = run.value?.steps.filter((item) => item.part?.needsCount).map((item) => [item.part!.id, item.name] as const)
  return [...new Map(parts)]
})

/** What a board still misses from the phases before the open one. */
function openBefore(number: number) {
  const missing = phases.value.slice(0, phases.value.indexOf(phase.value!)).filter((item) => !isPhaseDone(item, number))
  return missing.length ? `Not done yet: ${missing.map((item) => item.name).join(', ')}` : 'Everything before this is done'
}

const progressOf = (which: Phase) =>
  which.kind === 'Test'
    ? `${which.checks.length} of ${run.value?.boards.length} checked`
    : `${boardsDone(which)} of ${active.value.length} done`

const allPlaced = computed(() => phases.value.every((which) => active.value.every((number) => !openSteps(number, which).length)))
const boardCost = computed(() => {
  if (!run.value) return ''
  const { boards, expectedCost } = run.value
  return boardCostText({ boards: boards.length, setAside: boards.length - active.value.length, expectedCost })
})

/** Selects the first board and step that are open, starting at the current ones. */
function selectOpen() {
  if (!active.value.includes(board.value) || !openSteps(board.value).length) {
    board.value = active.value.find((number) => openSteps(number).length) ?? active.value[0] ?? 1
  }
  if (!step.value || isDone(step.value)) stepId.value = (openSteps(board.value)[0] ?? steps.value[0])?.id ?? ''
}

/** The items after the current one, and then those from the start up to the current one. */
function following<T>(items: T[], current: T) {
  const index = items.indexOf(current)
  return [...items.slice(index + 1), ...items.slice(0, index + 1)]
}

function selectNext() {
  const current = step.value
  if (!current) return
  const later = following(steps.value, current)
  const boards = following(active.value, board.value)
  if (walk.value === 'part') {
    for (const item of [current, ...later]) {
      // A new part starts at the first board again.
      const number = (item === current ? boards : active.value).find((n) => !isDone(item, n))
      if (number !== undefined) {
        board.value = number
        stepId.value = item.id
        return
      }
    }
  } else {
    const item = later.find((other) => !isDone(other))
    if (item) stepId.value = item.id
    else {
      const number = boards.find((n) => openSteps(n).length)
      if (number === undefined) return
      board.value = number
      stepId.value = openSteps(number)[0]!.id
    }
  }
}

/** Whether the project has the flow that the run has now. Not known after the page opens. */
const inProject = ref(false)

/** Requests run one after another, so that fast key presses each count and see the latest state. */
let queue = Promise.resolve()
/** How many changes wait for the server, and whether it refused the last one. */
const unsaved = ref(0)
const failed = ref(false)
const closing = ref(false)

function enqueue(action: () => Promise<void>) {
  unsaved.value++
  queue = queue.then(async () => {
    try {
      await action()
      errors.value = []
      failed.value = false
    } catch (error) {
      errors.value = messagesOf(error)
      failed.value = true
    }
    unsaved.value--
  })
  return queue
}

/** Leaves the run once every change is saved. Stays if one fails now, so that the user sees it. */
async function close() {
  const waited = unsaved.value > 0
  closing.value = true
  await queue
  closing.value = false
  if (!waited || !failed.value) await router.push({ path: '/assembly', state: { closedRun: props.id } })
}

/** Makes new runs of the project start with the phases and the order of this one. */
const keepFlow = () =>
  enqueue(async () => {
    await saveToProject(props.id)
    inProject.value = true
  })

/** Makes a change, and remembers how to take it back. */
async function change(action: () => Promise<AssemblyRun>, takeBack: () => Promise<AssemblyRun>) {
  const before = { phaseId: phaseId.value, board: board.value, stepId: stepId.value }
  run.value = await action()
  undos.value.push(async () => {
    run.value = await takeBack()
    // Shows what came back.
    phaseId.value = before.phaseId
    board.value = before.board
    stepId.value = before.stepId
  })
}

const placeAll = (items: Placement[]) =>
  change(
    () => placeParts(props.id, items),
    () => unplaceParts(props.id, items),
  )

const place = () =>
  enqueue(async () => {
    if (!step.value || isDone(step.value) || !active.value.includes(board.value)) return
    await placeAll([{ stepId: step.value.id, board: board.value }])
    selectNext()
  })

const placeRest = () =>
  enqueue(async () => {
    await placeAll(openSteps(board.value).map((item) => ({ stepId: item.id, board: board.value })))
    selectOpen()
  })

const unplace = () =>
  enqueue(async () => {
    if (!step.value) return
    const items = [{ stepId: step.value.id, board: board.value }]
    await change(
      () => unplaceParts(props.id, items),
      () => placeParts(props.id, items),
    )
  })

async function adjust(partId: string, amount: number) {
  await adjustStock(partId, amount)
  return getRun(props.id)
}

const lose = () =>
  enqueue(async () => {
    const { part, unitsEach } = step.value ?? {}
    if (!part || !unitsEach) return
    const lost = Math.min(unitsEach, part.quantityInStock)
    await change(() => adjust(part.id, -lost), () => adjust(part.id, lost))
  })

const swapPart = (partId: string) =>
  enqueue(async () => {
    const { id, part } = step.value!
    await change(
      () => usePart(props.id, id, partId),
      () => usePart(props.id, id, part!.id),
    )
  })

/** Saves the result of the open phase for a board. The same result again removes it. */
function mark(number: number, passed: boolean) {
  const { id } = phase.value!
  return enqueue(async () => {
    const before = resultOf(phases.value.find((item) => item.id === id), number) ?? null
    await change(
      () => checkBoard(props.id, id, number, before === passed ? null : passed),
      () => checkBoard(props.id, id, number, before),
    )
    // The next phase can already be open, on the board that was just set aside.
    if (!active.value.includes(board.value)) selectOpen()
  })
}

function arrange(rearranged: AssemblyStep[]) {
  const pick = (items: AssemblyStep[]) => items.map(({ id, phaseId }) => ({ id, phaseId }))
  const before = pick(run.value!.steps)
  const save = async (order: typeof before) => {
    const arranged = await arrangeSteps(props.id, order)
    inProject.value = false
    return arranged
  }
  return change(
    () => save(pick(rearranged)),
    () => save(before),
  )
}

const phasesDialog = ref<InstanceType<typeof PhasesDialog>>()
const phaseErrors = ref<string[]>([])

function editPhases() {
  phaseErrors.value = []
  phasesDialog.value?.open()
}

async function savePhases(changes: PhaseChange[], removes: boolean) {
  await enqueue(async () => {
    const save = async (phases: PhaseChange[]) => {
      const changed = await changePhases(props.id, phases)
      inProject.value = false
      return changed
    }
    if (removes) {
      run.value = await save(changes)
      // Earlier changes can be about a phase that is gone.
      undos.value = []
    } else {
      const before = phases.value.map(({ id, name, kind }) => ({ id, name, kind, takesStepsOf: [] }))
      await change(
        () => save(changes),
        () => save(before),
      )
    }
    // Stays in the open phase if it is still there.
    phaseId.value = phase.value?.id ?? ''
    selectOpen()
  })
  if (failed.value) phaseErrors.value = errors.value
  else phasesDialog.value?.close()
}

const moveUp = (id: string) =>
  enqueue(async () => {
    const all = [...run.value!.steps]
    const index = all.findIndex((item) => item.id === id)
    const above = all.slice(0, index).filter((item) => item.phaseId === all[index]!.phaseId).at(-1)
    if (!above) return
    ;[all[all.indexOf(above)], all[index]] = [all[index]!, above]
    await arrange(all)
  })

/** Puts the steps of the open phase in a new order. The others keep their own. */
const reorder = (ids: string[]) =>
  enqueue(async () => {
    const all = run.value!.steps
    const moved = ids.map((id) => all.find((item) => item.id === id)!)
    await arrange(all.map((item) => (ids.includes(item.id) ? moved.shift()! : item)))
  })
const { list, ordered, draggedId, press } = useDragOrder(() => steps.value, reorder)

/** The other phases that a step can be in. */
const otherPhases = computed(() => phases.value.filter((item) => item.kind !== 'Test' && item !== phase.value))

/** Moves a step to the end of another phase. */
const moveTo = (id: string, target: string) =>
  enqueue(async () => {
    const moved = run.value!.steps.find((item) => item.id === id)!
    await arrange([...run.value!.steps.filter((item) => item !== moved), { ...moved, phaseId: target }])
    selectOpen()
  })

function chooseMove(id: string, event: Event) {
  const select = event.target as HTMLSelectElement
  const target = select.value
  // Shows the arrows again if the step stays, because the server refused.
  select.value = ''
  void moveTo(id, target)
}

const undo = () =>
  enqueue(async () => {
    const last = undos.value.at(-1)
    if (!last) return
    await last()
    undos.value.pop()
  })

function skip() {
  if (!step.value) return
  if (walk.value === 'part') {
    const number = active.value.find((n) => n > board.value && !isDone(step.value!, n))
    if (number !== undefined) {
      board.value = number
      return
    }
  }
  const next = following(steps.value, step.value).find((item) => !isDone(item))
  if (next) stepId.value = next.id
}

/** Puts the focus on the button too, so that Space places what was chosen. */
async function selectStep(id: string) {
  stepId.value = id
  await nextTick()
  placeButton.value?.focus({ preventScroll: true })
}

function selectReference(reference: string) {
  const item = steps.value.find((other) => listReferences(other.references).includes(reference))
  if (item) void selectStep(item.id)
}

async function addDrawing(event: Event) {
  const file = (event.target as HTMLInputElement).files?.[0]
  if (!file) return
  try {
    const board = readIbom(await file.text())
    const needed = new Set(run.value?.steps.flatMap((item) => listReferences(item.references)))
    if (!board.drawing || !board.footprints.some(({ reference }) => needed.has(reference))) {
      errors.value = [`${file.name} doesn't have a picture of this board.`]
      return
    }
    await saveDrawing(props.id, board.drawing)
    drawing.value = board.drawing
    inProject.value = false
    errors.value = []
  } catch (error) {
    errors.value =
      error instanceof NotAnIbom
        ? [`${file.name} isn't an iBOM file. Choose the HTML file that InteractiveHtmlBom made.`]
        : messagesOf(error)
  }
}

function selectBoard(number: number) {
  board.value = number
  if (step.value && isDone(step.value)) stepId.value = openSteps(number)[0]?.id ?? stepId.value
}

function selectPhase(id: string) {
  phaseId.value = id
  selectOpen()
}

function onKey(event: KeyboardEvent) {
  const target = event.target as HTMLElement
  if (document.querySelector('dialog[open]')) return
  // Buttons, links and fields use Space themselves.
  if (event.key !== ' ' || event.repeat || !steps.value.length || target.closest('button, a, input, select')) return
  event.preventDefault()
  void place()
}

async function load() {
  await enqueue(async () => {
    run.value = await getRun(props.id)
    // Goes on where the user stopped.
    phaseId.value = (phases.value.find((item) => boardsDone(item) < active.value.length) ?? phases.value.at(-1))?.id ?? ''
    selectOpen()
  })
  if (!run.value) return
  try {
    drawing.value = await getDrawing(props.id)
  } catch (error) {
    errors.value = messagesOf(error)
  }
}

/** Shows the current step and board where their lists scroll by themselves. The page stays where it is. */
const boardList = ref<HTMLElement>()
watch(
  [() => step.value?.id, board, phaseId],
  () => {
    for (const [box, current] of [
      [list.value, '.selected'],
      [boardList.value, '[aria-pressed=true]'],
    ] as const) {
      const item = box?.querySelector(current)?.getBoundingClientRect()
      if (!box || !item) continue
      // Without the border, which would hide the edge of the item.
      const top = box.getBoundingClientRect().top + box.clientTop
      const bottom = top + box.clientHeight
      // Leaves room for the item before or after it.
      if (item.top < top) box.scrollTop -= top - item.top + item.height
      else if (item.bottom > bottom) box.scrollTop += item.bottom - bottom + item.height
    }
  },
  { flush: 'post' },
)

onMounted(() => {
  window.addEventListener('keydown', onKey)
  void load()
})
onBeforeUnmount(() => window.removeEventListener('keydown', onKey))
</script>

<template>
  <div v-if="run" class="page-head">
    <div>
      <h1>{{ run.projectName }}, {{ run.boards.length }} {{ run.boards.length === 1 ? 'board' : 'boards' }}</h1>
      <p class="muted saved">
        {{ unsaved ? 'Saving…' : failed ? "The last change wasn't saved." : inProject ? 'Saved.' : 'Saved. Every change is saved right away.' }}
        <span role="status"><template v-if="inProject">New runs now start like this one.</template></span>
        <template v-if="finishedBoards">
          {{ finishedBoards }} of {{ run.boards.length }} <RouterLink to="/finished">finished</RouterLink>.
        </template>
      </p>
    </div>
    <div class="buttons">
      <button type="button" :disabled="!undos.length" @click="undo"><Undo2Icon /> Undo</button>
      <button
        type="button"
        :disabled="inProject"
        title="New runs of the project start with the phases, mount order and board picture of this run"
        @click="keepFlow"
      >
        <FolderInputIcon /> {{ inProject ? 'Saved to project' : 'Save to project' }}
      </button>
      <RouterLink :to="`/assembly/new?from=${run.id}`" class="button"><RepeatIcon /> Build again</RouterLink>
      <button type="button" class="primary" :disabled="closing" @click="close"><SaveIcon /> Save and close</button>
    </div>
  </div>

  <div v-if="errors.length" class="errors" role="alert">
    <p v-for="message in errors" :key="message">{{ message }}</p>
    <button v-if="!run" type="button" @click="load"><RotateCwIcon /> Try again</button>
  </div>

  <template v-if="run">
    <p v-if="run.expectedCost.totals.length || run.expectedCost.withoutPrice" class="cost">
      <template v-if="run.expectedCost.totals.length">
        {{ allPlaced ? 'The parts cost' : 'Expected cost of parts:' }} <strong>{{ costText(run.expectedCost) }}</strong
        ><template v-if="boardCost">, {{ boardCost }} per board</template>.
        <template v-if="!allPlaced && run.cost.totals.length">Placed so far: {{ costText(run.cost) }}.</template>
        {{ ' ' }}
      </template>
      <span v-if="run.expectedCost.withoutPrice" class="muted">
        {{ run.expectedCost.withoutPrice }}
        {{ run.expectedCost.withoutPrice === 1 ? 'step has parts' : 'steps have parts' }} without a price, so
        {{ run.expectedCost.withoutPrice === 1 ? "it isn't" : "they aren't" }} counted.
      </span>
    </p>
    <div class="run" :class="{ plain: !isChecked(phase) && !showsBoard }">
      <div class="choose">
        <div class="choices stages" role="group" aria-label="Phase">
          <button
            v-for="item in phases"
            :key="item.id"
            type="button"
            :aria-pressed="item === phase"
            @click="selectPhase(item.id)"
          >
            {{ item.name }} <span class="muted">{{ progressOf(item) }}</span>
          </button>
          <button type="button" class="edit" @click="editPhases"><PencilIcon /> Edit phases</button>
        </div>
        <div v-if="!isChecked(phase)" ref="boardList" class="choices boards" role="group" aria-label="Board">
          <button
            v-for="{ number, isSetAside } in run.boards"
            :key="number"
            type="button"
            :aria-pressed="number === board"
            :disabled="isSetAside"
            @click="selectBoard(number)"
          >
            Board {{ number }}
            <span class="muted">{{
              isSetAside
                ? 'Set aside'
                : openSteps(number).length
                  ? `${steps.length - openSteps(number).length} of ${steps.length} steps`
                  : 'Done'
            }}</span>
          </button>
        </div>
      </div>

      <ul v-if="isChecked(phase)" class="tests">
        <li v-for="{ number, isSetAside, cost } in run.boards" :key="number">
          <span>
            <strong>Board {{ number }}</strong
            >{{ isSetAside ? ', set aside' : resultOf(phase, number) ? (phase?.kind === 'Test' ? ', works' : ', done') : '' }}
            <span class="muted">
              {{ openBefore(number) }}<template v-if="cost.totals.length">, parts {{ costText(cost) }}</template>
            </span>
          </span>
          <span class="buttons">
            <button
              type="button"
              :aria-pressed="resultOf(phase, number) === true"
              :disabled="isSetAside && resultOf(phase, number) !== false"
              @click="mark(number, true)"
            >
              <CheckIcon />
              {{ phase?.kind === 'Test' ? 'Works' : 'Done' }}
            </button>
            <button
              v-if="phase?.kind === 'Test'"
              type="button"
              :aria-pressed="resultOf(phase, number) === false"
              :disabled="isSetAside && resultOf(phase, number) !== false"
              @click="mark(number, false)"
            >
              <CircleXIcon />
              Set aside
            </button>
          </span>
        </li>
      </ul>

      <template v-else>
        <div class="bench">
          <div v-if="shortages.length" class="errors">
            <p v-for="[partId, { name, part, cuts, substitutes: others }] in shortages" :key="partId">
              Not enough {{ name }} for this phase: {{ amountText(cuts.reduce((sum, cut) => sum + cut.each * cut.count, 0), part) }} needed,
              {{ amountText(part.quantityInStock, part) }} in stock.
              <template v-if="part.unit">Rests that are too short don't count.</template>
              <template v-if="others.length">
                You can choose a substitute in its step: {{ others.map((s) => `${numberOf(s)}, ${amountText(s.quantityInStock, part)} in stock`).join('; ') }}.
              </template>
            </p>
          </div>
          <p v-if="toCount.length" class="notice">
            You used more than the stock said. Count these and save the number:
            <template v-for="([partId, name], index) in toCount" :key="partId"
              >{{ index ? ', ' : '' }}<RouterLink :to="`/parts/${partId}`">{{ name }}</RouterLink></template
            >.
          </p>
          <p v-if="!steps.length" class="empty">This phase has no parts to place.</p>
          <template v-else>
            <BoardView
              v-if="drawing && showsBoard"
              :drawing="drawing"
              :selected="selectedReferences"
              :placed="placedReferences"
              :fallback="phase?.kind === 'Bottom' ? 'Bottom' : 'Top'"
              @select="selectReference"
            />
            <div v-else-if="drawing === null && showsBoard" class="notice">
              <label for="ibom">Choose the iBOM file to see the board here</label>
              <input id="ibom" type="file" accept=".html,.htm" @change="addDrawing" />
            </div>
          </template>
        </div>
        <template v-if="steps.length">
          <section v-if="step" class="current" aria-live="polite">
            <p class="muted">Board {{ board }}</p>
            <h2>{{ piecesOf(step) }} {{ step.part?.unit ? 'of' : '×' }} {{ step.name }}</h2>
            <p v-if="step.references" class="references">{{ step.references }}</p>
            <p v-if="details" class="muted">{{ details }}</p>
            <p>{{ step.part ? `${amountText(step.part.quantityInStock, step.part)} in stock` : 'Not in your inventory' }}</p>
            <ul v-if="substitutes.length" class="substitutes">
              <li v-for="part in substitutes" :key="part.id">
                <span>
                  Or {{ numberOf(part) }}
                  <span class="muted">{{
                    [`${amountText(part.quantityInStock, step.part!)} in stock`, part.location].filter(Boolean).join(', ')
                  }}</span>
                </span>
                <button type="button" :aria-label="`Use ${numberOf(part)} instead`" @click="swapPart(part.id)"><ReplaceIcon /> Use this</button>
              </li>
            </ul>
            <p v-if="finished">
              <strong>{{ phase?.name }} is done on every board.</strong>
            </p>
            <div class="buttons">
              <button v-if="isDone(step)" type="button" @click="unplace"><Undo2Icon /> Not placed</button>
              <template v-else>
                <button ref="placeButton" type="button" class="primary" :disabled="!active.length" @click="place">
                  <CheckIcon />
                  Placed (Space)
                </button>
                <button type="button" @click="skip"><SkipForwardIcon /> Skip</button>
              </template>
              <button v-if="step.part" type="button" :disabled="!step.part.quantityInStock" @click="lose"><CircleQuestionMarkIcon /> Lost one</button>
            </div>
          </section>
          <section class="order">
            <div class="choices" role="group" aria-label="Way to work">
              <button type="button" :aria-pressed="walk === 'board'" @click="walk = 'board'">Board by board</button>
              <button type="button" :aria-pressed="walk === 'part'" @click="walk = 'part'">Same part on every board</button>
            </div>
            <ol ref="list" class="steps">
              <li
                v-for="(item, index) in ordered"
                :key="item.id"
                :class="{ selected: item === step, done: isDone(item), dragged: item.id === draggedId }"
                @pointerdown="press($event, item.id)"
              >
                <span class="handle" title="Drag to change the order" aria-hidden="true">⠿</span>
                <button
                  type="button"
                  class="step"
                  :aria-current="item === step ? 'step' : undefined"
                  @click="selectStep(item.id)"
                >
                  <span>{{ isDone(item) ? '✓' : index + 1 }}<span v-if="isDone(item)" class="visually-hidden">Placed</span></span>
                  <strong>{{ item.name }}</strong>
                  <span>{{ item.part?.unit ? piecesOf(item) : `× ${item.quantity}` }}</span>
                  <span class="muted">{{ item.references ?? item.value }}</span>
                </button>
                <button type="button" :aria-label="`Move ${item.name} up`" :disabled="!index" @click="moveUp(item.id)"><ArrowUpIcon /></button>
                <select
                  v-if="otherPhases.length"
                  value=""
                  :aria-label="`Move ${item.name} to another phase`"
                  title="Move to another phase"
                  @change="chooseMove(item.id, $event)"
                >
                  <option value="" hidden>⇄</option>
                  <option v-for="other in otherPhases" :key="other.id" :value="other.id">Move to {{ other.name }}</option>
                </select>
              </li>
            </ol>
            <button type="button" :disabled="!openSteps(board).length || !active.includes(board)" @click="placeRest">
              <CheckCheckIcon />
              The rest of board {{ board }} is placed
            </button>
          </section>
        </template>
      </template>
    </div>
  </template>
  <p v-else-if="!errors.length" class="muted">Loading run…</p>
  <PhasesDialog v-if="run" ref="phasesDialog" :run="run" :busy="unsaved > 0" :errors="phaseErrors" @save="savePhases" />
</template>
