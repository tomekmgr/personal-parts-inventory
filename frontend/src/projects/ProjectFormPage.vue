<script setup lang="ts">
import { ArrowLeftIcon, PlusIcon, SaveIcon, SearchIcon, Trash2Icon, XIcon } from '@lucide/vue'
import { computed, nextTick, onMounted, reactive, ref, useTemplateRef } from 'vue'
import { useRouter } from 'vue-router'
import {
  createProject,
  getPhaseSettings,
  getProject,
  getRun,
  listRuns,
  matchBom,
  messagesOf,
  updateProject,
  type BomMatches,
  type Candidate,
  type ProjectInput,
} from '../api'
import PhaseEditor from '../assembly/PhaseEditor.vue'
import { phaseProblem, phasesOf, startPhases, type PlannedPhase } from '../assembly/steps'
import { usualCurrency } from '../cost'
import StockCount from '../parts/StockCount.vue'
import VatNote from '../settings/VatNote.vue'
import { tme } from '../vendors'
import { guessColumns, readBom, readLines, type Bom, type Columns, type Field } from './bom'
import { keyOf, labelOf } from './candidates'
import PartPicker from './PartPicker.vue'
import { projectTabs, type ProjectTab } from './tabs'

const props = defineProps<{ id?: string; tab?: string }>()
const router = useRouter()

interface Row {
  key: number
  references: string
  value: string
  footprint: string
  partNumber: string
  /** An empty string while the field is cleared. */
  quantity: number | ''
  /** How many units of an itemized part each piece takes. An empty string while the user hasn't said. */
  unitsEach: number | ''
  candidates: Candidate[]
  /** Index of the chosen candidate, or -1 for none. */
  chosen: number
  /** Why the user should look at this line. */
  warning: string
  fromBom: boolean
}

interface CostRow {
  key: number
  name: string
  /** An empty string while the field is empty. */
  amount: number | ''
  currency: string
}

const form = reactive({
  name: '',
  notes: '',
  rows: [] as Row[],
  costs: [] as CostRow[],
  /** Empty if the project has no phases of its own. */
  phases: [] as PlannedPhase[],
  /** When the mount order was saved from a run, or null if there is none. */
  orderSavedAt: null as string | null,
  sellPrice: '' as number | '',
  sellCurrency: usualCurrency,
})
const ready = ref(!props.id)
const busy = ref<'match' | 'phases' | 'save' | null>(null)
const errors = ref<string[]>([])
const problems = ref<string[]>([])
const errorBox = useTemplateRef('errorBox')
const formElement = useTemplateRef('formElement')
const tabButtons = useTemplateRef('tabButtons')
const picker = useTemplateRef('picker')
const costNames = useTemplateRef('costNames')
let nextKey = 0

const bom = ref<Bom | null>(null)
const columns = ref<Columns>(guessColumns([]))
/** False after the file or its columns changed, until parts are looked for again. */
const matched = ref(false)
const bomLines = computed(() => (bom.value ? readLines(bom.value, columns.value) : { lines: [], leftOut: [], split: [] }))

const columnLabels: Record<Field, string> = {
  references: 'References',
  quantity: 'Quantity per board',
  value: 'Value',
  footprint: 'Footprint',
  partNumber: 'Part number',
  dnp: 'Do not populate',
}

const tabNames = Object.keys(projectTabs) as ProjectTab[]
const openTab = computed(() => tabNames.find((name) => name === props.tab) ?? 'parts')
/** The tab is in the address, so that other pages can link to it and reloading keeps it. */
const showTab = (tab: ProjectTab) => router.replace({ query: { tab } })

async function stepTab(event: KeyboardEvent) {
  const index = tabNames.indexOf(openTab.value)
  const target = {
    ArrowLeft: (index || tabNames.length) - 1,
    ArrowRight: (index + 1) % tabNames.length,
    Home: 0,
    End: tabNames.length - 1,
  }[event.key]
  if (target === undefined) return
  event.preventDefault()
  await showTab(tabNames[target]!)
  tabButtons.value?.[target]?.focus()
}

const phasesProblem = computed(() => (form.phases.length ? phaseProblem(form.phases) : ''))

const chosenOf = (row: Row) => row.candidates[row.chosen]
const withoutPart = computed(() => form.rows.filter((r) => !chosenOf(r)).length)
/** Rows can share a part. Each row without one counts as a different part. */
const differentParts = computed(
  () => new Set(form.rows.map(chosenOf).filter((c) => !!c).map(keyOf)).size + withoutPart.value,
)
const piecesPerBoard = computed(() => form.rows.reduce((sum, row) => sum + (row.quantity || 0), 0))
const newParts = computed(
  () => new Set(form.rows.map(chosenOf).filter((c) => c?.newPart).map((c) => keyOf(c!))).size,
)
/**
 * Warns about a part that lines with different values share, such as 100nF and 1uF.
 * That usually comes from a link that was copied in the schematic and not changed.
 */
function sharedWarning(row: Row) {
  const chosen = chosenOf(row)
  if (!row.fromBom || !row.value || !chosen) return ''
  const others = form.rows.filter(
    (other) =>
      other.fromBom &&
      other.value &&
      simplifyValue(other.value) !== simplifyValue(row.value) &&
      chosenOf(other) &&
      keyOf(chosenOf(other)!) === keyOf(chosen),
  )
  if (!others.length) return ''
  const list = others.map((other) => `${describe(other)} (${other.value})`).join(', ')
  return `Same part as ${list}, but this one is ${row.value}. Check the links.`
}
const simplifyValue = (value: string) => value.toLowerCase().replace(/\s/g, '')
const warningFor = (row: Row) => (row.chosen < 0 ? row.warning : sharedWarning(row))
const describe = (row: Row) => row.references || row.partNumber || row.value || `row ${form.rows.indexOf(row) + 1}`
/** Without the KiCad library, which takes up space and says little. */
const shortFootprint = (footprint: string) => footprint.slice(footprint.indexOf(':') + 1)
const text = (value: string) => value.trim() || null

function count(amount: number, one: string, many = `${one}s`) {
  return `${amount} ${amount === 1 ? one : many}`
}

async function run(action: 'match' | 'phases' | 'save', work: () => Promise<void>) {
  busy.value = action
  errors.value = []
  try {
    await work()
  } catch (error) {
    errors.value = messagesOf(error)
    await nextTick()
    errorBox.value?.focus()
  } finally {
    busy.value = null
  }
}

async function readFile(event: Event) {
  const file = (event.target as HTMLInputElement).files?.[0]
  matched.value = false
  bom.value = file ? readBom(await file.text()) : null
  columns.value = guessColumns(bom.value?.header ?? [], bom.value?.rows)
  if (file && !form.name.trim()) form.name = file.name.replace(/\.[^.]+$/, '')
}

function warningOf({ conflict, partNumber, linkNumber }: BomMatches['lines'][number]) {
  if (!conflict) return ''
  return partNumber && linkNumber && partNumber !== linkNumber
    ? `The part number is ${partNumber}, but the link is for ${linkNumber}. Choose the right one.`
    : 'The links are for different products. Choose the right one.'
}

const findParts = () =>
  run('match', async () => {
    const { lines } = bomLines.value
    const result = await matchBom(tme, lines.map((l) => ({ partNumber: text(l.partNumber), links: l.links })))
    const rows = lines.map((line, index): Row => {
      const match = result.lines[index]!
      return {
        key: nextKey++,
        references: line.references,
        value: line.value,
        footprint: line.footprint,
        partNumber: match.partNumber ?? '',
        quantity: line.quantity,
        unitsEach: '',
        candidates: match.candidates,
        chosen: match.candidates.length && !match.conflict ? 0 : -1,
        warning: warningOf(match),
        fromBom: true,
      }
    })
    form.rows = [...rows, ...form.rows.filter((r) => !r.fromBom)]
    problems.value = result.problems
    matched.value = true
  })

/** The line that the picker is open for. Null adds a new line. */
let picking: Row | null = null

function pick(row: Row | null) {
  picking = row
  picker.value?.open(
    `Choose a part for ${row ? describe(row) : 'this project'}`,
    row ? row.partNumber || row.value : '',
    row ? (chosenOf(row) ?? row.candidates[0]) : undefined,
  )
}

function choose(candidate: Candidate) {
  if (!picking) {
    form.rows.push({
      key: nextKey++,
      references: '',
      value: '',
      footprint: '',
      partNumber: '',
      quantity: 1,
      unitsEach: '',
      candidates: [candidate],
      chosen: 0,
      warning: '',
      fromBom: false,
    })
    return
  }

  const known = picking.candidates.findIndex((c) => keyOf(c) === keyOf(candidate))
  picking.chosen = known >= 0 ? known : picking.candidates.push(candidate) - 1
}

async function addCost() {
  form.costs.push({
    key: nextKey++,
    name: '',
    amount: '',
    currency: form.costs.at(-1)?.currency || form.sellCurrency || usualCurrency,
  })
  await nextTick()
  costNames.value?.at(-1)?.focus()
}

/** Starts with what a new run of the project would have now. */
const choosePhases = () =>
  run('phases', async () => {
    const last = props.id && (await listRuns()).find((item) => item.projectId === props.id)
    form.phases = last ? phasesOf(await getRun(last.id)) : startPhases((await getPhaseSettings()).phases)
  })

function toInput(): ProjectInput {
  return {
    name: form.name,
    notes: text(form.notes),
    lines: form.rows.map((row) => ({
      references: text(row.references),
      value: text(row.value),
      footprint: text(row.footprint),
      partNumber: text(row.partNumber),
      quantity: row.quantity || 0,
      unitsEach: chosenOf(row)?.existing?.unit ? row.unitsEach || 0 : null,
      partId: chosenOf(row)?.existing?.id ?? null,
      newPart: chosenOf(row)?.newPart ?? null,
    })),
    fixedCosts: form.costs.map(({ name, amount, currency }) => ({ name, amount: amount || 0, currency })),
    phases: form.phases.map(({ name, kind }) => ({ name, kind })),
    sellPrice: form.sellPrice === '' ? null : form.sellPrice,
    sellCurrency: form.sellPrice === '' ? null : form.sellCurrency,
  }
}

/** The browser can't point at a field in a closed tab, so this opens the tab first. */
async function submit() {
  const wrong = formElement.value?.querySelector(':is(input, select, textarea):invalid')
  if (!wrong) return save()
  const tab = tabNames.find((name) => wrong.closest(`#panel-${name}`))
  if (tab) await showTab(tab)
  await nextTick()
  formElement.value?.reportValidity()
}

const save = () =>
  run('save', async () => {
    await (props.id ? updateProject(props.id, toInput()) : createProject(toInput()))
    await router.push('/projects')
  })

onMounted(async () => {
  if (!props.id) return
  try {
    const project = await getProject(props.id)
    form.name = project.name
    form.notes = project.notes ?? ''
    form.rows = project.lines.map((line) => ({
      key: nextKey++,
      references: line.references ?? '',
      value: line.value ?? '',
      footprint: line.footprint ?? '',
      partNumber: line.partNumber ?? '',
      quantity: line.quantity,
      unitsEach: line.part?.unit ? line.unitsEach : '',
      candidates: line.part ? [{ existing: line.part, newPart: null }] : [],
      chosen: line.part ? 0 : -1,
      warning: '',
      fromBom: false,
    }))
    form.costs = project.fixedCosts.map((cost) => ({ key: nextKey++, ...cost }))
    form.phases = startPhases(project.phases)
    form.orderSavedAt = project.flow?.savedAt ?? null
    form.sellPrice = project.sellPrice ?? ''
    form.sellCurrency = project.sellCurrency ?? usualCurrency
    ready.value = true
  } catch (error) {
    errors.value = messagesOf(error)
  }
})
</script>

<template>
  <div class="page-head stays">
    <div>
      <h1>{{ id ? 'Edit project' : 'New project' }}</h1>
      <p v-if="bom && !matched" class="muted" role="status">Choose “Find parts” before you save.</p>
      <p v-if="phasesProblem && openTab !== 'phases'" class="muted" role="status">Phases: {{ phasesProblem }}</p>
    </div>
    <div v-if="ready" class="buttons">
      <button
        type="submit"
        form="project-form"
        class="primary"
        :disabled="busy !== null || (!!bom && !matched) || !!phasesProblem"
      >
        <SaveIcon />
        {{ busy === 'save' ? 'Saving…' : 'Save project' }}
      </button>
      <RouterLink to="/projects" class="button"><XIcon /> Cancel</RouterLink>
    </div>
  </div>

  <div v-if="errors.length" ref="errorBox" class="errors" role="alert" tabindex="-1">
    <p v-for="message in errors" :key="message">{{ message }}</p>
  </div>
  <p v-if="!ready && !errors.length" class="muted">Loading project…</p>
  <RouterLink v-if="!ready && errors.length" to="/projects" class="button"><ArrowLeftIcon /> Back to projects</RouterLink>

  <form v-if="ready" id="project-form" ref="formElement" novalidate @submit.prevent="submit">
    <div class="fields">
      <label class="wide">
        Name
        <input v-model="form.name" required maxlength="200" placeholder="Weather station" />
      </label>
      <label class="full">Notes <textarea v-model="form.notes" maxlength="4000" rows="2"></textarea></label>
    </div>

    <div class="tabs" role="tablist" aria-label="Sections of the project" @keydown="stepTab">
      <button
        v-for="name in tabNames"
        :id="`tab-${name}`"
        :key="name"
        ref="tabButtons"
        type="button"
        role="tab"
        :aria-selected="openTab === name"
        :aria-controls="`panel-${name}`"
        :tabindex="openTab === name ? 0 : -1"
        @click="showTab(name)"
      >
        {{ projectTabs[name] }}
      </button>
    </div>

    <!-- Closed tabs stay in the page, so that saving also checks the fields in them. -->
    <div v-show="openTab === 'parts'" id="panel-parts" class="tab-panel" role="tabpanel" aria-labelledby="tab-parts">
      <section v-if="!id" aria-labelledby="bom-title">
        <h2 id="bom-title">KiCad bill of materials</h2>
        <p id="bom-help" class="muted">
          Optional. In KiCad's schematic editor, choose Tools, then Generate Bill of Materials, and export a CSV file.
        </p>
        <label>
          CSV file
          <input type="file" accept=".csv,.tsv,.txt,text/csv" aria-describedby="bom-help" @change="readFile" />
        </label>

        <template v-if="bom">
          <h3>Which column holds what?</h3>
          <div class="fields">
            <label v-for="(label, field) in columnLabels" :key="field">
              {{ label }}
              <select v-model="columns[field]" @change="matched = false">
                <option :value="null">Not in this file</option>
                <option v-for="(name, index) in bom.header" :key="index" :value="index">
                  {{ name || `Column ${index + 1}` }}
                </option>
              </select>
            </label>
          </div>
          <p class="muted" role="status">
            <template v-if="bomLines.lines.length">
              {{ count(bomLines.lines.length, 'row') }} found. Links to TME products are used from any column.
            </template>
            <template v-else>No rows found. Check that the file is a CSV file, and that the columns are right.</template>
            <template v-if="bomLines.leftOut.length">
              Left out, because they are marked “do not populate”: {{ bomLines.leftOut.join(', ') }}.
            </template>
            <template v-if="bomLines.split.length">
              Made one row for each component, because each has its own link: {{ bomLines.split.join('; ') }}. Check that
              each got the right one.
            </template>
          </p>
          <button
            type="button"
            :class="{ primary: !matched }"
            :disabled="busy !== null || !bomLines.lines.length"
            @click="findParts"
          >
            <SearchIcon />
            {{ busy === 'match' ? 'Finding parts…' : matched ? 'Find parts again' : 'Find parts' }}
          </button>
        </template>
      </section>

      <h2>Parts for one board</h2>
      <div v-for="problem in problems" :key="problem" class="notice">
        Only your inventory was searched. {{ problem }}
    </div>
    <p v-if="!form.rows.length" class="muted">No parts yet.</p>
    <p v-else class="muted" role="status">
      {{ count(differentParts, 'different part') }}, {{ count(piecesPerBoard, 'piece') }} per board.
      <template v-if="newParts">
        Saving adds {{ count(newParts, 'new part') }} to your inventory, with 0 in stock.
      </template>
      <template v-if="withoutPart">
        {{ count(withoutPart, 'part') }} not chosen yet. You can save now and choose later.
      </template>
    </p>

    <table v-if="form.rows.length" class="parts lines">
      <thead>
        <tr>
          <th scope="col">References</th>
          <th scope="col">Value</th>
          <th scope="col">Part</th>
          <th scope="col" class="number">In stock</th>
          <th scope="col">Per board</th>
          <th scope="col"><span class="visually-hidden">Actions</span></th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="(row, index) in form.rows" :key="row.key">
          <td>
            <input
              v-model="row.references"
              maxlength="4000"
              :title="row.references"
              :aria-label="`References of row ${index + 1}`"
            />
          </td>
          <td data-label="Value">
            {{ row.value }}
            <span v-if="row.footprint" class="muted footprint" :title="row.footprint">{{
              shortFootprint(row.footprint)
            }}</span>
          </td>
          <td class="choice">
            <select v-model="row.chosen" :aria-label="`Part for ${describe(row)}`" :class="{ out: row.chosen < 0 }">
              <option :value="-1">
                No part yet{{ row.partNumber && !row.candidates.length ? ` (${row.partNumber})` : '' }}
              </option>
              <option v-for="(candidate, option) in row.candidates" :key="keyOf(candidate)" :value="option">
                {{ labelOf(candidate) }}
              </option>
            </select>
            <p v-if="warningFor(row)" class="out">{{ warningFor(row) }}</p>
            <button type="button" class="quiet" :aria-label="`Find a part for ${describe(row)}`" @click="pick(row)">
              <SearchIcon />
              {{ row.candidates.length ? 'Find another part' : 'Find a part' }}
            </button>
          </td>
          <td data-label="In stock" class="number">
            <template v-if="chosenOf(row)?.existing">
              <StockCount :part="chosenOf(row)!.existing!" />
            </template>
            <template v-else-if="chosenOf(row)">New</template>
          </td>
          <td data-label="Per board">
            <input
              v-model="row.quantity"
              type="number"
              required
              min="1"
              max="1000000"
              step="1"
              :aria-label="`Quantity per board of ${describe(row)}`"
            />
            <label v-if="chosenOf(row)?.existing?.unit" class="units-each">
              × <input
                v-model="row.unitsEach"
                type="number"
                required
                min="1"
                :max="chosenOf(row)!.existing!.packSize"
                step="1"
                :aria-label="`${chosenOf(row)!.existing!.unit} for each piece of ${describe(row)}`"
              />
              {{ chosenOf(row)!.existing!.unit }}
            </label>
          </td>
          <td class="actions">
            <button
              type="button"
              class="quiet"
              :aria-label="`Remove ${describe(row)}`"
              @click="form.rows.splice(index, 1)"
            >
              <Trash2Icon />
              Remove
            </button>
          </td>
        </tr>
      </tbody>
    </table>
    <button type="button" class="add" @click="pick(null)"><PlusIcon /> Add a part</button>
    </div>

    <div v-show="openTab === 'costs'" id="panel-costs" class="tab-panel" role="tabpanel" aria-labelledby="tab-costs">
      <h2>Costs and sell price of one board</h2>
      <p class="muted">
        Add what isn't in your inventory, such as cables, tubing or the bare board. It raises the cost, but isn't a step of
        the build. The dashboard shows the full cost and the profit. <VatNote />
      </p>
      <fieldset v-for="(cost, index) in form.costs" :key="cost.key" class="fixed-cost">
        <legend class="visually-hidden">Fixed cost {{ index + 1 }}</legend>
        <label>
          Name
          <input ref="costNames" v-model="cost.name" required maxlength="100" placeholder="Cables" />
        </label>
        <label>
          Cost per board
          <input v-model="cost.amount" type="number" required min="0" max="999999999" step="any" />
        </label>
        <label>
          Currency
          <input
            v-model="cost.currency"
            required
            class="currency"
            maxlength="3"
            pattern="[A-Za-z]{3}"
            title="A three-letter code, such as EUR"
            placeholder="EUR"
          />
        </label>
        <button
          type="button"
          class="quiet"
          :aria-label="`Remove ${cost.name || `fixed cost ${index + 1}`}`"
          @click="form.costs.splice(index, 1)"
        >
          <Trash2Icon />
          Remove
        </button>
      </fieldset>
      <button type="button" class="add" @click="addCost"><PlusIcon /> Add a fixed cost</button>
      <div class="fixed-cost sell">
        <label>
          Sell price
          <input v-model="form.sellPrice" type="number" min="0" max="999999999" step="any" placeholder="Not for sale" />
        </label>
        <label>
          Currency
          <input
            v-model="form.sellCurrency"
            :required="form.sellPrice !== ''"
            class="currency"
            maxlength="3"
            pattern="[A-Za-z]{3}"
            title="A three-letter code, such as EUR"
            placeholder="EUR"
          />
        </label>
      </div>
    </div>

    <div v-show="openTab === 'phases'" id="panel-phases" class="tab-panel" role="tabpanel" aria-labelledby="tab-phases">
      <h2>Phases of a new assembly run</h2>
      <template v-if="form.phases.length">
        <p class="muted">
          New runs of this project start with these phases. You can still change them for a single run. “Build again” keeps
          the phases of the run that you repeat.
        </p>
        <p v-if="form.orderSavedAt">
          They also start with the mount order that you saved from a run on
          {{ new Date(form.orderSavedAt).toLocaleDateString() }}. To replace it, choose “Save to project” in a run.
        </p>
        <PhaseEditor v-model="form.phases" />
        <p v-if="phasesProblem" class="errors" role="alert">{{ phasesProblem }}</p>
        <button type="button" class="add" @click="form.phases = []"><Trash2Icon /> {{ form.orderSavedAt ? 'Remove the phases and the mount order' : "Remove the project's own phases" }}</button>
      </template>
      <template v-else>
        <p class="muted">
          This project has no phases of its own. A new run starts with those of the last run, and the first run with those
          from <RouterLink to="/settings">Settings</RouterLink>. To keep the phases and the mount order of a run, choose “Save
          to project” in it.
        </p>
        <button type="button" class="add" :disabled="busy !== null" @click="choosePhases">
          <PlusIcon /> Set phases for this project
        </button>
      </template>
    </div>
  </form>

  <PartPicker ref="picker" @choose="choose" />
</template>
