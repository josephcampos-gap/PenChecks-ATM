<script setup lang="ts">
import { ref } from 'vue'
import { transfer, type Account } from '../api'

const props = defineProps<{ accounts: Account[] }>()
const emit = defineEmits<{ done: [] }>()

const fromAccountId = ref(props.accounts[0]?.id ?? 1)
const toAccountId = ref(props.accounts[1]?.id ?? 2)
const amount = ref<number | ''>('')
const error = ref('')
const busy = ref(false)

async function submit() {
  error.value = ''
  busy.value = true
  try {
    await transfer(fromAccountId.value, toAccountId.value, Number(amount.value))
    amount.value = ''
    emit('done')
  } catch (e) {
    error.value = (e as Error).message
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <form @submit.prevent="submit">
    <h2>Transfer</h2>
    <select v-model.number="fromAccountId" aria-label="From account">
      <option v-for="account in accounts" :key="account.id" :value="account.id">From {{ account.name }}</option>
    </select>
    <select v-model.number="toAccountId" aria-label="To account">
      <option v-for="account in accounts" :key="account.id" :value="account.id">To {{ account.name }}</option>
    </select>
    <input v-model.number="amount" type="number" step="0.01" min="0.01" required placeholder="Amount" aria-label="Amount" />
    <button type="submit" :disabled="busy">Transfer</button>
    <p v-if="error" class="error" role="alert">{{ error }}</p>
  </form>
</template>
