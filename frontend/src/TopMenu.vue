<script setup lang="ts">
import { ChevronDownIcon, SettingsIcon } from '@lucide/vue'
import { onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'

const groups = [
  {
    name: 'Build',
    links: [
      { to: '/projects', name: 'Projects' },
      { to: '/assembly', name: 'Assembly' },
      { to: '/finished', name: 'Finished' },
    ],
  },
  {
    name: 'Money',
    links: [
      { to: '/sales', name: 'Sales' },
      { to: '/spending', name: 'Spending' },
      { to: '/balance', name: 'Balance' },
    ],
  },
]

const route = useRoute()
const nav = ref<HTMLElement>()
const openGroup = ref('')

// Pages below a page count too, such as one project below Projects.
const isCurrent = (to: string) => route.path === to || route.path.startsWith(`${to}/`)

function close() {
  openGroup.value = ''
}

function closeWithEscape(event: KeyboardEvent) {
  if (!openGroup.value) return
  const group = (event.currentTarget as HTMLElement).querySelector('button')
  close()
  group?.focus()
}

function closeWhenFocusLeaves(event: FocusEvent) {
  const group = event.currentTarget as HTMLElement
  // Without a next element, the press was on something that can't have the focus. closeOnPressOutside handles that.
  if (event.relatedTarget && !group.contains(event.relatedTarget as Node)) close()
}

function closeOnPressOutside(event: Event) {
  if (!nav.value?.contains(event.target as Node)) close()
}

// Not the whole address: a page may still add a search to it while a group is open.
watch(() => route.path, close)
onMounted(() => document.addEventListener('pointerdown', closeOnPressOutside))
onBeforeUnmount(() => document.removeEventListener('pointerdown', closeOnPressOutside))
</script>

<template>
  <nav ref="nav" aria-label="Main">
    <RouterLink to="/" :class="{ here: isCurrent('/') }">Dashboard</RouterLink>
    <RouterLink to="/parts" :class="{ here: isCurrent('/parts') }">Parts</RouterLink>
    <RouterLink to="/scan" :class="{ here: isCurrent('/scan') }">Scan</RouterLink>
    <div
      v-for="group in groups"
      :key="group.name"
      class="menu"
      @keydown.esc="closeWithEscape"
      @focusout="closeWhenFocusLeaves"
    >
      <button
        type="button"
        :class="{ here: group.links.some((link) => isCurrent(link.to)) }"
        :aria-expanded="openGroup === group.name"
        :aria-controls="`menu-${group.name}`"
        @click="openGroup = openGroup === group.name ? '' : group.name"
      >
        <span>{{ group.name }}</span> <ChevronDownIcon />
      </button>
      <ul v-show="openGroup === group.name" :id="`menu-${group.name}`" @click="close">
        <li v-for="link in group.links" :key="link.to">
          <RouterLink :to="link.to" :class="{ here: isCurrent(link.to) }">{{ link.name }}</RouterLink>
        </li>
      </ul>
    </div>
    <RouterLink to="/settings" class="settings" :class="{ here: isCurrent('/settings') }" title="Settings">
      <SettingsIcon /><span class="visually-hidden">Settings</span>
    </RouterLink>
  </nav>
</template>
