<script setup lang="ts">
import { computed } from 'vue'
import type { Part } from '../api'

const props = defineProps<{ part: Part }>()

/** One entry per vendor, with its first link, even when the part has several SKUs from it. */
const vendors = computed(() => {
  const links = new Map<string, string | null>()
  for (const v of props.part.vendors) links.set(v.vendorName, links.get(v.vendorName) ?? v.url)
  return [...links].map(([name, url]) => ({ name, url }))
})
</script>

<template>
  <template v-for="(vendor, index) in vendors" :key="vendor.name">
    <template v-if="index">, </template>
    <a v-if="vendor.url" :href="vendor.url" target="_blank" rel="noopener noreferrer">{{ vendor.name }}</a>
    <template v-else>{{ vendor.name }}</template>
  </template>
</template>
