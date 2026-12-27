<script setup lang="ts">
import { PlusIcon, ReplaceIcon, RotateCwIcon } from '@lucide/vue'
import { onMounted, reactive, ref } from 'vue'
import { addSubstitute, getDashboard, messagesOf, planProject, type Dashboard, type DashboardProject, type Money, type Substitute } from '../api'
import { costText } from '../cost'
import { numberOf } from '../parts/partLabel'
import { amountText } from '../parts/units'
import StockCount from '../parts/StockCount.vue'
import VendorLinks from '../parts/VendorLinks.vue'
import TmeOrder from './TmeOrder.vue'

const dashboard = ref<Dashboard | null>(null)
const errors = ref<string[]>([])
/** What the user typed and the server doesn't have yet, by project. Reloading must not overwrite it. */
const drafts = reactive<Record<string, string>>({})

async function load() {
  try {
    dashboard.value = await getDashboard()
    errors.value = []
  } catch (error) {
    errors.value = messagesOf(error)
  }
}

/** Saves run one after another, so that the last number entered is the one that stays. */
let saving = Promise.resolve()

function save(project: DashboardProject, field: HTMLInputElement) {
  // The browser says what is wrong with the number, such as a fraction.
  if (!field.reportValidity()) return
  const typed = field.value
  saving = saving.then(async () => {
    try {
      await planProject(project.id, Number(typed))
      if (drafts[project.id] === typed) delete drafts[project.id]
      await load()
    } catch (error) {
      errors.value = messagesOf(error)
    }
  })
}

const linking = ref(false)

async function useInstead(missing: Substitute, similar: Substitute) {
  linking.value = true
  try {
    await addSubstitute(missing.id, similar.id)
    await load()
  } catch (error) {
    errors.value = messagesOf(error)
  } finally {
    linking.value = false
  }
}

const moneyText = (money: Money) => costText({ totals: [money], isEstimated: false })

/** Parts that aren't counted yet can only make the profit smaller. */
function profitText({ amount, currency }: Money, { boardCost, linesWithoutPart }: DashboardProject) {
  const text = moneyText({ amount: Math.abs(amount), currency })
  const incomplete = boardCost.withoutPrice > 0 || linesWithoutPart > 0
  if (amount < 0) return `${incomplete ? 'at least ' : boardCost.isEstimated ? 'about ' : ''}${text} loss`
  return `${incomplete ? 'at most ' : boardCost.isEstimated ? 'about ' : ''}${text} profit`
}

const format = (amount: number) => amount.toLocaleString()

function count(amount: number, one: string, many = `${one}s`) {
  return `${format(amount)} ${amount === 1 ? one : many}`
}

function firstOf(names: string[]) {
  return names.length > 2 ? `${names[0]} and ${names.length - 1} more parts` : names.join(' and ')
}

onMounted(load)
</script>

<template>
  <h1>Dashboard</h1>

  <div v-if="errors.length" class="errors" role="alert">
    <p v-for="message in errors" :key="message">{{ message }}</p>
    <button v-if="!dashboard" type="button" @click="load"><RotateCwIcon /> Try again</button>
  </div>

  <template v-if="dashboard?.projects.length">
    <h2>What you can build</h2>
    <p class="muted">
      Each project is counted as if it had your stock to itself, without the parts that open assembly runs still need.
      Enter how many you want to build to see what you need to order.
    </p>
    <table class="parts dashboard">
      <thead>
        <tr>
          <th scope="col">Project</th>
          <th scope="col" class="number">Can build</th>
          <th scope="col">Plan to build</th>
          <th scope="col">Cost and profit</th>
          <th scope="col">Missing</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="project in dashboard.projects" :key="project.id">
          <td class="part">
            <RouterLink :to="`/projects/${project.id}`">{{ project.name }}</RouterLink>
            <span v-if="project.finished" class="muted">
              <RouterLink to="/finished">{{ format(project.finished) }} finished in stock</RouterLink>
            </span>
            <span v-if="project.linesWithoutPart" class="muted">
              {{ count(project.linesWithoutPart, 'part') }} not chosen yet, so not counted
            </span>
          </td>
          <td data-label="Can build" class="number">
            <template v-if="project.buildable === null">Unknown</template>
            <strong v-else :class="{ out: project.buildable === 0 }">{{ format(project.buildable) }}</strong>
          </td>
          <td data-label="Plan to build" class="plan">
            <input
              type="number"
              required
              min="0"
              max="1000000"
              step="1"
              :value="drafts[project.id] ?? project.plannedQuantity"
              :aria-label="`How many ${project.name} to build`"
              @input="drafts[project.id] = ($event.target as HTMLInputElement).value"
              @change="save(project, $event.target as HTMLInputElement)"
            />
          </td>
          <td data-label="Cost and profit" class="cost-of-parts">
            <template v-if="project.boardCost.totals.length">
              {{ costText(project.boardCost) }} per board
              <span v-if="project.fixedCost.totals.length" class="more">
                <template v-if="project.partsCost.totals.length">Parts {{ costText(project.partsCost) }}, </template>
                {{ project.partsCost.totals.length ? 'fixed' : 'Fixed' }} {{ costText(project.fixedCost) }}
              </span>
            </template>
            <span v-if="project.boardCost.withoutPrice" class="more">
              {{ count(project.boardCost.withoutPrice, 'part') }} without a price
            </span>
            <span v-if="project.sellPrice" class="more">
              Sells for {{ moneyText(project.sellPrice) }}<template v-if="project.profit"
                >, <span :class="{ out: project.profit.amount < 0 }">{{ profitText(project.profit, project) }} per board</span></template
              >
            </span>
            <span v-if="project.plannedQuantity > 1 && project.planCost.totals.length" class="more">
              For all {{ format(project.plannedQuantity) }}: {{ costText(project.planCost) }} cost<template
                v-if="project.planProfit"
                >, <span :class="{ out: project.planProfit.amount < 0 }">{{ profitText(project.planProfit, project) }}</span></template
              >
            </span>
          </td>
          <td class="status">
            <p v-if="project.buildable === null" class="muted">
              {{ project.lines ? 'Choose its parts first.' : 'This project has no parts yet.' }}
            </p>
            <details v-else-if="project.missing.length">
              <summary>
                {{ count(project.missing.length, 'part') }} missing for
                {{ project.plannedQuantity > 1 ? `all ${format(project.plannedQuantity)}` : 'one board' }}
              </summary>
              <ul>
                <li v-for="part in project.missing" :key="part.partId">
                  <RouterLink :to="`/parts/${part.partId}`">{{ part.name }}</RouterLink
                  >:
                  <template v-if="part.unit">
                    {{ format(part.missing) }} × {{ amountText(part.packSize, part) }} missing.
                    {{ amountText(part.needed, part) }} needed, {{ format(part.available) }} available, but rests that are
                    too short don't count
                  </template>
                  <template v-else>
                    {{ format(part.missing) }} missing, {{ format(part.available) }} of {{ format(part.needed) }} available
                  </template>
                </li>
              </ul>
            </details>
            <p v-else-if="!project.sharedShortage.length">
              {{ project.plannedQuantity ? 'Nothing, you have enough.' : 'Nothing.' }}
              <span class="muted">Runs out first: {{ firstOf(project.limitedBy) }}.</span>
            </p>
            <p v-if="project.sharedShortage.length">
              You don't have enough {{ firstOf(project.sharedShortage) }} for all your plans together.
            </p>
            <p v-for="{ part, substitutes } in project.substituted" :key="part.id" class="muted">
              Counts substitutes for {{ numberOf(part) }}:
              {{ substitutes.map((s) => `${numberOf(s)} (${format(s.quantityInStock)} in stock)`).join(', ') }}.
            </p>
          </td>
        </tr>
      </tbody>
    </table>

    <template v-if="dashboard.similar.length">
      <h2>You may already have these</h2>
      <p class="muted">
        Parts in stock that list the same parameters as a missing one. If you use one as a substitute, the stock of both
        counts in every project. You can change that on the page of the part.
      </p>
      <ul class="substitutes">
        <li v-for="{ missing, similar } in dashboard.similar" :key="`${missing.id} ${similar.id}`">
          <span>
            <RouterLink :to="`/parts/${similar.id}`">{{ numberOf(similar) }}</RouterLink> for
            <RouterLink :to="`/parts/${missing.id}`">{{ numberOf(missing) }}</RouterLink>
            <span class="muted">{{ similar.name }}</span>
            <span v-if="missing.name !== similar.name" class="muted">Missing: {{ missing.name }}</span>
          </span>
          <span>{{ format(similar.quantityInStock) }} in stock</span>
          <button
            type="button"
            :disabled="linking"
            :aria-label="`Use ${numberOf(similar)} as a substitute for ${numberOf(missing)}`"
            @click="useInstead(missing, similar)"
          >
            <ReplaceIcon />
            Use as substitute
          </button>
        </li>
      </ul>
    </template>

    <h2>Parts to order</h2>
    <template v-if="dashboard.toOrder.length">
      <p class="muted">What your open assembly runs and all your plans need together, minus what you have in stock, with substitutes.</p>
      <p v-if="dashboard.orderCost.totals.length" class="order-cost">
        Ordering all of it will cost <strong>{{ costText(dashboard.orderCost) }}</strong
        >.
        <span v-if="dashboard.orderCost.withoutPrice" class="muted">
          {{ count(dashboard.orderCost.withoutPrice, 'part') }} without a price not counted.
        </span>
      </p>
      <TmeOrder :to-order="dashboard.toOrder" />
      <table class="parts">
        <thead>
          <tr>
            <th scope="col">Part</th>
            <th scope="col">For</th>
            <th scope="col">Vendors</th>
            <th scope="col" class="number">Needed</th>
            <th scope="col" class="number">In stock</th>
            <th scope="col" class="number">To order</th>
            <th scope="col" class="number">Cost</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="{ part, needed, missing, cost, projects } in dashboard.toOrder" :key="part.id">
            <td class="part">
              <RouterLink :to="`/parts/${part.id}`">{{ part.name }}</RouterLink>
              <span v-if="part.manufacturerPartNumber || part.manufacturer" class="muted">
                <span v-if="part.manufacturerPartNumber" class="code">{{ part.manufacturerPartNumber }}</span>
                {{ part.manufacturer }}
              </span>
            </td>
            <td data-label="For">{{ projects.join(', ') }}</td>
            <td data-label="Vendors"><VendorLinks :part="part" /></td>
            <td data-label="Needed" class="number">{{ amountText(needed, part) }}</td>
            <td data-label="In stock" class="number"><StockCount :part="part" /></td>
            <td data-label="To order" class="number out">
              {{ part.unit ? `${format(missing)} × ${amountText(part.packSize, part)}` : format(missing) }}
            </td>
            <td data-label="Cost" class="number">{{ costText(cost) || 'No price' }}</td>
          </tr>
        </tbody>
      </table>
    </template>
    <p v-else-if="dashboard.projects.some((p) => p.plannedQuantity)" class="empty">
      Nothing to order. The parts chosen for your plans are all in stock.
    </p>
    <p v-else class="empty">No plans yet. Enter how many of a project you want to build.</p>
  </template>
  <div v-else-if="dashboard" class="empty">
    <p>No projects yet. Create one to see how many you can build with the parts you have.</p>
    <RouterLink to="/projects/new" class="button primary"><PlusIcon /> New project</RouterLink>
  </div>
  <p v-else-if="!errors.length" class="muted">Loading dashboard…</p>
</template>
