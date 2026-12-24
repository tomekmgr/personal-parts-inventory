<script setup lang="ts">
import { computed } from 'vue'
import type { ProjectPart } from '../api'

/** The stock of a part, and what its substitutes add to it. */
const props = defineProps<{ part: Pick<ProjectPart, 'quantityInStock' | 'substitutes'> }>()
const more = computed(() => props.part.substitutes.reduce((sum, item) => sum + item.quantityInStock, 0))
</script>

<template>
  {{ part.quantityInStock.toLocaleString() }}
  <span v-if="more" class="more">+{{ more.toLocaleString() }} substitutes</span>
</template>
