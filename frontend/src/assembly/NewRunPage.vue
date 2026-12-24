<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import {
  getDrawing,
  getProject,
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
import { planSteps } from './steps'

const route = useRoute()
const router = useRouter()
const projects = ref<ProjectSummary[] | null>(null)
const runs = ref<AssemblyRunSummary[]>([])
const projectId = ref('')
const project = ref<Project | null>(null)
/** The run that "Build again" was chosen for, or else the project's last run. Its flow is used again. */
const previous = ref<AssemblyRun | null>(null)
const boards = ref<number | ''>(1)
/** The user's own number stays when the project's plan arrives or another project is chosen. */
const boardsTyped = ref(false)
const board = ref<Board | null>(null)
const errors = ref<string[]>([])
const busy = ref(false)

const plan = computed(() =>
  project.value && (board.value || previous.value)
    ? planSteps(project.value, board.value?.footprints ?? null, previous.value?.steps)
    : null,
)
/** Without this, the file of another board would make a run in which nothing has a place. */
const wrongFile = computed(
  () => !!board.value && !!plan.value && plan.value.notInProject.length === board.value.footprints.length,
)
const stepsIn = (session: 'Top' | 'Bottom') => plan.value?.steps.filter((step) => step.session === session).length ?? 0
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
    const [chosen, run] = await Promise.all([getProject(id), last ? getRun(last.id) : null])
    if (id !== projectId.value) return
    project.value = chosen
    previous.value = run
    if (!boardsTyped.value) boards.value = Math.min(chosen.plannedQuantity || run?.boards.length || 1, 200)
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
    const drawing = board.value ? board.value.drawing : previous.value && (await getDrawing(previous.value.id))
    if (drawing) await saveDrawing(runId, drawing)
  } catch (error) {
    console.error(error)
  }
}

async function start() {
  if (!plan.value || boards.value === '') return
  busy.value = true
  try {
    const run = await startRun(projectId.value, boards.value, plan.value.steps)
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
    <button v-if="!projects" type="button" @click="load">Try again</button>
  </div>

  <div v-if="projects && !projects.length" class="empty">
    <p>No projects yet. A run needs a project that lists the parts of the board.</p>
    <RouterLink to="/projects/new" class="button primary">New project</RouterLink>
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
        <label for="ibom">{{ previous ? 'New iBOM file, only if the board has changed' : 'iBOM file' }}</label>
        <input id="ibom" type="file" accept=".html,.htm" aria-describedby="ibom-help" @change="readFile" />
        <p id="ibom-help" class="muted">
          <template v-if="previous">
            Steps that you already have keep their session and order. New ones go to the end.
          </template>
          <template v-else>
            The HTML file from KiCad's InteractiveHtmlBom plugin. It says where each part is.
          </template>
        </p>
      </div>
    </div>

    <div v-if="wrongFile" class="errors" role="alert">
      <p>None of the references in this file are in {{ project?.name }}. Is it the file of another board?</p>
    </div>
    <div v-else-if="plan" class="notice">
      <p v-if="!plan.steps.length">This project has no parts yet.</p>
      <p v-else>
        <template v-if="previous">
          Uses the sessions, mount order and board picture of your run from
          {{ new Date(previous.createdAt).toLocaleDateString() }}, with {{ previous.boards.length }}
          {{ previous.boards.length === 1 ? 'board' : 'boards' }}.
        </template>
        <strong>{{ stepsIn('Top') }} steps for the top side, {{ stepsIn('Bottom') }} for the bottom.</strong>
        You can change the order at any time during the run.
      </p>
      <p v-if="plan.notOnBoard.length">
        Not {{ board ? 'in the iBOM file' : 'in your last run' }}, so placed at the end of the bottom side:
        {{ plan.notOnBoard.join(', ') }}.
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
      <button type="submit" class="primary" :disabled="busy || wrongFile || !plan?.steps.length">Start run</button>
      <RouterLink to="/assembly" class="button">Cancel</RouterLink>
    </div>
  </form>
  <p v-else-if="!errors.length" class="muted">Loading projects…</p>
</template>
