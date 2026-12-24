<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { getStatus } from './api'

const message = ref('Checking the connection…')
const failed = ref(false)

onMounted(async () => {
  try {
    failed.value = !(await getStatus()).databaseReachable
    message.value = failed.value
      ? "The app is running, but it can't reach the database."
      : 'The app is running and connected to the database.'
  } catch {
    failed.value = true
    message.value = "Can't reach the server. Check that the app is running, then reload this page."
  }
})
</script>

<template>
  <h1>Welcome</h1>
  <p role="status" :class="{ failed }">{{ message }}</p>
</template>
