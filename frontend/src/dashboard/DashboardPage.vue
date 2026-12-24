<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { getDashboard, messagesOf, planProject, type Dashboard, type DashboardProject } from '../api'
import VendorLinks from '../parts/VendorLinks.vue'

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
    <button v-if="!dashboard" type="button" @click="load">Try again</button>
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
          <th scope="col">Missing</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="project in dashboard.projects" :key="project.id">
          <td class="part">
            <RouterLink :to="`/projects/${project.id}`">{{ project.name }}</RouterLink>
            <span v-if="project.linesWithoutPart" class="muted">
              {{ count(project.linesWithoutPart, 'line has', 'lines have') }} no part yet and
              {{ project.linesWithoutPart === 1 ? "isn't" : "aren't" }} counted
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
                  >: {{ format(part.missing) }} missing, {{ format(part.available) }} of {{ format(part.needed) }}
                  available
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
          </td>
        </tr>
      </tbody>
    </table>

    <h2>Parts to order</h2>
    <template v-if="dashboard.toOrder.length">
      <p class="muted">What your open assembly runs and all your plans need together, minus what you have in stock.</p>
      <table class="parts">
        <thead>
          <tr>
            <th scope="col">Part</th>
            <th scope="col">For</th>
            <th scope="col">Vendors</th>
            <th scope="col" class="number">Needed</th>
            <th scope="col" class="number">In stock</th>
            <th scope="col" class="number">To order</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="{ part, needed, missing, projects } in dashboard.toOrder" :key="part.id">
            <td class="part">
              <RouterLink :to="`/parts/${part.id}`">{{ part.name }}</RouterLink>
              <span v-if="part.manufacturerPartNumber || part.manufacturer" class="muted">
                <span v-if="part.manufacturerPartNumber" class="code">{{ part.manufacturerPartNumber }}</span>
                {{ part.manufacturer }}
              </span>
            </td>
            <td data-label="For">{{ projects.join(', ') }}</td>
            <td data-label="Vendors"><VendorLinks :part="part" /></td>
            <td data-label="Needed" class="number">{{ format(needed) }}</td>
            <td data-label="In stock" class="number">{{ format(part.quantityInStock) }}</td>
            <td data-label="To order" class="number out">{{ format(missing) }}</td>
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
    <RouterLink to="/projects/new" class="button primary">New project</RouterLink>
  </div>
  <p v-else-if="!errors.length" class="muted">Loading dashboard…</p>
</template>
