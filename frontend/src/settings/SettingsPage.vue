<script setup lang="ts">
import { nextTick, onMounted, ref, useTemplateRef } from 'vue'
import { deleteTmeKey, getTmeKey, messagesOf, saveTmeKey, type TmeKey } from '../api'

const key = ref<TmeKey | null>(null)
const token = ref('')
const secret = ref('')
const busy = ref(false)
const message = ref('')
const errors = ref<string[]>([])
const errorBox = useTemplateRef('errorBox')

async function run(work: () => Promise<string>) {
  busy.value = true
  errors.value = []
  message.value = ''
  try {
    message.value = await work()
  } catch (error) {
    errors.value = messagesOf(error)
    await nextTick()
    errorBox.value?.focus()
  } finally {
    busy.value = false
  }
}

const save = () =>
  run(async () => {
    key.value = await saveTmeKey(token.value, secret.value)
    token.value = ''
    secret.value = ''
    return 'Key saved.'
  })

const remove = () =>
  run(async () => {
    await deleteTmeKey()
    key.value = await getTmeKey()
    return 'Key removed.'
  })

onMounted(() =>
  run(async () => {
    key.value = await getTmeKey()
    return ''
  }),
)
</script>

<template>
  <h1>Settings</h1>

  <div v-if="errors.length" ref="errorBox" class="errors" role="alert" tabindex="-1">
    <p v-for="text in errors" :key="text">{{ text }}</p>
  </div>

  <form v-if="key" @submit.prevent="save">
    <h2>TME key</h2>
    <p>
      The app uses your own free key to import parts from TME.
      <a href="https://developers.tme.eu/en/how-to-start" target="_blank" rel="noopener noreferrer"
        >How to get a key from TME</a
      >
    </p>
    <p class="muted">
      <template v-if="key.isSet">
        A key is saved<template v-if="key.tokenEnd">, with a token that ends in
          <span class="code">{{ key.tokenEnd }}</span></template
        >. Enter a new one to replace it.
      </template>
      <template v-else>No key saved yet.</template>
      It stays in the app's database on your computer, unencrypted, and is part of your backups.
    </p>
    <div class="fields">
      <label>
        Token
        <input v-model="token" required maxlength="200" class="code" autocomplete="off" spellcheck="false" />
      </label>
      <label>
        Application secret
        <input v-model="secret" type="password" required maxlength="200" class="code" autocomplete="new-password" />
      </label>
    </div>
    <div class="buttons end">
      <button type="submit" class="primary" :disabled="busy">Save key</button>
      <button v-if="key.isSet" type="button" class="danger" :disabled="busy" @click="remove">Remove key</button>
      <span role="status" class="muted">{{ message }}</span>
    </div>
  </form>
</template>
