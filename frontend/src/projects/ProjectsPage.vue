<script setup lang="ts">
import { PlusIcon, RotateCwIcon, Trash2Icon, XIcon } from '@lucide/vue'
import { onMounted, ref } from 'vue'
import { deleteProject, listProjects, messagesOf, type ProjectSummary } from '../api'
import { costText } from '../cost'

const projects = ref<ProjectSummary[] | null>(null)
const errors = ref<string[]>([])
const removing = ref<ProjectSummary | null>(null)
const busy = ref(false)
const dialog = ref<HTMLDialogElement>()

async function load() {
  try {
    projects.value = await listProjects()
    errors.value = []
  } catch (error) {
    errors.value = messagesOf(error)
  }
}

function askToRemove(project: ProjectSummary) {
  removing.value = project
  dialog.value?.showModal()
}

async function remove() {
  if (!removing.value) return
  busy.value = true
  try {
    await deleteProject(removing.value.id)
    await load()
  } catch (error) {
    const messages = messagesOf(error)
    await load()
    errors.value = messages
  } finally {
    busy.value = false
    dialog.value?.close()
  }
}

onMounted(load)
</script>

<template>
  <div class="page-head">
    <h1>Projects</h1>
    <RouterLink to="/projects/new" class="button primary"><PlusIcon /> New project</RouterLink>
  </div>

  <div v-if="errors.length" class="errors" role="alert">
    <p v-for="message in errors" :key="message">{{ message }}</p>
    <button v-if="!projects" type="button" @click="load"><RotateCwIcon /> Try again</button>
  </div>

  <table v-if="projects?.length" class="parts">
    <thead>
      <tr>
        <th scope="col">Project</th>
        <th scope="col" class="number">Different parts</th>
        <th scope="col" class="number">Pieces per board</th>
        <th scope="col" class="number">Sell price</th>
        <th scope="col"><span class="visually-hidden">Actions</span></th>
      </tr>
    </thead>
    <tbody>
      <tr v-for="project in projects" :key="project.id">
        <td class="part">
          <RouterLink :to="`/projects/${project.id}`">{{ project.name }}</RouterLink>
          <span v-if="project.notes" class="muted">{{ project.notes }}</span>
          <span v-if="project.linesWithoutPart" class="todo">
            {{ project.linesWithoutPart }} {{ project.linesWithoutPart === 1 ? 'part' : 'parts' }} not chosen yet
          </span>
        </td>
        <td data-label="Different parts" class="number">{{ project.parts }}</td>
        <td data-label="Pieces per board" class="number">{{ project.piecesPerBoard }}</td>
        <td data-label="Sell price" class="number">
          <template v-if="project.sellPrice">{{ costText({ totals: [project.sellPrice], isEstimated: false }) }}</template>
          <span v-else class="muted">Not set</span>
        </td>
        <td class="actions">
          <button type="button" class="quiet" :aria-label="`Remove ${project.name}`" @click="askToRemove(project)">
            <Trash2Icon />
            Remove
          </button>
        </td>
      </tr>
    </tbody>
  </table>
  <div v-else-if="projects" class="empty">
    <p>No projects yet. Create the first one from a KiCad bill of materials, or choose its parts yourself.</p>
  </div>
  <p v-else-if="!errors.length" class="muted">Loading projects…</p>

  <dialog ref="dialog" aria-labelledby="remove-title" @close="removing = null">
    <h2 id="remove-title">Remove {{ removing?.name }}?</h2>
    <p>This deletes the project and its list of parts. The parts stay in your inventory. You can't undo it.</p>
    <div class="buttons">
      <button type="button" class="danger" :disabled="busy" @click="remove"><Trash2Icon /> Remove project</button>
      <button type="button" autofocus @click="dialog?.close()"><XIcon /> Cancel</button>
    </div>
  </dialog>
</template>
