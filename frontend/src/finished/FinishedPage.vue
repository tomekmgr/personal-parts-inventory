<script setup lang="ts">
import {
  BanknoteIcon,
  PackageMinusIcon,
  PackagePlusIcon,
  RotateCwIcon,
  Trash2Icon,
  Undo2Icon,
  XIcon,
} from '@lucide/vue'
import { computed, onMounted, reactive, ref, useTemplateRef } from 'vue'
import {
  addFinishedBoards,
  deleteFinishedBoard,
  getDashboard,
  listFinishedBoards,
  messagesOf,
  putBackBoard,
  takeOutBoard,
  type DashboardProject,
  type FinishedBoard,
  type LeaveReason,
} from '../api'
import { addCosts, costText, dateText, today, usualCurrency } from '../cost'
import VatNote from '../settings/VatNote.vue'
import { stockByProject } from './stock'

const reasons: Record<LeaveReason, string> = { GivenAway: 'Given away', OwnUse: 'Own use', Broken: 'Broken' }

const boards = ref<FinishedBoard[] | null>(null)
const projects = ref<DashboardProject[]>([])
const errors = ref<string[]>([])
const busy = ref(false)

const added = reactive({
  projectId: '',
  quantity: 1 as number | '',
  finishedOn: today(),
  cost: '' as number | '',
  currency: usualCurrency,
})
const leaving = ref<FinishedBoard | null>(null)
const leave = reactive({ reason: 'GivenAway' as LeaveReason, date: today(), note: '' })
const leaveErrors = ref<string[]>([])
const leaveDialog = useTemplateRef('leaveDialog')
const removing = ref<FinishedBoard | null>(null)
const removeDialog = useTemplateRef('removeDialog')

const left = computed(() =>
  (boards.value ?? []).filter((board) => board.left).sort((a, b) => b.left!.date.localeCompare(a.left!.date)),
)
const groups = computed(() =>
  stockByProject(boards.value ?? []).map((stock) => ({ ...stock, cost: addCosts(stock.boards.map((board) => board.cost)) })),
)
const total = computed(() => addCosts(groups.value.map((group) => group.cost)))
const inStock = computed(() => groups.value.reduce((sum, group) => sum + group.boards.length, 0))

const count = (amount: number) => `${amount.toLocaleString()} ${amount === 1 ? 'board' : 'boards'}`
const nameOf = (board: FinishedBoard) => (board.boardNumber ? `Board ${board.boardNumber}` : 'Added by hand')
/** Tells screen readers which one of many similar buttons this is. */
const labelOf = (board: FinishedBoard) =>
  `${board.projectName}, ${nameOf(board).toLowerCase()}, finished ${dateText(board.finishedOn)}`

async function load() {
  try {
    boards.value = await listFinishedBoards()
    errors.value = []
  } catch (error) {
    errors.value = messagesOf(error)
  }
}

/** Returns what went wrong. Empty if nothing did. */
async function run(work: () => Promise<void>) {
  busy.value = true
  try {
    await work()
    return []
  } catch (error) {
    return messagesOf(error)
  } finally {
    busy.value = false
  }
}

/** Suggests what a board of the project costs today, if that is one amount. */
function suggestCost() {
  const totals = projects.value.find((project) => project.id === added.projectId)?.boardCost.totals ?? []
  added.cost = totals.length === 1 ? Number(totals[0]!.amount.toFixed(2)) : ''
  added.currency = totals.length === 1 ? totals[0]!.currency : usualCurrency
}

async function add() {
  const failed = await run(() =>
    addFinishedBoards({
      projectId: added.projectId,
      quantity: Number(added.quantity),
      finishedOn: added.finishedOn,
      cost: added.cost === '' ? null : added.cost,
      currency: added.cost === '' ? null : added.currency,
    }),
  )
  if (!failed.length) {
    added.quantity = 1
    await load()
  } else errors.value = failed
}

function askToTakeOut(board: FinishedBoard) {
  Object.assign(leave, { reason: 'GivenAway', date: today(), note: '' })
  leaveErrors.value = []
  leaving.value = board
  leaveDialog.value?.showModal()
}

async function takeOut() {
  const { id } = leaving.value!
  leaveErrors.value = await run(() => takeOutBoard(id, { ...leave, note: leave.note.trim() || null }))
  if (leaveErrors.value.length) return
  leaveDialog.value?.close()
  await load()
}

async function putBack(board: FinishedBoard) {
  const failed = await run(() => putBackBoard(board.id))
  await load()
  if (failed.length) errors.value = failed
}

function askToRemove(board: FinishedBoard) {
  removing.value = board
  removeDialog.value?.showModal()
}

async function remove() {
  const { id } = removing.value!
  const failed = await run(() => deleteFinishedBoard(id))
  removeDialog.value?.close()
  await load()
  if (failed.length) errors.value = failed
}

onMounted(async () => {
  await load()
  try {
    projects.value = (await getDashboard()).projects
  } catch {
    // Only the form needs them. It says so when there is no project to choose.
  }
})
</script>

<template>
  <h1>Finished boards</h1>
  <p class="muted">
    A board of an assembly run comes here by itself when its last phase is done. It keeps the cost that it had then.
  </p>

  <div v-if="errors.length" class="errors" role="alert">
    <p v-for="message in errors" :key="message">{{ message }}</p>
    <button v-if="!boards" type="button" @click="load"><RotateCwIcon /> Try again</button>
  </div>

  <template v-if="groups.length">
    <p>
      <strong>{{ count(inStock) }}</strong> in stock<template v-if="total.totals.length"
        >, which cost <strong>{{ costText(total) }}</strong></template
      >.
    </p>
    <details v-for="group in groups" :key="group.key" class="stocked" :open="groups.length === 1">
      <summary>
        {{ group.projectName }}
        <span class="muted">
          {{ count(group.boards.length) }}<template v-if="group.cost.totals.length">, {{ costText(group.cost) }}</template>
        </span>
      </summary>
      <p>
        <RouterLink :to="{ path: '/sales', query: { project: group.key } }" class="button"><BanknoteIcon /> Sell {{ group.projectName }}</RouterLink>
      </p>
      <table class="parts">
        <thead>
          <tr>
            <th scope="col">Board</th>
            <th scope="col">Finished</th>
            <th scope="col" class="number">Cost</th>
            <th scope="col"><span class="visually-hidden">Actions</span></th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="board in group.boards" :key="board.id">
            <td class="part">
              <RouterLink v-if="board.runId" :to="`/assembly/${board.runId}`">{{ nameOf(board) }}</RouterLink>
              <template v-else>{{ nameOf(board) }}</template>
            </td>
            <td data-label="Finished">{{ dateText(board.finishedOn) }}</td>
            <td data-label="Cost" class="number">
              {{ costText(board.cost) || 'Unknown' }}
              <span v-if="board.cost.withoutPrice && board.cost.totals.length" class="more">Some parts had no price</span>
            </td>
            <td class="actions">
              <button type="button" :aria-label="`Take out ${labelOf(board)}`" @click="askToTakeOut(board)">
                <PackageMinusIcon />
                Take out
              </button>
              <button
                type="button"
                class="quiet"
                :aria-label="`Remove ${labelOf(board)}`"
                @click="askToRemove(board)"
              >
                <Trash2Icon />
                Remove
              </button>
            </td>
          </tr>
        </tbody>
      </table>
    </details>
  </template>
  <div v-else-if="boards" class="empty">
    <p>No finished boards in stock. Finish one in an assembly run, or add those that you have below.</p>
  </div>
  <p v-else-if="!errors.length" class="muted">Loading finished boards…</p>

  <details v-if="left.length" class="stocked">
    <summary>Left without a sale <span class="muted">{{ count(left.length) }}</span></summary>
    <table class="parts">
      <thead>
        <tr>
          <th scope="col">Board</th>
          <th scope="col">Left</th>
          <th scope="col" class="number">Cost</th>
          <th scope="col"><span class="visually-hidden">Actions</span></th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="board in left" :key="board.id">
          <td class="part">
            {{ board.projectName }}
            <span class="muted">{{ nameOf(board) }}</span>
          </td>
          <td data-label="Left">
            {{ dateText(board.left!.date) }}
            <span class="more">
              {{ reasons[board.left!.reason] }}<template v-if="board.left!.note">: {{ board.left!.note }}</template>
            </span>
          </td>
          <td data-label="Cost" class="number">{{ costText(board.cost) || 'Unknown' }}</td>
          <td class="actions">
            <button type="button" :disabled="busy" :aria-label="`Put back ${labelOf(board)}`" @click="putBack(board)">
              <Undo2Icon />
              Put back
            </button>
          </td>
        </tr>
      </tbody>
    </table>
  </details>

  <section v-if="boards" aria-labelledby="add-title">
    <h2 id="add-title">Add boards that you already have</h2>
    <p class="muted">For boards that you didn't build in an assembly run here. <VatNote /></p>
    <p v-if="!projects.length" class="muted">Create a project first.</p>
    <form v-else class="stock-boards" @submit.prevent="add">
      <label>
        Project
        <select v-model="added.projectId" required @change="suggestCost">
          <option value="" disabled>Choose a project</option>
          <option v-for="project in projects" :key="project.id" :value="project.id">{{ project.name }}</option>
        </select>
      </label>
      <label>Boards <input v-model="added.quantity" type="number" required min="1" max="1000" step="1" /></label>
      <label>Finished on <input v-model="added.finishedOn" type="date" required min="2000-01-01" :max="today()" /></label>
      <label>
        Cost per board
        <input v-model="added.cost" type="number" min="0" max="999999999" step="any" placeholder="Unknown" />
      </label>
      <label>
        Currency
        <input
          v-model="added.currency"
          :required="added.cost !== ''"
          class="currency"
          maxlength="3"
          pattern="[A-Za-z]{3}"
          title="A three-letter code, such as EUR"
          placeholder="EUR"
        />
      </label>
      <button type="submit" :disabled="busy"><PackagePlusIcon /> Add to stock</button>
    </form>
  </section>

  <dialog ref="leaveDialog" aria-labelledby="leave-title" @close="leaving = null">
    <h2 id="leave-title">Take out {{ leaving?.projectName }}, {{ leaving && nameOf(leaving).toLowerCase() }}</h2>
    <div v-if="leaveErrors.length" class="errors" role="alert">
      <p v-for="message in leaveErrors" :key="message">{{ message }}</p>
    </div>
    <form class="dialog-fields" @submit.prevent="takeOut">
      <label>
        Reason
        <select v-model="leave.reason">
          <option v-for="(text, reason) in reasons" :key="reason" :value="reason">{{ text }}</option>
        </select>
      </label>
      <label>Date <input v-model="leave.date" type="date" required min="2000-01-01" :max="today()" /></label>
      <label>Note <input v-model="leave.note" maxlength="500" placeholder="Such as who got it" /></label>
      <div class="buttons">
        <button type="submit" class="primary" :disabled="busy"><PackageMinusIcon /> Take out</button>
        <button type="button" @click="leaveDialog?.close()"><XIcon /> Cancel</button>
      </div>
    </form>
  </dialog>

  <dialog ref="removeDialog" aria-labelledby="remove-title" @close="removing = null">
    <h2 id="remove-title">Remove {{ removing?.projectName }}, {{ removing && nameOf(removing).toLowerCase() }}?</h2>
    <p>
      Use this only if the board should never have been here. If you gave it away or it broke, choose Take out. You can't
      undo this.
    </p>
    <div class="buttons">
      <button type="button" class="danger" :disabled="busy" @click="remove"><Trash2Icon /> Remove board</button>
      <button type="button" autofocus @click="removeDialog?.close()"><XIcon /> Cancel</button>
    </div>
  </dialog>
</template>
