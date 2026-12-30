<script setup lang="ts">
import { PlayIcon, PlusIcon, RotateCwIcon, XIcon } from '@lucide/vue'
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import {
  getDrawing,
  getPhaseSettings,
  getProject,
  getProjectDrawing,
  getRun,
  listProjects,
  listRuns,
  messagesOf,
  saveDrawing,
  startRun,
  type AssemblyRun,
  type AssemblyRunSummary,
  type Project,
  type ProjectSummary,
} from '../api'
import { NotAnIbom, readIbom, type Board } from './ibom'
import PhaseEditor from './PhaseEditor.vue'
import { flowOf, phaseProblem, phasesOf, planSteps, startPhases, type PlannedPhase } from './steps'

const route = useRoute()
const router = useRouter()
const projects = ref<ProjectSummary[] | null>(null)
const runs = ref<AssemblyRunSummary[]>([])
const projectId = ref('')
const project = ref<Project | null>(null)
/**
 * The run whose flow is used again: the one that "Build again" was chosen for, or else the project's last run.
 * Null if the flow comes from the project.
 */
const previous = ref<AssemblyRun | null>(null)
/** The flow to use again, of a run or of the project. */
const flow = computed(() => previous.value ?? (project.value?.flow ? flowOf(project.value.flow) : null))
const phases = ref<PlannedPhase[]>([])
/** The phases that the user chose for parts that aren't on the board, by project line. */
const chosenPhases = ref<Record<string, string>>({})
const boards = ref<number | ''>(1)
/** The user's own number stays when the project's plan arrives or another project is chosen. */
const boardsTyped = ref(false)
const board = ref<Board | null>(null)
const errors = ref<string[]>([])
const busy = ref(false)

const plan = computed(() =>
  project.value && (board.value || flow.value)
    ? planSteps(project.value, phases.value, board.value?.footprints ?? null, flow.value?.steps, chosenPhases.value)
    : null,
)
/** Without this, the file of another board would make a run in which nothing has a place. */
const wrongFile = computed(
  () => !!board.value && !!plan.value && plan.value.notInProject.length === board.value.footprints.length,
)
const stepsPerPhase = computed(() =>
  phases.value.map((_, index) => plan.value?.steps.filter((step) => step.phase === index).length ?? 0),
)
const problem = computed(() => phaseProblem(phases.value))
/** "Build again" repeats a run as it was. Otherwise the phases of the project come first. */
const ownPhases = computed(() => previous.value?.id !== route.query.from && !!project.value?.phases.length)
const linesWithoutPart = computed(() => project.value?.lines.filter((line) => !line.part).length ?? 0)

async function load() {
  try {
    ;[projects.value, runs.value] = await Promise.all([listProjects(), listRuns()])
    errors.value = []
    projectId.value = runs.value.find((run) => run.id === route.query.from)?.projectId ?? ''
  } catch (error) {
    errors.value = messagesOf(error)
  }
}

watch(projectId, async (id) => {
  project.value = previous.value = null
  try {
    const ofProject = runs.value.filter((run) => run.projectId === id)
    const last = ofProject.find((run) => run.id === route.query.from) ?? ofProject[0]
    const chosen = await getProject(id)
    // What the user saved to the project comes before the last run, but not before the run to build again.
    const run = last && (last.id === route.query.from || !chosen.flow) ? await getRun(last.id) : null
    const settings = run || chosen.phases.length ? null : await getPhaseSettings()
    if (id !== projectId.value) return
    project.value = chosen
    previous.value = run
    phases.value = run && !ownPhases.value ? phasesOf(run) : startPhases(settings?.phases ?? chosen.phases, flow.value)
    chosenPhases.value = {}
    if (!boardsTyped.value) boards.value = Math.min(chosen.plannedQuantity || last?.boards || 1, 200)
    errors.value = []
  } catch (error) {
    if (id === projectId.value) errors.value = messagesOf(error)
  }
})

async function readFile(event: Event) {
  const file = (event.target as HTMLInputElement).files?.[0]
  board.value = null
  errors.value = []
  if (!file) return
  try {
    board.value = readIbom(await file.text())
  } catch (error) {
    if (!(error instanceof NotAnIbom)) throw error
    errors.value = [`${file.name} isn't an iBOM file. Choose the HTML file that InteractiveHtmlBom made.`]
  }
}

/** Gives the run its picture of the board. Without it the run still works, and its page asks for the file. */
async function copyDrawing(runId: string) {
  try {
    const drawing = board.value
      ? board.value.drawing
      : await (previous.value ? getDrawing(previous.value.id) : getProjectDrawing(projectId.value))
    if (drawing) await saveDrawing(runId, drawing)
  } catch (error) {
    console.error(error)
  }
}

async function start() {
  if (!plan.value || boards.value === '') return
  busy.value = true
  try {
    const run = await startRun(
      projectId.value,
      boards.value,
      phases.value.map(({ name, kind }) => ({ name, kind })),
      plan.value.steps,
    )
    await copyDrawing(run.id)
    await router.push(`/assembly/${run.id}`)
  } catch (error) {
    errors.value = messagesOf(error)
  } finally {
    busy.value = false
  }
}

onMounted(load)
</script>

<template>
  <h1>New assembly run</h1>

  <div v-if="errors.length" class="errors" role="alert">
    <p v-for="message in errors" :key="message">{{ message }}</p>
    <button v-if="!projects" type="button" @click="load"><RotateCwIcon /> Try again</button>
  </div>

  <div v-if="projects && !projects.length" class="empty">
    <p>No projects yet. A run needs a project that lists the parts of the board.</p>
    <RouterLink to="/projects/new" class="button primary"><PlusIcon /> New project</RouterLink>
  </div>
  <form v-else-if="projects" @submit.prevent="start">
    <div class="fields">
      <div class="wide">
        <label for="project">Project</label>
        <select id="project" v-model="projectId" required>
          <option value="" disabled>Choose a project</option>
          <option v-for="item in projects" :key="item.id" :value="item.id">{{ item.name }}</option>
        </select>
      </div>
      <div>
        <label for="boards">Boards to build</label>
        <input
          id="boards"
          v-model="boards"
          type="number"
          required
          min="1"
          max="200"
          step="1"
          @input="boardsTyped = true"
        />
      </div>
      <div class="full">
        <label for="ibom">{{ flow ? 'New iBOM file, only if the board has changed' : 'iBOM file' }}</label>
        <input id="ibom" type="file" accept=".html,.htm" aria-describedby="ibom-help" @change="readFile" />
        <p id="ibom-help" class="muted">
          <template v-if="flow">
            Steps that you already have keep their phase and order. New ones go to the end.
          </template>
          <template v-else>
            The HTML file from KiCad's InteractiveHtmlBom plugin. It says where each part is.
          </template>
        </p>
      </div>
    </div>

    <template v-if="plan && !wrongFile">
      <PhaseEditor v-model="phases" :steps="stepsPerPhase" />
      <p v-if="problem" class="errors" role="alert">{{ problem }}</p>
      <p class="muted">
        Changes here are only for this run. To start new runs like this one, choose Save to project in the run. You can
        also change only the phases <RouterLink :to="`/projects/${projectId}?tab=phases`">in the project</RouterLink>.
      </p>

      <fieldset v-if="plan.notOnBoard.length" class="off-board">
        <legend>Parts without a place on the board</legend>
        <p class="muted">Choose the phase in which you use them, such as packaging for a box.</p>
        <div v-for="item in plan.notOnBoard" :key="item.lineId">
          <label :for="`phase ${item.lineId}`">{{ item.quantity }} × {{ item.name }}</label>
          <select
            :id="`phase ${item.lineId}`"
            :value="item.phase"
            @change="chosenPhases = { ...chosenPhases, [item.lineId]: ($event.target as HTMLSelectElement).value }"
          >
            <template v-for="phase in phases" :key="phase.key">
              <option v-if="phase.kind !== 'Test'" :value="phase.key">{{ phase.name }}</option>
            </template>
          </select>
        </div>
      </fieldset>
    </template>

    <div v-if="wrongFile" class="errors" role="alert">
      <p>None of the references in this file are in {{ project?.name }}. Is it the file of another board?</p>
    </div>
    <div v-else-if="plan" class="notice">
      <p v-if="!plan.steps.length">This project has no parts yet.</p>
      <p v-else>
        <template v-if="previous">
          {{ ownPhases ? 'Uses the phases of the project, and the' : 'Uses the phases,' }} mount order and board picture of your run from
          {{ new Date(previous.createdAt).toLocaleDateString() }}, with {{ previous.boards.length }}
          {{ previous.boards.length === 1 ? 'board' : 'boards' }}.
        </template>
        <template v-else-if="project?.flow">
          Uses the phases, mount order and board picture that you saved to the project on
          {{ new Date(project.flow.savedAt).toLocaleDateString() }}.
        </template>
        <strong>{{ plan.steps.length }} {{ plan.steps.length === 1 ? 'step' : 'steps' }} on each board.</strong>
        During the run you can still change their order and move them to another phase.
      </p>
      <p v-if="plan.notInProject.length">
        In the iBOM file but not in the project, so left out: {{ plan.notInProject.join(', ') }}.
      </p>
      <p v-if="linesWithoutPart">
        {{ linesWithoutPart }} {{ linesWithoutPart === 1 ? 'part' : 'parts' }} not chosen from your inventory yet. You can
        still place {{ linesWithoutPart === 1 ? 'it' : 'them' }}, but no stock changes.
      </p>
    </div>

    <div class="buttons end">
      <button type="submit" class="primary" :disabled="busy || wrongFile || !!problem || !plan?.steps.length"><PlayIcon /> Start run</button>
      <RouterLink to="/assembly" class="button"><XIcon /> Cancel</RouterLink>
    </div>
  </form>
  <p v-else-if="!errors.length" class="muted">Loading projects…</p>
</template>
